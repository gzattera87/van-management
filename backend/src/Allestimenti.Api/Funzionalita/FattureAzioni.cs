using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.FatturaPa;
using Allestimenti.Domain.Pdf;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record DaCaricareDto(int Id, string? NumeroStampato, DateOnly Data, string Cliente, decimal Totale,
    DateTimeOffset EmessaIl, int Giorni, bool InRitardo);

/// <summary>Emissione, note di credito, stato sul portale e scarico dei file.</summary>
public static partial class FattureEndpoints
{
    /// <summary>Dopo quanti giorni dall'emissione una fattura non caricata si segnala in evidenza.</summary>
    public const int GiorniAvviso = 8;

    private static void MapAzioniFatture(RouteGroupBuilder g)
    {
        g.MapPost("/{id:int}/emetti", EmettiAsync);
        g.MapPost("/{id:int}/caricata", CaricataAsync);
        g.MapPost("/{id:int}/scartata", ScartataAsync).Valida<ScartataRequest>();
        g.MapPost("/{id:int}/correggi", CorreggiAsync);
        g.MapPost("/{id:int}/nota-credito", NotaCreditoAsync).Valida<NotaCreditoRequest>();
        g.MapGet("/{id:int}/xml", (int id, AllestimentiDbContext db, IArchivioFile archivio, CancellationToken ct)
            => ScaricaAsync(id, true, db, archivio, ct));
        g.MapGet("/{id:int}/pdf", (int id, AllestimentiDbContext db, IArchivioFile archivio, CancellationToken ct)
            => ScaricaAsync(id, false, db, archivio, ct));
    }

    private static IResult Errore400(string campo, IEnumerable<string> messaggi, IDictionary<string, object?>? extensions = null)
        => Results.ValidationProblem(new Dictionary<string, string[]> { [campo] = [.. messaggi] }, extensions: extensions);

    // --- Emissione ---

    private static async Task<IResult> EmettiAsync(int id, EmettiRequest? req, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, IGeneratorePdf generatorePdf, IArchivioFile archivio,
        ILogger<Fattura> log, CancellationToken ct)
    {
        if (await db.Fatture.Include(f => f.Righe).FirstOrDefaultAsync(f => f.Id == id, ct) is not { } f) return Results.NotFound();
        if (f.Stato != StatoFattura.Bozza) return Esiti.Conflitto("Solo una bozza si emette");
        if (req?.Xmin is { } visto && db.Entry(f).Property<uint>(AllestimentiDbContext.Xmin).CurrentValue != visto)
            return Esiti.Conflitto(Cambiata);

        var a = await db.Aziende.AsNoTracking().FirstAsync(x => x.Id == azienda.Id, ct);
        var soggetto = await db.Soggetti.AsNoTracking().FirstAsync(s => s.Id == f.SoggettoId, ct);
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);

        var cedente = CedenteDa(a);
        if (GeneratoreFatturaPa.DatiCedenteMancanti(cedente) is { Count: > 0 } mancantiAzienda)
            return Errore400("azienda", [$"All'azienda mancano: {string.Join(", ", mancantiAzienda)}. Completa le Impostazioni."]);
        var cliente = CessionarioDa(soggetto);
        var datiCliente = new Dictionary<string, object?> { ["soggettoId"] = soggetto.Id };
        if (GeneratoreFatturaPa.EPubblicaAmministrazione(cliente))
            return Errore400("cliente", ["Fatture alla PA non gestite"], datiCliente);
        if (GeneratoreFatturaPa.DatiClienteMancanti(cliente) is { Count: > 0 } mancantiCliente)
            return Errore400("cliente", [$"Al cliente mancano: {string.Join(", ", mancantiCliente)}. Completa la scheda del cliente."], datiCliente);
        if (!f.Righe.Any(r => r.Tipo != TipoRigaFattura.Descrittiva)) return Esiti.Campo("righe", "Aggiungi almeno una riga");
        if (f.Data > oggi) return Esiti.Campo("data", "La data della fattura non può essere futura");

