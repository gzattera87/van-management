using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.Pdf;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Transizioni di stato, revisione, duplicazione e PDF.</summary>
public static partial class PreventiviEndpoints
{
    public static readonly TimeSpan DurataUrl = TimeSpan.FromMinutes(5);
    private const string GiaAccettato = "Di questo preventivo è già stata accettata una revisione";

    private static void MapAzioni(RouteGroupBuilder g)
    {
        g.MapPost("/{id:int}/invia", InviaAsync);
        g.MapPost("/{id:int}/accetta", AccettaAsync);
        g.MapPost("/{id:int}/rifiuta", RifiutaAsync).Valida<RifiutaRequest>();
        g.MapPost("/{id:int}/revisione", RevisioneAsync);
        g.MapPost("/{id:int}/duplica", DuplicaAsync);
        g.MapGet("/{id:int}/pdf", PdfAsync);
        MapPosta(g);
    }

    private static IQueryable<Preventivo> AltreRevisioni(AllestimentiDbContext db, Preventivo x)
        => db.Preventivi.Where(p => p.Anno == x.Anno && p.Numero == x.Numero && p.Id != x.Id);

    private static bool HaRighe(Preventivo x)
        => x.Sezioni.Any(s => s.Righe.Any(r => r.Tipo != TipoRiga.Nota));

