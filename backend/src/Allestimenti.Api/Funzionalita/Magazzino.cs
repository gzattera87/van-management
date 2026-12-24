using System.Globalization;
using ClosedXML.Excel;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record GiacenzaDto(int ArticoloId, string Codice, string Descrizione, string Unita, decimal Giacenza,
    decimal Impegnato, decimal Disponibile, decimal? ScortaMinima, bool SottoScorta, decimal? CostoMedio, decimal? Valore, decimal InArrivo = 0, DateOnly? ConsegnaPrevista = null);

public record ImpegnoDto(int CommessaId, short Anno, int Numero, string Titolo, decimal Previsto, decimal Prelevato,
    decimal Impegnato);

public record SchedaMagazzinoDto(GiacenzaDto Articolo, List<ImpegnoDto> Impegni);

public record MovimentoDto(int Id, int ArticoloId, string Codice, string Descrizione, string Unita, TipoMovimento Tipo,
    DateOnly Data, decimal Quantita, decimal? CostoUnitario, decimal? Valore, int? CommessaId, short? CommessaAnno,
    int? CommessaNumero, string? Causale, string? Autore, DateTimeOffset CreatoIl, int? StornoDiId, bool Stornato);

public record CaricoRequest(int ArticoloId, decimal Quantita, decimal? CostoUnitario, DateOnly? Data, string? Causale,
    Guid? ChiaveClient);

/// <param name="Quantita">Con segno: la differenza da aggiungere alla giacenza.</param>
public record RettificaRequest(int ArticoloId, decimal Quantita, string? Causale, DateOnly? Data, Guid? ChiaveClient);

public record ValoreRigaDto(int ArticoloId, string Codice, string Descrizione, string Unita, decimal Quantita,
    decimal? CostoUnitario, decimal? Valore);

/// <param name="SenzaCosto">Articoli esclusi dal totale perché il costo è sconosciuto.</param>
public record ValoreMagazzinoDto(DateOnly Data, List<ValoreRigaDto> Righe, decimal Totale, int SenzaCosto);

public sealed class CaricoValidator : AbstractValidator<CaricoRequest>
{
    public CaricoValidator()
    {
        RuleFor(x => x.Quantita).GreaterThan(0).WithMessage("La quantità deve essere maggiore di zero")
            .PrecisionScale(10, 3, true).WithMessage("Al massimo 3 decimali e 7 cifre intere");
        RuleFor(x => x.CostoUnitario).Importo(12, 4);
        RuleFor(x => x.Causale).MaximumLength(200);
    }
}

public sealed class RettificaValidator : AbstractValidator<RettificaRequest>
{
    public RettificaValidator()
    {
        RuleFor(x => x.Quantita).NotEqual(0).WithMessage("La quantità non può essere zero")
            .PrecisionScale(10, 3, true).WithMessage("Al massimo 3 decimali e 7 cifre intere");
        RuleFor(x => x.Causale).Must(c => !string.IsNullOrWhiteSpace(c)).WithMessage("Scrivi la causale")
            .MaximumLength(200);
    }
}

public static class MagazzinoEndpoints
{
    internal static readonly StatoCommessa[] CommesseAperte =
        [StatoCommessa.DaIniziare, StatoCommessa.InLavorazione, StatoCommessa.Sospesa];

    private static readonly Ordinamenti<Articolo> Ordinamenti = new Ordinamenti<Articolo>(x => x.Id)
        .Campo("codice", x => x.Codice)
        .Campo("descrizione", x => x.Descrizione, x => x.Codice);

    /// <summary>/aziende/{aziendaId}/gestione/magazzino.</summary>
    public static void MapMagazzino(this RouteGroupBuilder g)
    {
        g.MapGet("/", ElencoAsync);
        g.MapGet("/{articoloId:int}", SchedaAsync);
        g.MapGet("/movimenti", MovimentiAsync);
        g.MapPost("/carichi", CaricoAsync).Valida<CaricoRequest>();
        g.MapPost("/rettifiche", RettificaAsync).Valida<RettificaRequest>();
        g.MapPost("/movimenti/{id:int}/storna", StornaAsync);
        g.MapGet("/valore", async (DateOnly data, AllestimentiDbContext db, CancellationToken ct) =>
            await ValoreAsync(db, data, ct));
        g.MapGet("/valore/excel", async (DateOnly data, AllestimentiDbContext db, CancellationToken ct) =>
            Results.File(Excel(await ValoreAsync(db, data, ct)), Importazioni.ModelloExcel.ContentType,
                $"magazzino-{data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.xlsx"));
    }