        Ricalcola(f);
        if (f.Totale <= 0 && f.Tipo != TipoFattura.NotaCredito) return Esiti.Campo("righe", "Il totale deve essere positivo");
        var scadenze = ScadenzeDa(f, await ScadenzeProposteAsync(db, f, ct), req?.Scadenze, out var erroreScadenze);
        if (erroreScadenze is not null) return erroreScadenze;

        // Il numero resta bloccato nella transazione: se un passo fallisce non è consumato.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var nuovo = f.Numero is null;
        if (nuovo)
        {
            var anno = (short)f.Data.Year;
            var numero = await db.ProssimoNumeroAsync(azienda.Id, TipoDocumento.Fattura, anno, ct);
            var ultima = await db.Fatture.Where(x => x.Anno == anno && x.Numero != null && x.Id != f.Id)
                .MaxAsync(x => (DateOnly?)x.Data, ct);
            if (ultima is { } u && u > f.Data)
                return Esiti.Conflitto($"La data non può precedere l'ultima fattura emessa: la prima ammessa è il {u:dd/MM/yyyy}");
            f.Anno = anno;
            f.Numero = numero;
        }
        f.NumeroStampato = $"{a.PrefissoFattura?.Trim()}{f.Numero}/{f.Anno}";
        // Il numero esiste solo ora: le scadenze lo citano (serve a scadenzario e solleciti).
        foreach (var s in scadenze) s.Descrizione = $"{s.Descrizione} {f.NumeroStampato}";

        var collegati = await CollegatiAsync(db, f, ct);
        var documento = new DocumentoFatturaPa(f.Tipo, f.Data, f.NumeroStampato, f.Causale, cedente, cliente,
            [.. f.Righe.OrderBy(r => r.Ordine).Select(r => new RigaFatturaPa(r.Tipo, r.Descrizione, r.UnitaMisura, r.Quantita,
                r.PrezzoUnitario, r.ScontoPercento, r.PercentualeIva, r.NaturaIva, r.RiferimentoNormativo, r.Importo))],
            [.. collegati.Select(c => new DocumentoCollegato(c.Numero, c.Data))], f.ModalitaPagamento,
            [.. scadenze.Select(s => new ScadenzaFatturaPa(s.Data, s.Importo))], a.Iban, f.BolloVirtuale, "");
        var errori = GeneratoreFatturaPa.Controlla(documento, oggi);
        if (errori.Count > 0) return Errore400("fattura", errori);

        var progressivo = GeneratoreFatturaPa.Progressivo(
            await db.ProssimoNumeroAsync(azienda.Id, TipoDocumento.FileFattura, 0, ct) - 1);
        documento = documento with { Progressivo = progressivo };
        var xml = GeneratoreFatturaPa.Genera(documento);
        if (ValidatoreSchemaFatturaPa.Valida(xml) is { Count: > 0 } erroriSchema)
            return Errore400("fattura", ["L'XML non è valido sullo schema ufficiale:", .. erroriSchema.Take(5)]);

        var logo = await db.LoghiAzienda.AsNoTracking().Select(l => l.Contenuto).FirstOrDefaultAsync(ct);
        var pdf = generatorePdf.Fattura(DocumentoPdf(f, cliente, a, logo, scadenze, collegati));

