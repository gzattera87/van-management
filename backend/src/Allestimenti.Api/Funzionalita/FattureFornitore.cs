using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Allestimenti.Api.Funzionalita.Importazioni;
using Allestimenti.Domain;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.FatturaPa;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record FatturaFornitoreElencoDto(int Id, string TipoDocumento, string Numero, DateOnly Data, int FornitoreId,
    string Fornitore, decimal Totale, decimal Residuo, bool DaFile);

/// <param name="UltimaImportazione">Per ricordare quando si sono scaricate le fatture dal portale.</param>
public record FattureFornitoreElencoRisposta(List<FatturaFornitoreElencoDto> Elementi, int Totale,
    DateTimeOffset? UltimaImportazione);

public record FatturaFornitoreDto(int Id, string TipoDocumento, string Numero, DateOnly Data, int FornitoreId,
    string Fornitore, decimal Imponibile, decimal Iva, decimal Totale, int? OrdineId, string? Ordine, decimal? TotaleOrdine,
    bool DaFile, List<ScadenzaDto> Scadenze);

public record FatturaFornitoreRequest(int FornitoreId, string Numero, DateOnly Data, decimal Imponibile, decimal Iva,
    string? TipoDocumento = null, int? OrdineId = null, List<ScadenzaRequest>? Scadenze = null);

public record OrdineCollegabileDto(int Id, string Numero, decimal Totale);

public record FatturaAnteprimaDto(string Chiave, string File, StatoElemento Stato, List<string> Errori, int? FornitoreId,
    string? Fornitore, bool NuovoFornitore, string? PartitaIva, string? TipoDocumento, string? Numero, DateOnly? Data,
    decimal Imponibile, decimal Iva, decimal Totale, List<ScadenzaLetta> Scadenze, List<OrdineCollegabileDto> Ordini,
    bool ScadenzeCalcolate);

/// <summary>Cosa fare di un elemento dell'anteprima; senza una scelta si registra senza ordine.</summary>
public record SceltaImportazione(string Chiave, int? OrdineId = null, bool Escludi = false);

public record ScartataImportazioneDto(string File, string? Numero, string Motivo);
public record EsitoFattureDto(int Registrate, List<ScartataImportazioneDto> Scartate);

public class FatturaFornitoreValidator : AbstractValidator<FatturaFornitoreRequest>
{
    public FatturaFornitoreValidator()
    {
        RuleFor(x => x.Numero).NotEmpty().WithMessage("Indica il numero del documento")
            .MaximumLength(FatturaFornitore.LunghezzaNumero);
        RuleFor(x => x.Imponibile).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, true);
        RuleFor(x => x.Iva).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, true);
        RuleFor(x => x.TipoDocumento).Matches("^TD[0-9]{2}$").WithMessage("Tipo di documento non valido");
    }
}