    private static async Task<IResult> InviaAsync(int id, InviaRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, IGeneratorePdf generatore,
        IArchivioFile archivio, CancellationToken ct)
    {
        if (await CaricaAsync(db, id, ct) is not { } x) return Results.NotFound();
        if (x.Stato != StatoPreventivo.Bozza) return Esiti.Conflitto("Si invia solo una bozza");
        if (req.Xmin is { } visto && db.Entry(x).Property<uint>(AllestimentiDbContext.Xmin).CurrentValue != visto)
            return Esiti.Conflitto(Cambiato);
        if (!HaRighe(x)) return Esiti.Campo("sezioni", "Il preventivo è vuoto: aggiungi almeno una riga");
        if (await AltreRevisioni(db, x).AnyAsync(p => p.Stato == StatoPreventivo.Accettato, ct))
            return Esiti.Conflitto(GiaAccettato);

        x.Stato = StatoPreventivo.Inviato;
        x.InviatoIl = clock.GetUtcNow();
        x.Firma(ctx, false);
        var precedenti = await AltreRevisioni(db, x)
            .Where(p => p.Stato == StatoPreventivo.Inviato || p.Stato == StatoPreventivo.Rifiutato).ToListAsync(ct);
        foreach (var p in precedenti) Supera(p, ctx);

        // Il file si scrive prima del commit: se il salvataggio fallisce resta solo un file orfano.
        await ArchiviaAsync(x, db, azienda.Id, generatore, archivio, ct);
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, azienda.Id, clock, ct));
    }

    private static void Supera(Preventivo p, ContestoRichiesta ctx)
    {
        p.Stato = StatoPreventivo.Superato;
        p.Firma(ctx, false);
    }

    private static async Task<IResult> AccettaAsync(int id, AccettaRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, IGeneratorePdf generatore,
        IArchivioFile archivio, CancellationToken ct)
    {
        if (await CaricaAsync(db, id, ct) is not { } x) return Results.NotFound();
        // Un preventivo rapido si può accettare senza averlo inviato.
        if (x.Stato != StatoPreventivo.Inviato && !(x.Stato == StatoPreventivo.Bozza && x.Rapido))
            return Esiti.Conflitto("Si accetta solo un preventivo inviato, o una bozza rapida");
        if (!HaRighe(x)) return Esiti.Campo("sezioni", "Il preventivo è vuoto: aggiungi almeno una riga");

        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        if (x.Stato == StatoPreventivo.Inviato && x.ValidoFino < oggi && !req.ConfermaScaduto)
            return Results.Problem(statusCode: 409, type: "scaduto",
                title: $"Il preventivo è scaduto il {x.ValidoFino:dd/MM/yyyy}: conferma per accettarlo comunque");

        var scelte = req.SezioniSelezionate ?? [];
        if (scelte.Any(s => !x.Sezioni.Any(y => y.Id == s && y.Facoltativa)))
            return Esiti.Campo("sezioniSelezionate", "Scegli tra le sezioni facoltative di questo preventivo");

        var altre = await AltreRevisioni(db, x).ToListAsync(ct);
        if (altre.Any(p => p.Stato == StatoPreventivo.Accettato)) return Esiti.Conflitto(GiaAccettato);

        foreach (var s in x.Sezioni) s.Selezionata = s.Facoltativa && scelte.Contains(s.Id);
        x.Sezioni.Sort((a, b) => a.Ordine.CompareTo(b.Ordine));
        if (Ricalcola(x) is { } errore) return errore;
        // Accettata una variante, budget, ricavo e fasi della commessa cambiano nella stessa transazione.
        if (x.CommessaId is not null && await CommesseEndpoints.ApplicaVarianteAsync(x, db, ctx, ct) is { } erroreVariante)
            return erroreVariante;
        var daBozza = x.Stato == StatoPreventivo.Bozza;
        x.Stato = StatoPreventivo.Accettato;
        x.DecisoIl = req.Data ?? oggi;
        x.Firma(ctx, false);
        // Accettata una revisione, le altre dello stesso numero non valgono più.
        foreach (var p in altre.Where(p => p.Stato != StatoPreventivo.Superato)) Supera(p, ctx);

        var soggetto = await db.Soggetti.FirstAsync(s => s.Id == x.SoggettoId, ct);
        if (soggetto.StatoCliente == StatoCliente.Potenziale)
        {
            soggetto.StatoCliente = StatoCliente.Cliente;
            soggetto.Firma(ctx, false);
        }
        // Mai inviato: si conserva ora il documento accettato.
        if (daBozza) await ArchiviaAsync(x, db, azienda.Id, generatore, archivio, ct);
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, azienda.Id, clock, ct));
    }

    private static async Task<IResult> RifiutaAsync(int id, RifiutaRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Preventivi.FirstOrDefaultAsync(p => p.Id == id, ct) is not { } x) return Results.NotFound();
        if (x.Stato != StatoPreventivo.Inviato) return Esiti.Conflitto("Si rifiuta solo un preventivo inviato");
        x.Stato = StatoPreventivo.Rifiutato;
        x.DecisoIl = req.Data ?? await db.OggiAsync(azienda.Id, clock, ct);
        x.MotivoRifiuto = Pulito(req.Motivo);
        x.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, azienda.Id, clock, ct));
    }

    private static async Task<IResult> RevisioneAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await CaricaAsync(db, id, ct) is not { } x) return Results.NotFound();
        if (x.Stato is not (StatoPreventivo.Inviato or StatoPreventivo.Rifiutato))
            return Esiti.Conflitto("Si rivede solo un preventivo inviato o rifiutato");
        var altre = await AltreRevisioni(db, x).Select(p => new { p.Revisione, p.Stato }).ToListAsync(ct);
        if (altre.Any(p => p.Stato == StatoPreventivo.Accettato)) return Esiti.Conflitto(GiaAccettato);
        if (altre.Any(p => p.Stato == StatoPreventivo.Bozza)) return Esiti.Conflitto("C'è già una revisione in bozza");

        var nuovo = await CopiaAsync(x, db, ctx, azienda.Id, clock, ct);
        nuovo.Anno = x.Anno;
        nuovo.Numero = x.Numero;
        nuovo.Revisione = (short)(altre.Select(p => p.Revisione).Append(x.Revisione).Max() + 1);
        db.Preventivi.Add(nuovo);
        if (await db.SalvaOConflittoAsync("C'è già una revisione in bozza", ct) is { } conflitto) return conflitto;
        return Results.Created((string?)null, await SchedaAsync(db, nuovo.Id, azienda.Id, clock, ct));
    }

    private static async Task<IResult> DuplicaAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        if (await CaricaAsync(db, id, ct) is not { } x) return Results.NotFound();
        var nuovo = await CopiaAsync(x, db, ctx, azienda.Id, clock, ct);
        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        await NumeraAsync(nuovo, db, azienda.Id, ct);
        db.Preventivi.Add(nuovo);
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        await transazione.CommitAsync(ct);
        return Results.Created((string?)null, await SchedaAsync(db, nuovo.Id, azienda.Id, clock, ct));
    }

    /// <summary>Nuova bozza con data di oggi e le stesse righe, con i valori che avevano (non quelli di listino).</summary>
    private static async Task<Preventivo> CopiaAsync(Preventivo x, AllestimentiDbContext db, ContestoRichiesta ctx,
        int aziendaId, TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(aziendaId, clock, ct);
        var nuovo = new Preventivo
        {
            SoggettoId = x.SoggettoId, VeicoloId = x.VeicoloId, CommessaId = x.CommessaId, Oggetto = x.Oggetto, Rapido = x.Rapido, Data = oggi,
            ListinoId = x.ListinoId,
            ValidoFino = oggi.AddDays(GiorniValidita), ScontoPercento = x.ScontoPercento,
            CondizioniPagamento = x.CondizioniPagamento, Note = x.Note, NoteInterne = x.NoteInterne,
            CondizionePagamentoId = x.CondizionePagamentoId, CondizioneDescrizione = x.CondizioneDescrizione,
            ModalitaPagamentoId = x.ModalitaPagamentoId, ModalitaNome = x.ModalitaNome,
            Sezioni =
            [
                .. x.Sezioni.OrderBy(s => s.Ordine).Select(s => new SezionePreventivo
                {
                    Titolo = s.Titolo, Facoltativa = s.Facoltativa, Ordine = s.Ordine,
                    Righe =
                    [
                        .. s.Righe.OrderBy(r => r.Ordine).Select(r => new RigaPreventivo
                        {
                            Tipo = r.Tipo, ArticoloId = r.ArticoloId, DistintaBaseId = r.DistintaBaseId,
                            TipoLavorazioneId = r.TipoLavorazioneId, Descrizione = r.Descrizione,
                            UnitaMisura = r.UnitaMisura, Quantita = r.Quantita, PrezzoUnitario = r.PrezzoUnitario,
                            CostoUnitario = r.CostoUnitario, ScontoPercento = r.ScontoPercento,
                            AliquotaIvaId = r.AliquotaIvaId, PercentualeIva = r.PercentualeIva, NaturaIva = r.NaturaIva,
                            MostraComponenti = r.MostraComponenti, Ordine = r.Ordine,
                        }),
                    ],
                }),
            ],
        };
        // Un'origine nata prima di condizioni e modalità: la copia le riceve come un preventivo nuovo.
        if (nuovo.CondizionePagamentoId is null || nuovo.ModalitaPagamentoId is null)
        {
            var (condizione, modalita) = await PagamentoProposto.VenditaAsync(db, x.SoggettoId, null, ct);
            if (nuovo.CondizionePagamentoId is null) PagamentoProposto.Imposta(nuovo, condizione);
            if (nuovo.ModalitaPagamentoId is null) PagamentoProposto.Imposta(nuovo, modalita);
        }
        // Stessi valori, ma con le opzioni di nuovo da scegliere: i totali si rifanno.
        Ricalcola(nuovo);
        nuovo.Firma(ctx, true);
        return nuovo;
    }

    // --- PDF ---

    public static string EtichettaNumero(Preventivo x)
        => $"{x.Numero}/{x.Anno}" + (x.Revisione == 0 ? "" : $" rev. {x.Revisione}");

    private static string NomeFile(Preventivo x)
        => $"Preventivo {x.Numero}-{x.Anno}" + (x.Revisione == 0 ? "" : $" rev{x.Revisione}") + ".pdf";

    private static async Task ArchiviaAsync(Preventivo x, AllestimentiDbContext db, int aziendaId,
        IGeneratorePdf generatore, IArchivioFile archivio, CancellationToken ct)
    {
        var pdf = generatore.Preventivo(await DocumentoAsync(x, db, aziendaId, bozza: false, ct));
        var chiave = $"documenti/{aziendaId}/preventivi/{x.Anno}-{x.Numero}-r{x.Revisione}-{Guid.NewGuid():N}.pdf";
        using var contenuto = new MemoryStream(pdf);
        await archivio.SalvaAsync(chiave, contenuto, "application/pdf", ct);
        x.ChiavePdf = chiave;
    }

    /// <summary>
    /// Il documento conservato si scarica da un URL firmato; una bozza si genera al momento, con la scritta BOZZA, e
    /// non si conserva.
    /// </summary>
    private static async Task<IResult> PdfAsync(int id, AllestimentiDbContext db, IAziendaCorrente azienda,
        IGeneratorePdf generatore, IArchivioFile archivio, CancellationToken ct)
    {
        if (await CaricaAsync(db, id, ct) is not { } x) return Results.NotFound();
        if (x.ChiavePdf is not { } chiave)
            return Results.File(generatore.Preventivo(await DocumentoAsync(x, db, azienda.Id, bozza: true, ct)),
                "application/pdf", NomeFile(x));

        var url = await archivio.UrlFirmatoAsync(chiave, DurataUrl, ct);
        if (!url.IsFile) return Results.Ok(new { url = url.AbsoluteUri });
        // Archivio locale (sviluppo e test): un percorso su disco non si apre dal browser.
        return await archivio.LeggiAsync(chiave, ct) is { } file
            ? Results.File(file, "application/pdf", NomeFile(x))
            : Results.NotFound();
    }

    private static async Task<DocumentoPreventivo> DocumentoAsync(Preventivo x, AllestimentiDbContext db, int aziendaId,
        bool bozza, CancellationToken ct)
    {
        var a = await db.Aziende.AsNoTracking().FirstAsync(z => z.Id == aziendaId, ct);
        var logo = await db.LoghiAzienda.AsNoTracking().Select(l => l.Contenuto).FirstOrDefaultAsync(ct);
        var s = await db.Soggetti.AsNoTracking().FirstAsync(z => z.Id == x.SoggettoId, ct);
        var v = x.VeicoloId is { } vid ? await db.Veicoli.AsNoTracking().FirstAsync(z => z.Id == vid, ct) : null;

        static string Unisci(string separatore, params string?[] parti)
            => string.Join(separatore, parti.Where(p => !string.IsNullOrWhiteSpace(p)));
        static List<string> Righe(params string?[] righe) => [.. righe.OfType<string>().Where(r => r.Length > 0)];
        static string? Con(string etichetta, string? valore)
            => string.IsNullOrWhiteSpace(valore) ? null : $"{etichetta} {valore}";

        var intestazione = new IntestazionePdf(a.RagioneSociale, Righe(
            a.SedeVia,
            Unisci(" ", a.SedeCap, a.SedeComune, a.SedeProvincia is null ? null : $"({a.SedeProvincia})"),
            Unisci(" · ", Con("P.IVA", a.PartitaIva), Con("C.F.", a.CodiceFiscale)),
            Unisci(" · ", Con("Tel.", a.Telefono), a.Email, Con("PEC", a.Pec))), logo);
        var destinatario = Righe(
            s.Via,
            Unisci(" ", s.Cap, s.Comune, s.Provincia is null ? null : $"({s.Provincia})"),
            Con("P.IVA", s.PartitaIva),
            Con("C.F.", s.CodiceFiscale));

        var commessa = x.CommessaId is { } cid
            ? await db.Commesse.AsNoTracking().Where(c => c.Id == cid).Select(c => c.Numero + "/" + c.Anno)
                .FirstOrDefaultAsync(ct)
            : null;
        var componenti = await ComponentiAsync(x, db, ct);
        var riferimenti = await db.AliquoteIva.AsNoTracking().ToDictionaryAsync(z => z.Id, z => z.RiferimentoNormativo, ct);
        var sezioni = x.Sezioni.ToList();
        Ordina(sezioni);
        var totali = Totali(sezioni, x.ScontoPercento);

        SezionePdf Sezione(SezionePreventivo z, int i) => new(z.Titolo, totali.ImportiSezioni[i],
        [
            .. z.Righe.Select((r, j) => new RigaPdf(r.Tipo == TipoRiga.Nota, r.Descrizione, r.UnitaMisura, r.Quantita,
                r.PrezzoUnitario, r.ScontoPercento, r.PercentualeIva, totali.Importi[i][j],
                r.MostraComponenti && r.DistintaBaseId is { } d
                    ? [.. componenti.GetValueOrDefault(d, []).Select(c => c with { Quantita = c.Quantita * r.Quantita })]
                    : [])),
        ]);
        var conIndice = sezioni.Select((z, i) => (z, i)).ToList();
        var comprese = conIndice.Where(p => !p.z.Facoltativa || p.z.Selezionata).ToList();
        var riferimentoPerIva = sezioni.SelectMany(z => z.Righe).Where(r => r.AliquotaIvaId is not null)
            .GroupBy(r => (r.PercentualeIva, r.NaturaIva))
            .ToDictionary(g => g.Key, g => riferimenti.GetValueOrDefault(g.First().AliquotaIvaId!.Value));

        return new DocumentoPreventivo(intestazione, EtichettaNumero(x), x.Data, x.ValidoFino, bozza, x.Rapido,
            s.NomeCompleto, destinatario,
            v is null ? null : Unisci(" · ", Unisci(" ", v.Marca, v.Modello, v.Versione), Con("targa", v.Targa),
                v.Targa is null ? Con("telaio", v.Telaio) : null),
            x.Oggetto,
            [.. comprese.Select(p => Sezione(p.z, p.i))],
            [.. conIndice.Except(comprese).Select(p => Sezione(p.z, p.i))],
            totali.Riepilogo.Sum(r => r.Lordo), x.ScontoPercento,
            [.. totali.Riepilogo.Select(r => new IvaPdf(r.Percentuale, r.Natura,
                riferimentoPerIva.GetValueOrDefault((r.Percentuale, r.Natura)), r.Imponibile, r.Iva))],
            totali.Imponibile, totali.Iva, totali.Totale, x.CondizioniPagamento, x.Note, a.Iban, a.NotePiePagina, commessa,
            x.CondizioneDescrizione, x.ModalitaNome);
    }

    /// <summary>I materiali delle distinte di cui il PDF deve elencare il contenuto, per una unità di assieme.</summary>
    private static async Task<Dictionary<int, List<ComponentePdf>>> ComponentiAsync(Preventivo x,
        AllestimentiDbContext db, CancellationToken ct)
    {
        var ids = x.Sezioni.SelectMany(s => s.Righe).Where(r => r.MostraComponenti)
            .Select(r => r.DistintaBaseId).OfType<int>().Distinct().ToList();
        if (ids.Count == 0) return [];
        var righe = await db.DistinteBase.Where(d => ids.Contains(d.Id)).SelectMany(d => d.Righe)
            .Join(db.Articoli, r => r.ArticoloId, a => a.Id, (r, a) => new
            {
                r.DistintaBaseId, r.Ordine, r.Quantita, a.Descrizione,
                Unita = db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).First(),
            })
            .ToListAsync(ct);
        return righe.GroupBy(r => r.DistintaBaseId).ToDictionary(g => g.Key,
            g => g.OrderBy(r => r.Ordine).Select(r => new ComponentePdf(r.Descrizione, r.Quantita, r.Unita)).ToList());
    }
}