        var vecchieChiavi = new[] { f.ChiaveXml, f.ChiavePdf }.OfType<string>().ToList();
        var nomeFile = GeneratoreFatturaPa.NomeFile(cedente.CodiceFiscale!, progressivo);
        var cartella = $"documenti/{azienda.Id}/fatture/{f.Anno}/";
        var chiaveXml = cartella + nomeFile;
        var chiavePdf = cartella + progressivo + ".pdf";
        try
        {
            using (var contenuto = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
                await archivio.SalvaAsync(chiaveXml, contenuto, "application/xml", ct);
            using (var contenuto = new MemoryStream(pdf))
                await archivio.SalvaAsync(chiavePdf, contenuto, "application/pdf", ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Salvataggio dei file della fattura {Id} non riuscito", f.Id);
            await ProvaEliminaTuttiAsync(archivio, [chiaveXml, chiavePdf], log, ct);
            return Results.Problem(statusCode: 503, title: "L'archivio dei file non risponde: la fattura resta in bozza, riprova");
        }

        f.NomeFile = nomeFile;
        f.ChiaveXml = chiaveXml;
        f.ChiavePdf = chiavePdf;
        f.DatiCliente = JsonSerializer.Serialize(cliente, Json);
        f.Stato = StatoFattura.Emessa;
        f.EmessaIl = clock.GetUtcNow();
        f.CaricataIl = null;
        f.MotivoScarto = null;
        await db.Scadenze.Where(s => s.FatturaId == f.Id).ExecuteDeleteAsync(ct);
        foreach (var s in scadenze)
        {
            s.Firma(ctx, true);
            db.Scadenze.Add(s);
        }
        f.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto)
        {
            await ProvaEliminaTuttiAsync(archivio, [chiaveXml, chiavePdf], log, ct);
            return conflitto;
        }
        await tx.CommitAsync(ct);
        // Dopo una correzione i file della prima emissione non servono più.
        await ProvaEliminaTuttiAsync(archivio, vecchieChiavi, log, ct);
        return Results.Ok(await SchedaAsync(db, f.Id, ct));
    }

    private static async Task ProvaEliminaTuttiAsync(IArchivioFile archivio, IEnumerable<string> chiavi, ILogger log, CancellationToken ct)
    {
        foreach (var chiave in chiavi) await CommesseEndpoints.ProvaEliminaAsync(archivio, chiave, log, ct);
    }

    /// <summary>Le scadenze della fattura: quelle richieste (la cui somma è il totale) o quelle della condizione.</summary>
    private static List<Scadenza> ScadenzeDa(Fattura f, List<ScadenzaCalcolata> proposte, List<ScadenzaRequest>? richieste,
        out IResult? errore)
    {
        errore = null;
        var nome = f.Tipo == TipoFattura.NotaCredito ? "Nota di credito" : "Fattura";
        if (f.Tipo == TipoFattura.NotaCredito)
            return [new Scadenza { Verso = VersoScadenza.Incasso, FatturaId = f.Id, SoggettoId = f.SoggettoId, Data = f.Data,
                Importo = -f.Totale, Descrizione = nome }];
        if (richieste is not { Count: > 0 })
            return [.. proposte.Select(s => new Scadenza { Verso = VersoScadenza.Incasso, FatturaId = f.Id,
                SoggettoId = f.SoggettoId, Data = s.Data, Importo = s.Importo, Descrizione = nome })];
        if (richieste.Any(s => s.Importo <= 0) || richieste.Sum(s => s.Importo) != f.Totale)
            errore = Esiti.Campo("scadenze", $"Le scadenze devono sommare al totale della fattura ({f.Totale:0.00} €)");
        return [.. richieste.OrderBy(s => s.Data).Select(s => new Scadenza { Verso = VersoScadenza.Incasso, FatturaId = f.Id,
            SoggettoId = f.SoggettoId, Data = s.Data, Importo = s.Importo, Descrizione = nome })];
    }

    /// <summary>La fattura d'origine di una nota di credito, o gli acconti scomputati da un saldo.</summary>
    private static async Task<List<(string Numero, DateOnly Data, string Descrizione)>> CollegatiAsync(AllestimentiDbContext db,
        Fattura f, CancellationToken ct)
    {
        var ids = f.Righe.Select(r => r.FatturaAccontoId).OfType<int>().ToList();
        if (f.FatturaOrigineId is { } o) ids.Add(o);
        if (ids.Count == 0) return [];
        var fatture = await db.Fatture.AsNoTracking().Where(x => ids.Contains(x.Id)).OrderBy(x => x.Data).ThenBy(x => x.Numero).ToListAsync(ct);
        return [.. fatture.Select(x => (x.NumeroStampato ?? "", x.Data, x.Id == f.FatturaOrigineId ? "Storno" : "Acconto"))];
    }

