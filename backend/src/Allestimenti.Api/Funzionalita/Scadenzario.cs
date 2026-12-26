using System.Globalization;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>/aziende/{aziendaId}/gestione: scadenze, incassi, pagamenti, solleciti e previsione di cassa.</summary>
public static class ScadenzarioEndpoints
{
    public const int MassimoRipetizioni = 60;
    private const string Cambiata = "La scadenza è cambiata nel frattempo: ricarica";

    private sealed class Vista
    {
        public required Scadenza S { get; init; }
        public required decimal Pagato { get; init; }
    }

    private static readonly Ordinamenti<Vista> Ordinamenti = new Ordinamenti<Vista>(x => x.S.Id)
        .Campo("data", x => x.S.Data)
        .Campo("importo", x => x.S.Importo)
        .Campo("residuo", x => x.S.Importo - x.Pagato);

    public static void MapScadenzario(this RouteGroupBuilder g)
    {
        g.MapGet("/scadenze", ElencoAsync);
        g.MapGet("/scadenze/previsione", PrevisioneAsync);
        g.MapGet("/scadenze/{id:int}", async (int id, AllestimentiDbContext db, IAziendaCorrente azienda, TimeProvider clock,
                CancellationToken ct) =>
            await SchedaAsync(db, id, await db.OggiAsync(azienda.Id, clock, ct), ct) is { } x ? Results.Ok(x) : Results.NotFound());
        g.MapPost("/scadenze", CreaAsync).Valida<ScadenzaLiberaRequest>();
        g.MapPut("/scadenze/{id:int}", SalvaAsync).Valida<ScadenzaLiberaRequest>();
        g.MapDelete("/scadenze/{id:int}", EliminaAsync);
        g.MapPost("/scadenze/{id:int}/pagamenti", PagaAsync).Valida<PagamentoRequest>();
        g.MapDelete("/pagamenti/{id:int}", AnnullaPagamentoAsync);
        g.MapPost("/scadenze/compensa", CompensaAsync);
        g.MapPost("/scadenze/{id:int}/sollecitata", SollecitaAsync);
        g.MapGet("/pagamenti/registro", RegistroAsync);
    }

    private static IQueryable<Vista> Viste(AllestimentiDbContext db, IQueryable<Scadenza> q)
        => q.Select(s => new Vista { S = s, Pagato = db.Pagamenti.Where(p => p.ScadenzaId == s.Id).Sum(p => p.Importo) });