/// <summary>/aziende/{aziendaId}/gestione/fatture-fornitori.</summary>
public static class FattureFornitoreEndpoints
{
    private const string Duplicata = "Questa fattura del fornitore è già registrata";
    private const long LimiteRichiesta = 30 * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static void MapFattureFornitore(this RouteGroupBuilder g)
    {
        g.MapGet("/", ElencoAsync);
        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await SchedaAsync(db, id, ct) is { } x ? Results.Ok(x) : Results.NotFound());
        g.MapGet("/{id:int}/file", FileAsync);
        g.MapPost("/", CreaAsync).Valida<FatturaFornitoreRequest>();
        g.MapDelete("/{id:int}", EliminaAsync);
        g.MapPost("/importazione/anteprima", AnteprimaAsync).WithMetadata(new RequestSizeLimitAttribute(LimiteRichiesta));
        g.MapPost("/importazione/conferma", ConfermaAsync).WithMetadata(new RequestSizeLimitAttribute(LimiteRichiesta));
    }

    private static readonly Ordinamenti<FatturaFornitore> Ordinamenti = new Ordinamenti<FatturaFornitore>(x => x.Id)
        .Campo("data", x => x.Data)
        .Campo("totale", x => x.Totale);

    private static async Task<IResult> ElencoAsync([AsParameters] ParametriElenco p, [FromQuery] int? fornitoreId,
        AllestimentiDbContext db, CancellationToken ct)
    {
        var q = db.FattureFornitore.AsNoTracking();
        if (fornitoreId is { } f) q = q.Where(x => x.FornitoreId == f);
        q = q.CercaOAnche(p.Q,
            modello => x => db.Soggetti.Any(s => s.Id == x.FornitoreId && EF.Functions.ILike(
                AllestimentiDbContext.SenzaAccenti(s.NomeCompleto), AllestimentiDbContext.SenzaAccenti(modello), @"\")),
            x => x.Numero);
        if (Ordinamenti.Applica(q, p.Ordina ?? "-data") is not { } ordinata) return Esiti.Campo("ordina", "Ordinamento non ammesso");
        var dimensione = Math.Clamp(p.Dimensione ?? ParametriElenco.DimensionePredefinita, 1, ParametriElenco.DimensioneMassima);
        var salta = (long)(Math.Max(p.Pagina ?? 1, 1) - 1) * dimensione;
        var totale = await q.CountAsync(ct);
        var elementi = salta >= totale ? [] : await ordinata.Skip((int)salta).Take(dimensione).Select(x => new FatturaFornitoreElencoDto(
            x.Id, x.TipoDocumento, x.Numero, x.Data, x.FornitoreId,
            db.Soggetti.Where(s => s.Id == x.FornitoreId).Select(s => s.NomeCompleto).First(), x.Totale,
            db.Scadenze.Where(s => s.FatturaFornitoreId == x.Id)
                .Sum(s => s.Importo - db.Pagamenti.Where(g => g.ScadenzaId == s.Id).Sum(g => g.Importo)),
            x.ChiaveXml != null)).ToListAsync(ct);
        var ultima = await db.FattureFornitore.Where(x => x.ChiaveXml != null).MaxAsync(x => (DateTimeOffset?)x.CreatoIl, ct);
        return Results.Ok(new FattureFornitoreElencoRisposta(elementi, totale, ultima));
    }

    private static async Task<FatturaFornitoreDto?> SchedaAsync(AllestimentiDbContext db, int id, CancellationToken ct)
    {
        if (await db.FattureFornitore.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) is not { } f) return null;
        var fornitore = await db.Soggetti.Where(s => s.Id == f.FornitoreId).Select(s => s.NomeCompleto).FirstAsync(ct);
        var ordine = f.OrdineId is { } o
            ? await db.OrdiniFornitore.AsNoTracking().Where(x => x.Id == o).Select(x => new { x.Numero, x.Anno, x.Totale }).FirstAsync(ct)
            : null;
        var scadenze = await db.Scadenze.AsNoTracking().Where(s => s.FatturaFornitoreId == id).OrderBy(s => s.Data).ThenBy(s => s.Id)
            .Select(s => new ScadenzaDto(s.Id, s.Data, s.Importo,
                db.Pagamenti.Where(p => p.ScadenzaId == s.Id).Sum(p => p.Importo))).ToListAsync(ct);
        return new FatturaFornitoreDto(f.Id, f.TipoDocumento, f.Numero, f.Data, f.FornitoreId, fornitore, f.Imponibile, f.Iva,
            f.Totale, f.OrdineId, ordine is null ? null : $"{ordine.Numero}/{ordine.Anno}", ordine?.Totale, f.ChiaveXml is not null,
            scadenze);
    }

    private static async Task<IResult> FileAsync(int id, AllestimentiDbContext db, IArchivioFile archivio, CancellationToken ct)
    {
        if (await db.FattureFornitore.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, ct) is not { ChiaveXml: { } chiave } f)
            return Results.NotFound();
        var nome = $"fattura-{f.Id}{(chiave.EndsWith(".p7m", StringComparison.Ordinal) ? ".xml.p7m" : ".xml")}";
        var url = await archivio.UrlFirmatoAsync(chiave, PreventiviEndpoints.DurataUrl, ct);
        if (!url.IsFile) return Results.Ok(new { url = url.AbsoluteUri });
        return await archivio.LeggiAsync(chiave, ct) is { } file ? Results.File(file, "application/octet-stream", nome) : Results.NotFound();
    }

    private static List<Scadenza> Scadenze(FatturaFornitore f, IEnumerable<ScadenzaLetta> righe, ContestoRichiesta ctx)
    {
        var nota = f.TipoDocumento == FatturaFornitore.NotaCredito;
        var descrizione = $"{(nota ? "Nota di credito" : "Fattura")} {f.Numero} del {f.Data:dd/MM/yyyy}";
        return [.. righe.Select(r =>
        {
            var s = new Scadenza
            {
                Verso = VersoScadenza.Pagamento, FatturaFornitoreId = f.Id, SoggettoId = f.FornitoreId, Data = r.Data,
                Importo = nota ? -r.Importo : r.Importo, Descrizione = descrizione,
            };
            s.Firma(ctx, true);
            return s;
        })];
    }

    /// <summary>
    /// Le scadenze dalla condizione di acquisto del fornitore, per chi non le ha indicate. Null se non si applica: nota
    /// di credito, fornitore senza condizione attiva. La predefinita dell'azienda non vale: è un accordo con i clienti.
    /// </summary>
    private static async Task<List<ScadenzaLetta>?> DallaCondizioneAsync(AllestimentiDbContext db, int? condizioneId,
        string tipoDocumento, DateOnly data, decimal totale, CancellationToken ct)
    {
        if (condizioneId is null || tipoDocumento == FatturaFornitore.NotaCredito || totale <= 0) return null;
        var condizione = await db.CondizioniPagamento.AsNoTracking().Include(c => c.Rate)
            .FirstOrDefaultAsync(c => c.Id == condizioneId && c.Attivo, ct);
        return condizione is null ? null
            : [.. CalcolatoreScadenze.Calcola(data, totale, condizione.RateOrdinate())
                .Select(s => new ScadenzaLetta(s.Data, s.Importo))];
    }

    private static async Task<bool> OrdineValidoAsync(AllestimentiDbContext db, int ordineId, int fornitoreId, CancellationToken ct)
        => await db.OrdiniFornitore.AnyAsync(o => o.Id == ordineId && o.FornitoreId == fornitoreId
            && (o.Stato == StatoOrdine.Inviato || o.Stato == StatoOrdine.Chiuso), ct);

    private static async Task<IResult> CreaAsync(FatturaFornitoreRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        CancellationToken ct)
    {
        if (!await db.Soggetti.AnyAsync(s => s.Id == req.FornitoreId && s.Fornitore, ct))
            return Esiti.Campo("fornitoreId", "Fornitore non valido");
        if (req.OrdineId is { } o && !await OrdineValidoAsync(db, o, req.FornitoreId, ct))
            return Esiti.Campo("ordineId", "Ordine non valido per questo fornitore");
        var totale = req.Imponibile + req.Iva;
        if (totale <= 0 || totale > 9_999_999_999.99m) return Esiti.Campo("imponibile", "Il totale deve essere positivo");
        if (req.Scadenze is { Count: > 0 } && (req.Scadenze.Any(s => s.Importo <= 0) || req.Scadenze.Sum(s => s.Importo) != totale))
            return Esiti.Campo("scadenze", $"Le scadenze devono sommare al totale della fattura ({totale:0.00} €)");
        var numero = req.Numero.Trim();
        if (await db.FattureFornitore.AnyAsync(x => x.FornitoreId == req.FornitoreId && x.Numero == numero && x.Data == req.Data, ct))
            return Esiti.Conflitto(Duplicata);

        var f = new FatturaFornitore
        {
            FornitoreId = req.FornitoreId, TipoDocumento = req.TipoDocumento ?? "TD01", Numero = numero, Data = req.Data,
            Imponibile = req.Imponibile, Iva = req.Iva, Totale = totale, OrdineId = req.OrdineId,
        };
        f.Firma(ctx, true);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.FattureFornitore.Add(f);
        if (await db.SalvaOConflittoAsync(Duplicata, ct) is { } conflitto) return conflitto;
        var condizioneId = await db.Soggetti.Where(s => s.Id == f.FornitoreId).Select(s => s.CondizioneAcquistoId).FirstAsync(ct);
        var righe = req.Scadenze is { Count: > 0 }
            ? req.Scadenze.Select(s => new ScadenzaLetta(s.Data, s.Importo))
            : await DallaCondizioneAsync(db, condizioneId, f.TipoDocumento, f.Data, totale, ct)
                ?? [new ScadenzaLetta(req.Data, totale)];
        db.Scadenze.AddRange(Scadenze(f, righe, ctx));
        if (await db.SalvaOConflittoAsync(Duplicata, ct) is { } conflitto2) return conflitto2;
        await tx.CommitAsync(ct);
        return Results.Created((string?)null, await SchedaAsync(db, f.Id, ct));
    }

    private static async Task<IResult> EliminaAsync(int id, AllestimentiDbContext db, IArchivioFile archivio,
        ILogger<FatturaFornitore> log, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.FattureFornitore.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } f) return Results.NotFound();
        // Le scadenze si bloccano: un pagamento registrato nel frattempo aspetta.
        var scadenze = await db.Scadenze.FromSql($"""SELECT * FROM "Scadenze" WHERE "FatturaFornitoreId" = {id} FOR UPDATE""")
            .ToListAsync(ct);
        var ids = scadenze.Select(s => s.Id).ToList();
        if (await db.Pagamenti.AnyAsync(p => ids.Contains(p.ScadenzaId), ct))
            return Esiti.Conflitto("La fattura ha dei pagamenti: eliminali prima");
        db.Scadenze.RemoveRange(scadenze);
        if (await db.SalvaOConflittoAsync(Duplicata, ct) is { } conflitto) return conflitto;
        db.FattureFornitore.Remove(f);
        if (await db.SalvaOConflittoAsync(Duplicata, ct) is { } conflitto2) return conflitto2;
        await tx.CommitAsync(ct);
        if (f.ChiaveXml is { } chiave) await CommesseEndpoints.ProvaEliminaAsync(archivio, chiave, log, ct);
        return Results.NoContent();
    }

    // --- Importazione ---

    private sealed record Elemento(string Chiave, FileRicevuto File, FatturaLetta? Fattura, List<string> Errori)
    {
        public Soggetto? Fornitore { get; set; }
        public bool GiaPresente { get; set; }
        public StatoElemento Stato => Errori.Count > 0 ? StatoElemento.Errore
            : GiaPresente ? StatoElemento.GiaPresente : StatoElemento.Valido;
    }

    /// <summary>Il soggetto con quella partita IVA o, se non c'è, con quel codice fiscale.</summary>
    private static async Task<Soggetto?> TrovaFornitoreAsync(AllestimentiDbContext db, FornitoreLetto f, CancellationToken ct)
        => (f.PartitaIva is null ? null
               : await db.Soggetti.FirstOrDefaultAsync(s => s.PartitaIva == f.PartitaIva && s.IdPaese == f.IdPaese, ct))
           ?? (f.CodiceFiscale is null ? null
               : await db.Soggetti.FirstOrDefaultAsync(s => s.CodiceFiscale == f.CodiceFiscale, ct));

    /// <summary>Legge i file caricati (solo in memoria) e segna errori e già presenti. Il client non è fidato: la conferma
    /// ripete la lettura.</summary>
    private static async Task<(List<Elemento> Elementi, IResult? Errore)> LeggiAsync(IFormCollection form,
        AllestimentiDbContext db, int aziendaId, CancellationToken ct)
    {
        if (form.Files.Count == 0) return ([], Esiti.Campo("file", "Seleziona almeno un file"));
        var file = new List<FileRicevuto>();
        foreach (var caricato in form.Files)
        {
            using var memoria = new MemoryStream();
            await caricato.CopyToAsync(memoria, ct);
            file.AddRange(LettoreFatturaPa.Apri(caricato.FileName, memoria.ToArray()));
            if (file.Count > LettoreFatturaPa.MassimoFile)
                return ([], Esiti.Campo("file", $"Al massimo {LettoreFatturaPa.MassimoFile} file per volta"));
        }

        var piva = await db.Aziende.Where(a => a.Id == aziendaId).Select(a => a.PartitaIva).FirstAsync(ct);
        if (string.IsNullOrWhiteSpace(piva))
            return ([], Esiti.Campo("file", "Prima di importare indica la partita IVA dell'azienda nelle Impostazioni"));

        var elementi = new List<Elemento>();
        var viste = new HashSet<(string, string, DateOnly)>();
        for (var i = 0; i < file.Count; i++)
        {
            var x = file[i];
            IReadOnlyList<FatturaLetta> fatture;
            try
            {
                if (x.Errore is not null) throw new FatturaNonValidaException(x.Errore);
                fatture = LettoreFatturaPa.Leggi(x.Nome, x.Contenuto);
            }
            catch (FatturaNonValidaException e)
            {
                elementi.Add(new Elemento($"{i}", x, null, [e.Message]));
                continue;
            }
            for (var n = 0; n < fatture.Count; n++)
            {
                var f = fatture[n];
                var e = new Elemento($"{i}-{n}", x, f, []);
                if (!string.Equals(f.DestinatarioPartitaIva, piva, StringComparison.OrdinalIgnoreCase))
                    e.Errori.Add($"La fattura è intestata a un'altra partita IVA ({f.DestinatarioPartitaIva ?? "nessuna"})");
                else
                {
                    e.Fornitore = await TrovaFornitoreAsync(db, f.Fornitore, ct);
                    e.GiaPresente = !viste.Add((f.Fornitore.PartitaIva ?? f.Fornitore.CodiceFiscale!, f.Numero, f.Data))
                        || (e.Fornitore is { } s && await db.FattureFornitore
                            .AnyAsync(g => g.FornitoreId == s.Id && g.Numero == f.Numero && g.Data == f.Data, ct));
                }
                elementi.Add(e);
            }
        }
        return (elementi, null);
    }

    private static string Nome(FornitoreLetto f) => f.Denominazione ?? $"{f.Cognome} {f.Nome}".Trim();

    private static async Task<IResult> AnteprimaAsync(HttpRequest request, AllestimentiDbContext db, IAziendaCorrente azienda,
        CancellationToken ct)
    {
        if (!request.HasFormContentType) return Esiti.Campo("file", "Seleziona almeno un file");
        var (elementi, errore) = await LeggiAsync(await request.ReadFormAsync(ct), db, azienda.Id, ct);
        if (errore is not null) return errore;

        var fornitori = elementi.Select(e => e.Fornitore?.Id).OfType<int>().Distinct().ToList();
        var ordini = await db.OrdiniFornitore.AsNoTracking()
            .Where(o => fornitori.Contains(o.FornitoreId) && (o.Stato == StatoOrdine.Inviato || o.Stato == StatoOrdine.Chiuso))
            .OrderByDescending(o => o.Data).ToListAsync(ct);
        var calcolate = new Dictionary<string, List<ScadenzaLetta>>();
        foreach (var e in elementi)
            if (e.Stato == StatoElemento.Valido && e.Fattura is { ScadenzeDalFile: false } l
                && await DallaCondizioneAsync(db, e.Fornitore?.CondizioneAcquistoId, l.TipoDocumento, l.Data, l.Totale, ct) is { } s)
                calcolate[e.Chiave] = s;
        return Results.Ok(elementi.Select(e => new FatturaAnteprimaDto(e.Chiave, e.File.Nome, e.Stato, e.Errori, e.Fornitore?.Id,
            e.Fattura is null ? null : e.Fornitore?.NomeCompleto ?? Nome(e.Fattura.Fornitore),
            e.Stato == StatoElemento.Valido && e.Fornitore is null, e.Fattura?.Fornitore.PartitaIva, e.Fattura?.TipoDocumento,
            e.Fattura?.Numero, e.Fattura?.Data, e.Fattura?.Imponibile ?? 0, e.Fattura?.Iva ?? 0, e.Fattura?.Totale ?? 0,
            [.. calcolate.GetValueOrDefault(e.Chiave) ?? e.Fattura?.Scadenze ?? []],
            [.. ordini.Where(o => o.FornitoreId == e.Fornitore?.Id)
                .Select(o => new OrdineCollegabileDto(o.Id, $"{o.Numero}/{o.Anno}", o.Totale))],
            calcolate.ContainsKey(e.Chiave))));
    }

    private static string? Taglia(string? testo, int lunghezza)
        => testo is null || testo.Length <= lunghezza ? testo : testo[..lunghezza];

    private static Soggetto Nuovo(FornitoreLetto f) => new()
    {
        Forma = f.Denominazione is null ? FormaSoggetto.Privato : FormaSoggetto.Azienda, Fornitore = true,
        Denominazione = Taglia(f.Denominazione, 120), Nome = f.Denominazione is null ? Taglia(f.Nome, 60) : null,
        Cognome = f.Denominazione is null ? Taglia(f.Cognome, 60) : null, IdPaese = Taglia(f.IdPaese, 2)!,
        PartitaIva = Taglia(f.PartitaIva, 28), CodiceFiscale = Taglia(f.CodiceFiscale, 16), Via = Taglia(f.Via, 150),
        Cap = Taglia(f.Cap, 10), Comune = Taglia(f.Comune, 80), Provincia = f.Provincia is { Length: 2 } ? f.Provincia : null,
        Email = Taglia(f.Email, 256), Telefono = Taglia(f.Telefono, 30),
    };

    /// <summary>I documenti sono indipendenti: i validi si registrano anche se altri non lo sono.</summary>
    private static async Task<IResult> ConfermaAsync(HttpRequest request, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, IArchivioFile archivio, ILogger<FatturaFornitore> log, CancellationToken ct)
    {
        if (!request.HasFormContentType) return Esiti.Campo("file", "Seleziona almeno un file");
        var form = await request.ReadFormAsync(ct);
        Dictionary<string, SceltaImportazione> scelte;
        try
        {
            scelte = (JsonSerializer.Deserialize<List<SceltaImportazione>>(form["scelte"].FirstOrDefault() ?? "[]", Json) ?? [])
                .ToDictionary(s => s.Chiave);
        }
        catch (Exception e) when (e is JsonException or ArgumentException)
        {
            return Esiti.Campo("scelte", "Scelte non leggibili");
        }
        var (elementi, errore) = await LeggiAsync(form, db, azienda.Id, ct);
        if (errore is not null) return errore;

        var registrate = 0;
        var scartate = new List<ScartataImportazioneDto>();
        foreach (var e in elementi)
        {
            var scelta = scelte.GetValueOrDefault(e.Chiave);
            if (scelta?.Escludi == true) continue;
            var letta = e.Fattura;
            var motivo = e.Stato switch
            {
                StatoElemento.Errore => string.Join("; ", e.Errori),
                StatoElemento.GiaPresente => "Già presente",
                _ => await RegistraAsync(e, scelta?.OrdineId, db, ctx, azienda.Id, archivio, log, ct),
            };
            if (motivo is null) registrate++;
            else scartate.Add(new ScartataImportazioneDto(e.File.Nome, letta?.Numero, motivo));
        }
        return Results.Ok(new EsitoFattureDto(registrate, scartate));
    }

    /// <summary>Registra un documento in una transazione propria; null se è andata bene, altrimenti il motivo.</summary>
    private static async Task<string?> RegistraAsync(Elemento e, int? ordineId, AllestimentiDbContext db, ContestoRichiesta ctx,
        int aziendaId, IArchivioFile archivio, ILogger log, CancellationToken ct)
    {
        var letta = e.Fattura!;
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        string? chiave = null;
        try
        {
            var fornitore = await TrovaFornitoreAsync(db, letta.Fornitore, ct);
            if (fornitore is null)
            {
                fornitore = Nuovo(letta.Fornitore);
                fornitore.Firma(ctx, true);
                db.Soggetti.Add(fornitore);
            }
            else if (!fornitore.Fornitore)
            {
                fornitore.Fornitore = true;
                fornitore.Firma(ctx, false);
            }
            await db.SaveChangesAsync(ct);
            if (ordineId is { } o && !await OrdineValidoAsync(db, o, fornitore.Id, ct)) return "Ordine non valido per questo fornitore";

            var estensione = e.File.Nome.EndsWith(".p7m", StringComparison.OrdinalIgnoreCase) ? ".xml.p7m" : ".xml";
            chiave = $"documenti/{aziendaId}/fatture-fornitori/{letta.Data.Year}/{Guid.NewGuid():N}{estensione}";
            var f = new FatturaFornitore
            {
                FornitoreId = fornitore.Id, TipoDocumento = letta.TipoDocumento, Numero = letta.Numero, Data = letta.Data,
                Imponibile = letta.Imponibile, Iva = letta.Iva, Totale = letta.Totale, OrdineId = ordineId, ChiaveXml = chiave,
            };
            f.Firma(ctx, true);
            db.FattureFornitore.Add(f);
            await db.SaveChangesAsync(ct);
            var righe = letta.ScadenzeDalFile ? null : await DallaCondizioneAsync(db, fornitore.CondizioneAcquistoId,
                letta.TipoDocumento, letta.Data, letta.Totale, ct);
            db.Scadenze.AddRange(Scadenze(f, righe ?? letta.Scadenze, ctx));
            await db.SaveChangesAsync(ct);
            using (var contenuto = new MemoryStream(e.File.Contenuto))
                await archivio.SalvaAsync(chiave, contenuto, "application/octet-stream", ct);
            await tx.CommitAsync(ct);
            return null;
        }
        catch (DbUpdateException x) when (x.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return "Già presente";
        }
        catch (Exception x) when (x is not OperationCanceledException)
        {
            log.LogError(x, "Importazione di {File} non riuscita", e.File.Nome);
            if (chiave is not null) await CommesseEndpoints.ProvaEliminaAsync(archivio, chiave, log, ct);
            return "Registrazione non riuscita: riprova";
        }
    }
}