    // --- Giacenze ---

    private static async Task<IResult> ElencoAsync([AsParameters] ParametriElenco p, [FromQuery] bool? sottoScorta,
        [FromQuery] bool? negativi, AllestimentiDbContext db, CancellationToken ct)
    {
        // Anche i disattivati, finché hanno materiale (o un buco) a scaffale.
        var q = db.Articoli.AsNoTracking().Where(a => a.GestitoAMagazzino
            && (!p.SoloAttivi || a.Attivo || db.SaldiMagazzino.Any(s => s.ArticoloId == a.Id && s.Giacenza != 0)));
        if (negativi == true) q = q.Where(a => db.SaldiMagazzino.Any(s => s.ArticoloId == a.Id && s.Giacenza < 0));
        if (sottoScorta == true)
            q = q.Where(a => a.ScortaMinima != null && (db.SaldiMagazzino.Where(s => s.ArticoloId == a.Id)
                .Select(s => (decimal?)s.Giacenza).FirstOrDefault() ?? 0) < a.ScortaMinima);
        q = ArticoliEndpoints.CercaArticolo(q, db, p.Q);

        if (Ordinamenti.Applica(q, p.Ordina) is not { } ordinata) return Esiti.Campo("ordina", "Ordinamento non ammesso");
        var dimensione = Math.Clamp(p.Dimensione ?? ParametriElenco.DimensionePredefinita, 1, ParametriElenco.DimensioneMassima);
        var salta = (long)(Math.Max(p.Pagina ?? 1, 1) - 1) * dimensione;
        var totale = await q.CountAsync(ct);
        var ids = salta >= totale ? [] : await ordinata.Skip((int)salta).Take(dimensione).Select(a => a.Id).ToListAsync(ct);
        return Results.Ok(new PaginaDto<GiacenzaDto>(await GiacenzeAsync(db, ids, ct), totale));
    }

    private sealed record Quantita(int CommessaId, int ArticoloId, decimal Valore);

    /// <summary>Previsto meno prelevato, per commessa aperta e articolo (design D4).</summary>
    internal static async Task<List<(int CommessaId, int ArticoloId, decimal Previsto, decimal Prelevato)>> ImpegniAsync(
        AllestimentiDbContext db, List<int> ids, CancellationToken ct)
    {
        // Le voci di budget non hanno l'azienda: il filtro arriva dalla commessa.
        var aperte = db.Commesse.Where(c => CommesseAperte.Contains(c.Stato));
        var previsto = await db.VociBudget
            .Where(v => v.Tipo == TipoVoceBudget.Materiale && v.ArticoloId != null && ids.Contains(v.ArticoloId.Value)
                && aperte.Any(c => c.Id == v.CommessaId))
            .GroupBy(v => new { v.CommessaId, ArticoloId = v.ArticoloId!.Value })
            .Select(x => new Quantita(x.Key.CommessaId, x.Key.ArticoloId, x.Sum(v => v.Quantita)))
            .ToListAsync(ct);
        var movimenti = await db.MovimentiMagazzino
            .Where(m => m.CommessaId != null && ids.Contains(m.ArticoloId) && aperte.Any(c => c.Id == m.CommessaId))
            .GroupBy(m => new { CommessaId = m.CommessaId!.Value, m.ArticoloId })
            .Select(x => new Quantita(x.Key.CommessaId, x.Key.ArticoloId, -x.Sum(m => m.Quantita)))
            .ToListAsync(ct);
        var prelevato = movimenti.ToDictionary(x => (x.CommessaId, x.ArticoloId), x => x.Valore);
        return [.. previsto.Select(x => (x.CommessaId, x.ArticoloId, x.Valore,
            prelevato.GetValueOrDefault((x.CommessaId, x.ArticoloId))))];
    }