    private static async Task<List<ScadenzaElencoDto>> DtoAsync(AllestimentiDbContext db, List<Vista> viste, DateOnly oggi,
        CancellationToken ct)
    {
        var ids = viste.Select(v => v.S.SoggettoId).OfType<int>().Distinct().ToList();
        var nomi = await db.Soggetti.Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.NomeCompleto, ct);
        // La modalità prevista: quella della fattura emessa, o quella di acquisto che il fornitore ha oggi.
        var fatture = viste.Select(v => v.S.FatturaId).OfType<int>().Distinct().ToList();
        var daFattura = await db.Fatture.Where(f => fatture.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, f => new { Nome = f.ModalitaNome, Codice = f.ModalitaPagamento }, ct);
        var fornitori = viste.Where(v => v.S.FatturaFornitoreId != null).Select(v => v.S.SoggettoId).OfType<int>().Distinct().ToList();
        var daFornitore = await (from s in db.Soggetti
                                 join m in db.ModalitaPagamento on s.ModalitaAcquistoId equals m.Id
                                 where fornitori.Contains(s.Id)
                                 select new { s.Id, m.Nome, m.Codice }).ToDictionaryAsync(x => x.Id, ct);
        return [.. viste.Select(v =>
        {
            var s = v.S;
            var residuo = s.Importo - v.Pagato;
            string? modalita = null, codice = null;
            if (s.FatturaId is { } fid && daFattura.TryGetValue(fid, out var f)) (modalita, codice) = (f.Nome, f.Codice);
            else if (s.FatturaFornitoreId is not null && s.SoggettoId is { } sid && daFornitore.TryGetValue(sid, out var m))
                (modalita, codice) = (m.Nome, m.Codice);
            return new ScadenzaElencoDto(s.Id, s.Verso, s.Data, s.Descrizione, s.SoggettoId,
                s.SoggettoId is { } id ? nomi.GetValueOrDefault(id) : null, s.FatturaId, s.FatturaFornitoreId, s.Importo,
                v.Pagato, residuo, residuo != 0 && s.Data < oggi, s.SollecitataIl, s.SerieId is not null, s.Note, modalita,
                MetodoDa(codice));
        })];
    }

    /// <summary>Il metodo da proporre registrando il pagamento; senza modalità, il bonifico.</summary>
    private static MetodoPagamento MetodoDa(string? codice) => codice switch
    {
        null or "MP05" => MetodoPagamento.Bonifico,
        "MP01" => MetodoPagamento.Contanti,
        "MP08" => MetodoPagamento.Carta,
        _ => MetodoPagamento.Altro,
    };

    private static async Task<IResult> ElencoAsync([AsParameters] ParametriElenco p, [FromQuery] string? verso,
        [FromQuery] string? stato, [FromQuery] DateOnly? dal, [FromQuery] DateOnly? al, [FromQuery] int? soggettoId,
        [FromQuery] int? commessaId, [FromQuery] int? modalitaId, AllestimentiDbContext db, IAziendaCorrente azienda,
        TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var q = db.Scadenze.AsNoTracking();
        if (verso is not null)
        {
            if (!Enum.TryParse<VersoScadenza>(verso, out var v) || !Enum.IsDefined(v)) return Esiti.Campo("verso", "Verso non riconosciuto");
            q = q.Where(x => x.Verso == v);
        }
        if (dal is { } d) q = q.Where(x => x.Data >= d);
        if (al is { } a) q = q.Where(x => x.Data <= a);
        if (soggettoId is { } soggetto) q = q.Where(x => x.SoggettoId == soggetto);
        if (commessaId is { } commessa)
            q = q.Where(x => db.Fatture.Any(f => f.Id == x.FatturaId && f.CommessaId == commessa));
        if (modalitaId is { } modalita)
            q = q.Where(x => db.Fatture.Any(f => f.Id == x.FatturaId && f.ModalitaPagamentoId == modalita)
                || x.FatturaFornitoreId != null
                    && db.Soggetti.Any(s => s.Id == x.SoggettoId && s.ModalitaAcquistoId == modalita));
        q = q.CercaOAnche(p.Q,
            modello => x => db.Soggetti.Any(s => s.Id == x.SoggettoId && EF.Functions.ILike(
                AllestimentiDbContext.SenzaAccenti(s.NomeCompleto), AllestimentiDbContext.SenzaAccenti(modello), @"\")),
            x => x.Descrizione, x => x.Note);

        var viste = Viste(db, q);
        switch (stato)
        {
            case null or "" or "Tutte": break;
            case "Aperte": viste = viste.Where(x => x.S.Importo != x.Pagato); break;
            case "Scadute": viste = viste.Where(x => x.S.Importo != x.Pagato && x.S.Data < oggi); break;
            case "Saldate": viste = viste.Where(x => x.S.Importo == x.Pagato); break;
            default: return Esiti.Campo("stato", "Stato non riconosciuto");
        }
        if (Ordinamenti.Applica(viste, p.Ordina) is not { } ordinata) return Esiti.Campo("ordina", "Ordinamento non ammesso");

        var somme = await viste.GroupBy(_ => 1).Select(g => new
        {
            Quante = g.Count(),
            Residuo = g.Sum(x => x.S.Importo - x.Pagato),
            Scaduto = g.Sum(x => x.S.Data < oggi ? x.S.Importo - x.Pagato : 0),
        }).FirstOrDefaultAsync(ct);
        var dimensione = Math.Clamp(p.Dimensione ?? ParametriElenco.DimensionePredefinita, 1, ParametriElenco.DimensioneMassima);
        var salta = (long)(Math.Max(p.Pagina ?? 1, 1) - 1) * dimensione;
        var pagina = somme is null || salta >= somme.Quante ? [] : await ordinata.Skip((int)salta).Take(dimensione).ToListAsync(ct);
        return Results.Ok(new ScadenzeElencoRisposta(await DtoAsync(db, pagina, oggi, ct), somme?.Quante ?? 0,
            somme?.Residuo ?? 0, somme?.Scaduto ?? 0));
    }

    private static async Task<ScadenzaSchedaDto?> SchedaAsync(AllestimentiDbContext db, int id, DateOnly oggi, CancellationToken ct)
    {
        if (await Viste(db, db.Scadenze.AsNoTracking().Where(s => s.Id == id)).FirstOrDefaultAsync(ct) is not { } vista) return null;
        var pagamenti = await db.Pagamenti.AsNoTracking().Where(p => p.ScadenzaId == id).OrderBy(p => p.Data).ThenBy(p => p.Id)
            .ToListAsync(ct);
        var autori = await CommesseEndpoints.NomiDipendentiAsync(db,
            [.. pagamenti.Select(p => p.CreatoDaId).OfType<int>().Distinct()], ct);
        return new ScadenzaSchedaDto((await DtoAsync(db, [vista], oggi, ct))[0],
            [.. pagamenti.Select(p => new PagamentoDto(p.Id, p.Data, p.Importo, p.Metodo, p.Note, p.CompensazioneId is not null,
                p.CreatoDaId is { } d ? autori.GetValueOrDefault(d) : null))]);
    }

    // --- Scadenze libere ---

    private static async Task<bool> SoggettoValidoAsync(AllestimentiDbContext db, int? id, CancellationToken ct)
        => id is null || await db.Soggetti.AnyAsync(s => s.Id == id, ct);

    private static string? Pulito(string? testo) => string.IsNullOrWhiteSpace(testo) ? null : testo.Trim();

    private static async Task<IResult> CreaAsync(ScadenzaLiberaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        CancellationToken ct)
    {
        if (!await SoggettoValidoAsync(db, req.SoggettoId, ct)) return Esiti.Campo("soggettoId", "Soggetto non valido");
        var date = new List<DateOnly> { req.Data };
        if (req.RipetiFino is { } fino)
        {
            if (fino < req.Data) return Esiti.Campo("ripetiFino", "La ripetizione finisce prima della prima scadenza");
            // Sempre a partire dalla prima data: il 31 gennaio dà 28 febbraio e poi di nuovo 31 marzo.
            for (var i = 1; date.Count <= MassimoRipetizioni && req.Data.AddMonths(i) <= fino; i++) date.Add(req.Data.AddMonths(i));
            if (date.Count > MassimoRipetizioni)
                return Esiti.Campo("ripetiFino", $"Al massimo {MassimoRipetizioni} scadenze per volta");
        }
        Guid? serie = date.Count > 1 ? Guid.NewGuid() : null;
        var nuove = date.Select(data => new Scadenza
        {
            Verso = req.Verso, Descrizione = req.Descrizione.Trim(), Data = data, Importo = req.Importo,
            SoggettoId = req.SoggettoId, Note = Pulito(req.Note), SerieId = serie,
        }).ToList();
        foreach (var s in nuove) s.Firma(ctx, true);
        db.Scadenze.AddRange(nuove);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Created((string?)null, new { id = nuove[0].Id, quante = nuove.Count });
    }

    /// <summary>La scadenza con la riga bloccata fino alla fine della transazione: due pagamenti insieme non superano il residuo.</summary>
    private static async Task<Scadenza?> BloccaAsync(AllestimentiDbContext db, int id, CancellationToken ct)
        => (await db.Scadenze.FromSql($"""SELECT * FROM "Scadenze" WHERE "Id" = {id} FOR UPDATE""").ToListAsync(ct)).SingleOrDefault();

    private static Task<decimal> PagatoAsync(AllestimentiDbContext db, int scadenzaId, CancellationToken ct)
        => db.Pagamenti.Where(p => p.ScadenzaId == scadenzaId).SumAsync(p => p.Importo, ct);

    private static IResult? SoloLibere(Scadenza s) => s.FatturaId is null && s.FatturaFornitoreId is null
        ? null
        : Esiti.Conflitto("La scadenza nasce da una fattura: non si modifica né si elimina da qui");

    private static async Task<IResult> SalvaAsync(int id, ScadenzaLiberaRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await BloccaAsync(db, id, ct) is not { } x) return Results.NotFound();
        if (SoloLibere(x) is { } vietato) return vietato;
        if (req.Verso != x.Verso) return Esiti.Campo("verso", "Il verso non si cambia");
        if (!await SoggettoValidoAsync(db, req.SoggettoId, ct)) return Esiti.Campo("soggettoId", "Soggetto non valido");

        var daCambiare = new List<Scadenza> { x };
        if (req.TutteLeSuccessive && x.SerieId is { } serie)
        {
            var successive = await db.Scadenze.Where(s => s.SerieId == serie && s.Id != x.Id && s.Data > x.Data
                && !db.Pagamenti.Any(p => p.ScadenzaId == s.Id)).ToListAsync(ct);
            // Con le successive cambiano solo le non pagate, compresa quella scelta.
            if (await db.Pagamenti.AnyAsync(p => p.ScadenzaId == x.Id, ct)) daCambiare.Clear();
            daCambiare.AddRange(successive);
        }
        else if (await PagatoAsync(db, x.Id, ct) > req.Importo)
            return Esiti.Conflitto("L'importo non può scendere sotto quanto già pagato");

        var dataDiPartenza = x.Data;
        foreach (var s in daCambiare)
        {
            var mesi = (s.Data.Year - dataDiPartenza.Year) * 12 + s.Data.Month - dataDiPartenza.Month;
            if (req.Data != dataDiPartenza) s.Data = req.Data.AddMonths(mesi);
            s.Descrizione = req.Descrizione.Trim();
            s.Importo = req.Importo;
            s.SoggettoId = req.SoggettoId;
            s.Note = Pulito(req.Note);
            s.Firma(ctx, false);
        }
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        return Results.Ok(new { id, quante = daCambiare.Count });
    }

    private static async Task<IResult> EliminaAsync(int id, AllestimentiDbContext db, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await BloccaAsync(db, id, ct) is not { } x) return Results.NotFound();
        if (SoloLibere(x) is { } vietato) return vietato;
        if (await db.Pagamenti.AnyAsync(p => p.ScadenzaId == id, ct))
            return Esiti.Conflitto("La scadenza ha dei pagamenti: eliminali prima");
        db.Scadenze.Remove(x);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }

    // --- Pagamenti ---

    private static async Task<IResult> PagaAsync(int id, PagamentoRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var data = req.Data ?? oggi;
        if (data > oggi) return Esiti.Campo("data", "La data del pagamento non può essere futura");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await BloccaAsync(db, id, ct) is not { } s) return Results.NotFound();
        var totale = await PagatoAsync(db, id, ct) + req.Importo;
        // Il totale pagato resta tra zero e l'importo: oltre è troppo, sotto zero è un rimborso di soldi mai presi.
        if (totale < Math.Min(0, s.Importo) || totale > Math.Max(0, s.Importo))
            return Esiti.Conflitto("Il pagamento supera il residuo della scadenza");
        var p = new Pagamento { ScadenzaId = id, Data = data, Importo = req.Importo, Metodo = req.Metodo, Note = Pulito(req.Note) };
        p.Firma(ctx, true);
        db.Pagamenti.Add(p);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        return Results.Created((string?)null, await SchedaAsync(db, id, oggi, ct));
    }

    private static async Task<IResult> AnnullaPagamentoAsync(int id, AllestimentiDbContext db, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // I pagamenti non hanno l'azienda: si passa dalla scadenza, che è filtrata.
        var p = await db.Pagamenti.FirstOrDefaultAsync(x => x.Id == id && db.Scadenze.Any(s => s.Id == x.ScadenzaId), ct);
        if (p is null) return Results.NotFound();
        var daEliminare = p.CompensazioneId is { } c
            ? await db.Pagamenti.Where(x => x.CompensazioneId == c && db.Scadenze.Any(s => s.Id == x.ScadenzaId)).ToListAsync(ct)
            : [p];
        foreach (var scadenzaId in daEliminare.Select(x => x.ScadenzaId).Distinct().Order())
            await BloccaAsync(db, scadenzaId, ct);
        db.Pagamenti.RemoveRange(daEliminare);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> CompensaAsync(CompensaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // In ordine di Id, per non bloccarsi a vicenda.
        var lette = new Dictionary<int, Scadenza>();
        foreach (var id in new[] { req.ScadenzaId, req.NotaId }.Distinct().Order())
        {
            if (await BloccaAsync(db, id, ct) is not { } s) return Results.NotFound();
            lette[id] = s;
        }
        var fattura = lette[req.ScadenzaId];
        var nota = lette[req.NotaId];
        if (fattura.Verso != nota.Verso || fattura.SoggettoId is null || fattura.SoggettoId != nota.SoggettoId)
            return Esiti.Conflitto("Si compensano solo documenti dello stesso soggetto, entrambi da incassare o da pagare");
        var daFattura = fattura.Importo - await PagatoAsync(db, fattura.Id, ct);
        var daNota = nota.Importo - await PagatoAsync(db, nota.Id, ct);
        if (daFattura <= 0 || daNota >= 0) return Esiti.Conflitto("Servono una fattura aperta e una nota di credito aperta");

        var importo = Math.Min(daFattura, -daNota);
        var compensazione = Guid.NewGuid();
        foreach (var (scadenza, segno, altra) in new[] { (fattura, 1, nota), (nota, -1, fattura) })
        {
            var p = new Pagamento
            {
                ScadenzaId = scadenza.Id, Data = oggi, Importo = segno * importo, Metodo = MetodoPagamento.Altro,
                Note = $"Compensazione con {altra.Descrizione}", CompensazioneId = compensazione,
            };
            p.Firma(ctx, true);
            db.Pagamenti.Add(p);
        }
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        return Results.Ok(await SchedaAsync(db, fattura.Id, oggi, ct));
    }

    // --- Sollecito ---

    private static async Task<IResult> SollecitaAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        if (await db.Scadenze.FirstOrDefaultAsync(s => s.Id == id, ct) is not { } s) return Results.NotFound();
        var residuo = s.Importo - await PagatoAsync(db, id, ct);
        if (s.Verso != VersoScadenza.Incasso || residuo <= 0 || s.Data >= oggi)
            return Esiti.Conflitto("Si sollecita solo un incasso scaduto e non saldato");

        var a = await db.Aziende.AsNoTracking().FirstAsync(x => x.Id == azienda.Id, ct);
        var cliente = await db.Soggetti.AsNoTracking().FirstOrDefaultAsync(x => x.Id == s.SoggettoId, ct);
        var it = CultureInfo.GetCultureInfo("it-IT");
        var righe = new List<string>
        {
            "Buongiorno,", "",
            $"ci risulta ancora da saldare: {s.Descrizione}, scadenza del {s.Data.ToString("dd/MM/yyyy", it)}.",
            $"Importo residuo: {residuo.ToString("N2", it)} €.",
        };
        if (!string.IsNullOrWhiteSpace(a.Iban)) righe.Add($"IBAN per il bonifico: {a.Iban}, intestato a {a.RagioneSociale}.");
        righe.AddRange(["", "Se il pagamento è già partito, non tenete conto di questo messaggio.", "", "Cordiali saluti", a.RagioneSociale]);

        s.SollecitataIl = oggi;
        s.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        return Results.Ok(new SollecitoDto(cliente?.Email ?? cliente?.Pec, $"Sollecito di pagamento: {s.Descrizione}",
            string.Join("\n", righe), oggi));
    }

    // --- Previsione ---

    private const string SettimaneNonValide = "Da 1 a 52 settimane";

    /// <summary>/aziende/{aziendaId}/admin/scadenze/previsione: quella della gestione, più il totale degli stipendi.</summary>
    public static void MapPrevisioneConStipendi(this RouteGroupBuilder g)
        => g.MapGet("/scadenze/previsione", async ([FromQuery] int? settimane, [FromQuery] decimal? saldo,
            AllestimentiDbContext db, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct) =>
        {
            if ((settimane ?? 12) is < 1 or > 52) return Esiti.Campo("settimane", SettimaneNonValide);
            var p = await CalcolaPrevisioneAsync(settimane ?? 12, saldo, db, azienda, clock, ct);
            var stipendi = await db.CompensiMensili.Where(c => c.PagatoIl == null).SumAsync(c => c.Netto, ct);
            return Results.Ok(new PrevisioneConStipendiDto(p.SaldoIniziale, p.Scadute, p.Settimane, stipendi));
        });

    private static async Task<IResult> PrevisioneAsync([FromQuery] int? settimane, [FromQuery] decimal? saldo,
        AllestimentiDbContext db, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
        => (settimane ?? 12) is < 1 or > 52
            ? Esiti.Campo("settimane", SettimaneNonValide)
            : Results.Ok(await CalcolaPrevisioneAsync(settimane ?? 12, saldo, db, azienda, clock, ct));

    private static async Task<PrevisioneDto> CalcolaPrevisioneAsync(int quante, decimal? saldo, AllestimentiDbContext db,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var lunedi = oggi.AddDays(-(((int)oggi.DayOfWeek + 6) % 7));
        var fine = lunedi.AddDays(7 * quante);
        var aperte = await Viste(db, db.Scadenze.AsNoTracking().Where(s => s.Data < fine))
            .Where(x => x.S.Importo != x.Pagato)
            .Select(x => new { x.S.Verso, x.S.Data, Residuo = x.S.Importo - x.Pagato }).ToListAsync(ct);

        decimal Somma(VersoScadenza verso, DateOnly dal, DateOnly al)
            => aperte.Where(x => x.Verso == verso && x.Data >= dal && x.Data <= al).Sum(x => x.Residuo);

        var scadute = new ImportiPrevisti(Somma(VersoScadenza.Incasso, DateOnly.MinValue, oggi.AddDays(-1)),
            Somma(VersoScadenza.Pagamento, DateOnly.MinValue, oggi.AddDays(-1)));
        var progressivo = saldo ?? 0;
        var elenco = new List<SettimanaPrevisioneDto>(quante);
        for (var i = 0; i < quante; i++)
        {
            var dal = lunedi.AddDays(7 * i);
            var al = dal.AddDays(6);
            // Nella settimana in corso contano solo i giorni da oggi: il resto è già tra le scadute.
            var da = dal < oggi ? oggi : dal;
            var incassi = Somma(VersoScadenza.Incasso, da, al);
            var pagamenti = Somma(VersoScadenza.Pagamento, da, al);
            progressivo += incassi - pagamenti;
            elenco.Add(new SettimanaPrevisioneDto(dal, al, incassi, pagamenti, progressivo));
        }
        return new PrevisioneDto(saldo ?? 0, scadute, elenco);
    }

    // --- Registro Excel ---

    private static async Task<IResult> RegistroAsync([FromQuery] DateOnly? dal, [FromQuery] DateOnly? al,
        AllestimentiDbContext db, CancellationToken ct)
    {
        if (dal is null) return Esiti.Campo("dal", "Indica la data iniziale");
        if (al is null || al < dal) return Esiti.Campo("al", "Indica una data finale non precedente a quella iniziale");
        var righe = await (from p in db.Pagamenti.AsNoTracking()
                           join s in db.Scadenze on p.ScadenzaId equals s.Id
                           where p.Data >= dal && p.Data <= al
                           orderby p.Data, p.Id
                           select new
                           {
                               p.Data, s.Verso, p.Importo, p.Metodo, p.Note, s.Descrizione,
                               Soggetto = db.Soggetti.Where(x => x.Id == s.SoggettoId).Select(x => x.NomeCompleto).FirstOrDefault(),
                           }).ToListAsync(ct);

        using var libro = new XLWorkbook();
        var foglio = libro.AddWorksheet("Incassi e pagamenti");
        string[] titoli = ["Data", "Tipo", "Soggetto", "Descrizione", "Incasso", "Pagamento", "Metodo", "Note"];
        for (var c = 0; c < titoli.Length; c++) foglio.Cell(1, c + 1).Value = titoli[c];
        foglio.Row(1).Style.Font.Bold = true;
        var riga = 2;
        foreach (var r in righe)
        {
            foglio.Cell(riga, 1).Value = r.Data.ToDateTime(TimeOnly.MinValue);
            foglio.Cell(riga, 2).Value = r.Verso.ToString();
            foglio.Cell(riga, 3).Value = r.Soggetto;
            foglio.Cell(riga, 4).Value = r.Descrizione;
            foglio.Cell(riga, r.Verso == VersoScadenza.Incasso ? 5 : 6).Value = r.Importo;
            foglio.Cell(riga, 7).Value = r.Metodo.ToString();
            foglio.Cell(riga, 8).Value = r.Note;
            riga++;
        }
        foglio.Cell(riga, 4).Value = "Totale";
        foglio.Cell(riga, 5).Value = righe.Where(r => r.Verso == VersoScadenza.Incasso).Sum(r => r.Importo);
        foglio.Cell(riga, 6).Value = righe.Where(r => r.Verso == VersoScadenza.Pagamento).Sum(r => r.Importo);
        foglio.Row(riga).Style.Font.Bold = true;
        foglio.Column(1).Style.DateFormat.Format = "dd/MM/yyyy";
        foglio.Columns(5, 6).Style.NumberFormat.Format = "#,##0.00";
        foglio.Columns().AdjustToContents();
        using var memoria = new MemoryStream();
        libro.SaveAs(memoria);
        return Results.File(memoria.ToArray(), Importazioni.ModelloExcel.ContentType,
            $"incassi-pagamenti-{dal:yyyy-MM-dd}-{al:yyyy-MM-dd}.xlsx");
    }
}