    private static DocumentoFattura DocumentoPdf(Fattura f, CessionarioFatturaPa c, Azienda a, byte[]? logo,
        IReadOnlyList<Scadenza> scadenze, List<(string Numero, DateOnly Data, string Descrizione)> collegati)
    {
        static string Unisci(string separatore, params string?[] parti) => string.Join(separatore, parti.Where(p => !string.IsNullOrWhiteSpace(p)));
        static string? Con(string etichetta, string? valore) => string.IsNullOrWhiteSpace(valore) ? null : $"{etichetta} {valore}";
        static List<string> Righe(params string?[] righe) => [.. righe.OfType<string>().Where(r => r.Length > 0)];

        var intestazione = new IntestazionePdf(a.RagioneSociale, Righe(a.SedeVia,
            Unisci(" ", a.SedeCap, a.SedeComune, a.SedeProvincia is null ? null : $"({a.SedeProvincia})"),
            Unisci(" · ", Con("P.IVA", a.PartitaIva), Con("C.F.", a.CodiceFiscale)),
            Unisci(" · ", Con("Tel.", a.Telefono), a.Email, Con("PEC", a.Pec))), logo);
        var nome = c.Forma == FormaSoggetto.Privato ? Unisci(" ", c.Nome, c.Cognome) : c.Denominazione ?? "";
        var destinatario = Righe(c.Via, Unisci(" ", c.Cap, c.Comune, c.Provincia is null ? null : $"({c.Provincia})"),
            Con("P.IVA", c.PartitaIva), Con("C.F.", c.CodiceFiscale));
        var righe = f.Righe.OrderBy(r => r.Ordine).ToList();
        var riepilogo = CalcolatoreFattura.Totali(righe.Where(r => r.Tipo != TipoRigaFattura.Descrittiva)
            .Select(r => new RigaDaTotalizzare(r.PercentualeIva, r.NaturaIva, r.Importo)));
        return new DocumentoFattura(intestazione, f.Tipo switch
            {
                TipoFattura.Acconto => "Fattura di acconto",
                TipoFattura.NotaCredito => "Nota di credito",
                _ => "Fattura",
            }, f.NumeroStampato ?? "", f.Data, nome, destinatario, f.Causale,
            [.. collegati.Select(x => new DocumentoFatturaRiferimento(x.Descrizione, x.Numero, x.Data))],
            [.. righe.Select(r => new RigaFatturaPdf(r.Tipo == TipoRigaFattura.Descrittiva, r.Descrizione, r.UnitaMisura,
                r.Quantita, r.PrezzoUnitario, r.ScontoPercento, r.PercentualeIva, r.Importo))],
            [.. riepilogo.PerAliquota.Select(q => new IvaPdf(q.Percentuale, q.Natura,
                righe.Where(r => r.PercentualeIva == q.Percentuale && r.NaturaIva == q.Natura).Select(r => r.RiferimentoNormativo)
                    .FirstOrDefault(x => x is not null), q.Imponibile, q.Iva))],
            riepilogo.Imponibile, riepilogo.Iva, riepilogo.Totale,
            [.. scadenze.Where(s => s.Importo > 0).Select(s => new ScadenzaPdf(s.Data, s.Importo))],
            f.ModalitaNome ?? CodiciPagamento.Tutti.FirstOrDefault(c => c.Codice == f.ModalitaPagamento).Descrizione,
            a.Iban, f.BolloVirtuale, f.Note, a.NotePiePagina);
    }

    // --- Stato sul portale ---