    /// <summary>Le giacenze degli articoli richiesti, nello stesso ordine.</summary>
    private static async Task<List<GiacenzaDto>> GiacenzeAsync(AllestimentiDbContext db, List<int> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        var articoli = await db.Articoli.AsNoTracking().Where(a => ids.Contains(a.Id))
            .Select(a => new
            {
                a.Id, a.Codice, a.Descrizione, a.ScortaMinima, a.Costo,
                Unita = db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).First(),
            }).ToDictionaryAsync(a => a.Id, ct);
        var saldi = await db.SaldiMagazzino.AsNoTracking().Where(s => ids.Contains(s.ArticoloId))
            .ToDictionaryAsync(s => s.ArticoloId, ct);
        var impegnato = (await ImpegniAsync(db, ids, ct)).GroupBy(x => x.ArticoloId)
            .ToDictionary(x => x.Key, x => x.Sum(i => Math.Max(0, i.Previsto - i.Prelevato)));
        var inArrivo = await db.InArrivoAsync(ids, ct);

        return [.. ids.Select(id =>
        {
            var a = articoli[id];
            var s = saldi.GetValueOrDefault(id);
            var giacenza = s?.Giacenza ?? 0;
            var medio = s?.CostoMedio ?? a.Costo;
            var impegno = impegnato.GetValueOrDefault(id);
            var arrivo = inArrivo.GetValueOrDefault(id);
            return new GiacenzaDto(id, a.Codice, a.Descrizione, a.Unita, giacenza, impegno, giacenza - impegno,
                a.ScortaMinima, a.ScortaMinima is { } minima && giacenza < minima, medio, CostoMedio.Valore(giacenza, medio),
                arrivo.Quantita, arrivo.Consegna);
        })];
    }

    private static async Task<IResult> SchedaAsync(int articoloId, AllestimentiDbContext db, CancellationToken ct)
    {
        if (!await db.Articoli.AnyAsync(a => a.Id == articoloId && a.GestitoAMagazzino, ct)) return Results.NotFound();
        var impegni = (await ImpegniAsync(db, [articoloId], ct)).Where(x => x.Previsto > x.Prelevato).ToList();
        var ids = impegni.Select(x => x.CommessaId).ToList();
        var commesse = await db.Commesse.AsNoTracking().Where(c => ids.Contains(c.Id))
            .OrderBy(c => c.Anno).ThenBy(c => c.Numero)
            .Select(c => new { c.Id, c.Anno, c.Numero, c.Titolo }).ToListAsync(ct);
        return Results.Ok(new SchedaMagazzinoDto((await GiacenzeAsync(db, [articoloId], ct))[0],
        [
            .. commesse.Select(c =>
            {
                var i = impegni.First(x => x.CommessaId == c.Id);
                return new ImpegnoDto(c.Id, c.Anno, c.Numero, c.Titolo, i.Previsto, i.Prelevato, i.Previsto - i.Prelevato);
            }),
        ]));
    }

    // --- Movimenti ---

    private static IQueryable<MovimentoDto> Dto(AllestimentiDbContext db, IQueryable<MovimentoMagazzino> q)
        => from m in q
           join a in db.Articoli on m.ArticoloId equals a.Id
           select new MovimentoDto(m.Id, m.ArticoloId, a.Codice, a.Descrizione,
               db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).First(),
               m.Tipo, m.Data, m.Quantita, m.CostoUnitario, m.Valore, m.CommessaId,
               db.Commesse.Where(c => c.Id == m.CommessaId).Select(c => (short?)c.Anno).FirstOrDefault(),
               db.Commesse.Where(c => c.Id == m.CommessaId).Select(c => (int?)c.Numero).FirstOrDefault(),
               m.Causale,
               db.Dipendenti.Where(d => d.Id == m.CreatoDaId).Select(d => d.Nome + " " + d.Cognome).FirstOrDefault(),
               m.CreatoIl, m.StornoDiId, db.MovimentiMagazzino.Any(s => s.StornoDiId == m.Id));

    private static async Task<IResult> MovimentiAsync(int? articoloId, int? commessaId, DateOnly? dal, DateOnly? al,
        int? pagina, int? dimensione, AllestimentiDbContext db, CancellationToken ct)
    {
        var q = db.MovimentiMagazzino.AsNoTracking();
        if (articoloId is { } a) q = q.Where(m => m.ArticoloId == a);
        if (commessaId is { } c) q = q.Where(m => m.CommessaId == c);
        if (dal is { } da) q = q.Where(m => m.Data >= da);
        if (al is { } fino) q = q.Where(m => m.Data <= fino);

        var quante = Math.Clamp(dimensione ?? ParametriElenco.DimensionePredefinita, 1, ParametriElenco.DimensioneMassima);
        var salta = (long)(Math.Max(pagina ?? 1, 1) - 1) * quante;
        var totale = await q.CountAsync(ct);
        var elementi = salta >= totale
            ? []
            : await Dto(db, q.OrderByDescending(m => m.Data).ThenByDescending(m => m.Id).Skip((int)salta).Take(quante))
                .ToListAsync(ct);
        // Il join non garantisce di conservare l'ordine.
        return Results.Ok(new PaginaDto<MovimentoDto>([.. elementi.OrderByDescending(m => m.Data).ThenByDescending(m => m.Id)],
            totale));
    }

    private static async Task<IResult> CreatoAsync(AllestimentiDbContext db, int id, CancellationToken ct)
        => Results.Created((string?)null,
            await Dto(db, db.MovimentiMagazzino.AsNoTracking().Where(m => m.Id == id)).FirstAsync(ct));

    private static async Task<DateOnly> DataAsync(AllestimentiDbContext db, ContestoRichiesta ctx, DateOnly? data,
        TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(ctx.AziendaId, clock, ct);
        if (data > oggi) throw new MagazzinoException(Esiti.Campo("data", "La data non può essere futura"));
        return data ?? oggi;
    }

    private static Task<IResult> CaricoAsync(CaricoRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        TimeProvider clock, CancellationToken ct)
    {
        var registro = new RegistroMagazzino(db, ctx);
        return registro.EseguiAsync(async () =>
        {
            await registro.VerificaArticoloAsync(req.ArticoloId, "articoloId", ct);
            var data = await DataAsync(db, ctx, req.Data, clock, ct);
            var saldo = await registro.BloccaAsync(req.ArticoloId, ct);
            var costo = req.CostoUnitario ?? saldo.CostoMedio
                ?? await db.Articoli.Where(a => a.Id == req.ArticoloId).Select(a => a.Costo).FirstAsync(ct);
            var m = await registro.RegistraAsync(saldo, new MovimentoMagazzino
            {
                Tipo = TipoMovimento.Carico, Data = data, Quantita = req.Quantita, CostoUnitario = costo,
                Causale = string.IsNullOrWhiteSpace(req.Causale) ? null : req.Causale.Trim(), ChiaveClient = req.ChiaveClient,
            }, ct);
            return await CreatoAsync(db, m.Id, ct);
        }, ct);
    }

    private static Task<IResult> RettificaAsync(RettificaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        TimeProvider clock, CancellationToken ct)
    {
        var registro = new RegistroMagazzino(db, ctx);
        return registro.EseguiAsync(async () =>
        {
            await registro.VerificaArticoloAsync(req.ArticoloId, "articoloId", ct);
            var data = await DataAsync(db, ctx, req.Data, clock, ct);
            var saldo = await registro.BloccaAsync(req.ArticoloId, ct);
            var m = await registro.RegistraAsync(saldo, new MovimentoMagazzino
            {
                Tipo = TipoMovimento.Rettifica, Data = data, Quantita = req.Quantita, Causale = req.Causale!.Trim(),
                ChiaveClient = req.ChiaveClient,
            }, ct);
            return await CreatoAsync(db, m.Id, ct);
        }, ct);
    }

    private static Task<IResult> StornaAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx, TimeProvider clock,
        CancellationToken ct)
    {
        var registro = new RegistroMagazzino(db, ctx);
        return registro.EseguiAsync(async () =>
        {
            var origine = await db.MovimentiMagazzino.AsNoTracking().FirstOrDefaultAsync(m => m.Id == id, ct)
                ?? throw new MagazzinoException(Results.NotFound());
            if (origine.Tipo == TipoMovimento.Storno)
                throw new MagazzinoException(Esiti.Conflitto("Uno storno non si storna: registra un nuovo movimento"));
            await registro.VerificaArticoloAsync(origine.ArticoloId, "articoloId", ct);
            if (await db.ConsuntivoChiusoAsync(origine.CommessaId, ct))
                throw new MagazzinoException(Esiti.Conflitto(ConsuntivoEndpoints.Chiuso));
            var saldo = await registro.BloccaAsync(origine.ArticoloId, ct);
            // Dopo il blocco: un secondo storno contemporaneo vede il primo.
            if (await db.MovimentiMagazzino.AnyAsync(m => m.StornoDiId == id, ct))
                throw new MagazzinoException(Esiti.Conflitto("Il movimento è già stato stornato"));
            if (await db.ArriviMerce.AnyAsync(a => !a.Annullato && a.Righe.Any(r => r.MovimentoId == id), ct))
                throw new MagazzinoException(Esiti.Conflitto(AcquistiEndpoints.DaArrivo));
            if (origine.Tipo == TipoMovimento.Prelievo
                && await registro.PrelevatoAsync(origine.CommessaId!.Value, origine.ArticoloId, ct) + origine.Quantita < 0)
                throw new MagazzinoException(Esiti.Conflitto("Una parte è già stata restituita: storna prima i resi"));

            var m = await registro.RegistraAsync(saldo, new MovimentoMagazzino
            {
                Tipo = TipoMovimento.Storno, Data = await db.OggiAsync(ctx.AziendaId, clock, ct),
                Quantita = -origine.Quantita, CostoUnitario = origine.CostoUnitario, CommessaId = origine.CommessaId,
                StornoDiId = origine.Id,
            }, ct);
            return await CreatoAsync(db, m.Id, ct);
        }, ct);
    }

    // --- Valore a una data ---

    /// <summary>
    /// Quantità: somma dei movimenti fino alla data (anche quelli inseriti in ritardo). Costo: la fotografia dell'ultimo
    /// movimento con data non successiva.
    /// </summary>
    private static async Task<ValoreMagazzinoDto> ValoreAsync(AllestimentiDbContext db, DateOnly data, CancellationToken ct)
    {
        var movimenti = await db.MovimentiMagazzino.AsNoTracking().Where(m => m.Data <= data)
            .Select(m => new { m.ArticoloId, m.Id, m.Data, m.Quantita, m.CostoMedioDopo }).ToListAsync(ct);
        var perArticolo = movimenti.GroupBy(m => m.ArticoloId)
            .Select(g => new
            {
                Id = g.Key,
                Quantita = g.Sum(m => m.Quantita),
                Costo = g.OrderByDescending(m => m.Data).ThenByDescending(m => m.Id).First().CostoMedioDopo,
            })
            .Where(x => x.Quantita != 0).ToList();
        var ids = perArticolo.Select(x => x.Id).ToList();
        var articoli = await db.Articoli.AsNoTracking().Where(a => ids.Contains(a.Id))
            .Select(a => new
            {
                a.Id, a.Codice, a.Descrizione,
                Unita = db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).First(),
            }).ToDictionaryAsync(a => a.Id, ct);

        var righe = perArticolo.Select(x =>
        {
            var a = articoli[x.Id];
            return new ValoreRigaDto(x.Id, a.Codice, a.Descrizione, a.Unita, x.Quantita, x.Costo,
                CostoMedio.Valore(x.Quantita, x.Costo));
        }).OrderBy(r => r.Codice, StringComparer.OrdinalIgnoreCase).ToList();
        return new ValoreMagazzinoDto(data, righe, righe.Sum(r => r.Valore ?? 0), righe.Count(r => r.Valore is null));
    }

    private static byte[] Excel(ValoreMagazzinoDto v)
    {
        using var libro = new XLWorkbook();
        var ws = libro.AddWorksheet("Magazzino");
        string[] intestazioni = ["Codice", "Descrizione", "Unità", "Quantità", "Costo medio", "Valore"];
        for (var i = 0; i < intestazioni.Length; i++) ws.Cell(1, i + 1).Value = intestazioni[i];
        var n = 2;
        foreach (var r in v.Righe)
        {
            ws.Cell(n, 1).Value = r.Codice;
            ws.Cell(n, 2).Value = r.Descrizione;
            ws.Cell(n, 3).Value = r.Unita;
            ws.Cell(n, 4).Value = r.Quantita;
            if (r.CostoUnitario is { } c) ws.Cell(n, 5).Value = c;
            if (r.Valore is { } valore) ws.Cell(n, 6).Value = valore;
            n++;
        }
        ws.Cell(n, 5).Value = "Totale";
        ws.Cell(n, 6).Value = v.Totale;
        if (v.SenzaCosto > 0) ws.Cell(n + 2, 1).Value = $"Articoli senza costo, esclusi dal totale: {v.SenzaCosto}";
        ws.Column(4).Style.NumberFormat.Format = "#,##0.###";
        ws.Column(5).Style.NumberFormat.Format = "#,##0.00##";
        ws.Column(6).Style.NumberFormat.Format = "#,##0.00";
        ws.Row(1).Style.Font.Bold = true;
        ws.Row(n).Style.Font.Bold = true;
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        libro.SaveAs(ms);
        return ms.ToArray();
    }
}