    private static async Task<IResult> CaricataAsync(int id, CaricataRequest? req, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Fatture.FirstOrDefaultAsync(f => f.Id == id, ct) is not { } f) return Results.NotFound();
        if (f.Stato != StatoFattura.Emessa) return Esiti.Conflitto("Si segna come caricata solo una fattura emessa");
        f.Stato = StatoFattura.Caricata;
        f.CaricataIl = req?.Data ?? await db.OggiAsync(azienda.Id, clock, ct);
        f.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    private static async Task<IResult> ScartataAsync(int id, ScartataRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        CancellationToken ct)
    {
        if (await db.Fatture.FirstOrDefaultAsync(f => f.Id == id, ct) is not { } f) return Results.NotFound();
        if (f.Stato != StatoFattura.Emessa) return Esiti.Conflitto("Si segna come scartata solo una fattura emessa");
        f.Stato = StatoFattura.Scartata;
        f.MotivoScarto = req.Motivo.Trim();
        f.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    /// <summary>Una scartata torna bozza mantenendo numero e data; alla nuova emissione prende un nuovo nome file.</summary>
    private static async Task<IResult> CorreggiAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct)
    {
        if (await db.Fatture.FirstOrDefaultAsync(f => f.Id == id, ct) is not { } f) return Results.NotFound();
        if (f.Stato is StatoFattura.Emessa or StatoFattura.Caricata)
            return Esiti.Conflitto("Una fattura emessa o caricata non si corregge: emetti una nota di credito");
        if (f.Stato != StatoFattura.Scartata) return Esiti.Conflitto("Questa fattura è già una bozza");
        f.Stato = StatoFattura.Bozza;
        // Emessa prima delle condizioni di pagamento: tornando bozza prende la predefinita.
        if (f.Tipo != TipoFattura.NotaCredito && f.CondizionePagamentoId is null)
            PagamentoProposto.Imposta(f, await db.CondizioniPagamento.AsNoTracking().FirstOrDefaultAsync(c => c.Predefinita, ct));
        // Gli incassi registrati non si perdono: vanno tolti a mano e registrati di nuovo dopo la riemissione.
        if (await db.Pagamenti.AnyAsync(p => db.Scadenze.Any(s => s.Id == p.ScadenzaId && s.FatturaId == id), ct))
            return Esiti.Conflitto("Sulla fattura ci sono incassi registrati: eliminali dallo scadenzario e registrali dopo la nuova emissione");
        await db.Scadenze.Where(s => s.FatturaId == id).ExecuteDeleteAsync(ct);
        f.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    private static async Task<IResult> DaCaricareAsync(AllestimentiDbContext db, IAziendaCorrente azienda, TimeProvider clock,
        CancellationToken ct)
    {
        var fuso = TimeZoneInfo.FindSystemTimeZoneById(await db.Aziende.Where(a => a.Id == azienda.Id).Select(a => a.FusoOrario).FirstAsync(ct));
        var oggi = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), fuso).DateTime);
        var lette = await db.Fatture.AsNoTracking().Where(f => f.Stato == StatoFattura.Emessa).OrderBy(f => f.EmessaIl)
            .Select(f => new { f.Id, f.NumeroStampato, f.Data, f.Totale, EmessaIl = f.EmessaIl!.Value,
                Cliente = db.Soggetti.Where(s => s.Id == f.SoggettoId).Select(s => s.NomeCompleto).First() }).ToListAsync(ct);
        return Results.Ok(lette.Select(x =>
        {
            var giorni = oggi.DayNumber - DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(x.EmessaIl, fuso).DateTime).DayNumber;
            return new DaCaricareDto(x.Id, x.NumeroStampato, x.Data, x.Cliente, x.Totale, x.EmessaIl, giorni, giorni >= GiorniAvviso);
        }));
    }

    // --- Note di credito ---

    private static async Task<IResult> NotaCreditoAsync(int id, NotaCreditoRequest? req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Fatture.AsNoTracking().Include(f => f.Righe).AsSplitQuery().FirstOrDefaultAsync(f => f.Id == id, ct) is not { } origine)
            return Results.NotFound();
        if (origine.Tipo == TipoFattura.NotaCredito) return Esiti.Conflitto("Non si storna una nota di credito");
        if (origine.Stato is not (StatoFattura.Emessa or StatoFattura.Caricata))
            return Esiti.Conflitto("Si storna solo una fattura emessa: una bozza si elimina, una scartata si corregge");

        var esistenti = await db.Fatture.AsNoTracking().Include(f => f.Righe).AsSplitQuery()
            .Where(n => n.FatturaOrigineId == id).ToListAsync(ct);
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var nota = new Fattura
        {
            Tipo = TipoFattura.NotaCredito, SoggettoId = origine.SoggettoId, CommessaId = origine.CommessaId,
            FatturaOrigineId = origine.Id, Data = oggi < origine.Data ? origine.Data : oggi, ModalitaPagamento = origine.ModalitaPagamento,
            ModalitaPagamentoId = origine.ModalitaPagamentoId, ModalitaNome = origine.ModalitaNome,
            BolloVirtuale = origine.BolloVirtuale, ListinoId = origine.ListinoId,
            Causale = Pulito(req?.Causale) ?? $"Storno della fattura {origine.NumeroStampato} del {origine.Data:dd/MM/yyyy}",
        };
        nota.Anno = (short)nota.Data.Year;

        if (req?.Righe is null)
        {
            if (esistenti.Count > 0)
                return Esiti.Conflitto("Esistono già note di credito su questa fattura: indica le righe da stornare");
            short ordine = 0;
            foreach (var r in origine.Righe.OrderBy(r => r.Ordine))
                nota.Righe.Add(new RigaFattura
                {
                    Tipo = r.Tipo == TipoRigaFattura.StornoAcconto ? TipoRigaFattura.Sconto : r.Tipo, Descrizione = r.Descrizione,
                    ArticoloId = r.ArticoloId,
                    UnitaMisura = r.UnitaMisura, Quantita = r.Quantita, PrezzoUnitario = r.PrezzoUnitario,
                    ScontoPercento = r.ScontoPercento, AliquotaIvaId = r.AliquotaIvaId, PercentualeIva = r.PercentualeIva,
                    NaturaIva = r.NaturaIva, RiferimentoNormativo = r.RiferimentoNormativo, Importo = r.Importo, Ordine = ordine++,
                });
        }
        else
        {
            if (await ApplicaRigheAsync(nota, req.Righe, db, ct, ammessi: origine.Righe.Select(r => r.ArticoloId)) is { } errore)
                return errore;
            var stornato = CalcolatoreFattura.Somma(esistenti.Concat([nota]).SelectMany(Quote));
            var residuo = CalcolatoreFattura.Residuo(Quote(origine), stornato);
            if (residuo.Any(q => q.Imponibile < 0))
            {
                var eccesso = residuo.First(q => q.Imponibile < 0);
                var disponibile = Quote(origine).First(q => q.Percentuale == eccesso.Percentuale && q.Natura == eccesso.Natura).Imponibile
                    - CalcolatoreFattura.Somma(esistenti.SelectMany(Quote)).Where(q => q.Percentuale == eccesso.Percentuale && q.Natura == eccesso.Natura).Sum(q => q.Imponibile);
                return Esiti.Conflitto($"Lo storno supera la fattura: per l'aliquota {eccesso.Percentuale}% restano {disponibile:0.00} € da stornare");
            }
        }
        Ricalcola(nota);
        if (nota.Totale <= 0) return Esiti.Conflitto("La nota di credito deve avere un totale positivo");
        nota.Firma(ctx, true);
        db.Fatture.Add(nota);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Created($"{nota.Id}", await SchedaAsync(db, nota.Id, ct));
    }

    /// <summary>Gli imponibili di una fattura per aliquota (senza le righe descrittive).</summary>
    internal static IEnumerable<QuotaIva> Quote(Fattura f) => f.Righe.Where(r => r.Tipo != TipoRigaFattura.Descrittiva)
        .Select(r => new QuotaIva(r.PercentualeIva, r.NaturaIva, r.Importo));

    // --- File ---

    private static async Task<IResult> ScaricaAsync(int id, bool xml, AllestimentiDbContext db, IArchivioFile archivio, CancellationToken ct)
    {
        if (await db.Fatture.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, ct) is not { } f) return Results.NotFound();
        var chiave = xml ? f.ChiaveXml : f.ChiavePdf;
        if (chiave is null) return Results.NotFound();
        var nome = xml ? f.NomeFile! : $"Fattura {f.NumeroStampato?.Replace('/', '-')}.pdf";
        var tipo = xml ? "application/xml" : "application/pdf";
        var url = await archivio.UrlFirmatoAsync(chiave, PreventiviEndpoints.DurataUrl, ct);
        if (!url.IsFile) return Results.Ok(new { url = url.AbsoluteUri });
        return await archivio.LeggiAsync(chiave, ct) is { } file ? Results.File(file, tipo, nome) : Results.NotFound();
    }
}
