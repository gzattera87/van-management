using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

// --- Contratti ---

public record ChiudiRequest(bool ConfermaAnomalie);
public record RiapriRequest(string? Motivo);

public record MeseAnnoDto(int Mese, StatoPeriodo Stato, int Registrazioni, int Minuti);
public record RegistroPeriodoDto(StatoPeriodo DaStato, StatoPeriodo AStato, string? Motivo, string Dipendente, DateTimeOffset Il);
public record KpiMeseDto(int Registrazioni, int Minuti, int MinutiAttivitaInterne, int Dipendenti);
public record PeriodoDto(int Anno, int Mese, StatoPeriodo Stato, DateTimeOffset? ChiusoIl, List<RegistroPeriodoDto> Registro,
    KpiMeseDto Kpi, List<AnomaliaDto> Anomalie, int AnomalieIgnorate);
public record StatoMeseDto(int Anno, int Mese, StatoPeriodo Stato, bool Modificabile);

public sealed class RiapriValidator : AbstractValidator<RiapriRequest>
{
    public RiapriValidator()
    {
        RuleFor(x => x.Motivo).Must(m => !string.IsNullOrWhiteSpace(m)).WithMessage("Indica il motivo della riapertura")
            .MaximumLength(500);
    }
}

// --- Endpoint ---

public static class PeriodiEndpoints
{
    public const string AvviaPrimaLaVerifica = "Avvia prima la verifica";
    public const string AnomalieDaConfermare = "Ci sono anomalie da confermare";

    /// <summary>/aziende/{aziendaId}/admin/periodi: stati, verifica, chiusura con costo congelato e riapertura.</summary>
    public static void MapPeriodi(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (int? anno, AllestimentiDbContext db, ContestoRichiesta ctx, TimeProvider clock, CancellationToken ct) =>
        {
            var a = anno ?? (await db.OggiAsync(ctx.AziendaId, clock, ct)).Year;
            if (a is < 2000 or > 2100) return Esiti.Campo("anno", "Anno non valido");
            var dal = new DateOnly(a, 1, 1);
            var al = new DateOnly(a, 12, 31);
            var stati = await db.PeriodiMensili.AsNoTracking().Where(p => p.Anno == a).ToDictionaryAsync(p => (int)p.Mese, p => p.Stato, ct);
            var ore = await db.RegistrazioniOre.AsNoTracking().Where(r => r.Data >= dal && r.Data <= al)
                .GroupBy(r => r.Data.Month).Select(x => new { Mese = x.Key, N = x.Count(), Minuti = x.Sum(r => r.Minuti) })
                .ToDictionaryAsync(x => x.Mese, ct);
            return Results.Ok(Enumerable.Range(1, 12).Select(m => new MeseAnnoDto(m, stati.GetValueOrDefault(m, StatoPeriodo.Aperto),
                ore.GetValueOrDefault(m)?.N ?? 0, ore.GetValueOrDefault(m)?.Minuti ?? 0)).ToList());
        });

        g.MapGet("/{anno:int}/{mese:int}", async (int anno, int mese, AllestimentiDbContext db, VerificaMeseService verifica,
            CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            var p = await db.PeriodiMensili.AsNoTracking().Include(x => x.Registro)
                .FirstOrDefaultAsync(x => x.Anno == anno && x.Mese == mese, ct);
            var stato = p?.Stato ?? StatoPeriodo.Aperto;
            var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
            var ore = await db.RegistrazioniOre.AsNoTracking().Where(r => r.Data >= dal && r.Data <= al)
                .Select(r => new { r.DipendenteId, r.Minuti, Interna = r.CommessaId == null }).ToListAsync(ct);
            var kpi = new KpiMeseDto(ore.Count, ore.Sum(r => r.Minuti), ore.Where(r => r.Interna).Sum(r => r.Minuti),
                ore.Select(r => r.DipendenteId).Distinct().Count());
            // In un mese chiuso non c'è più nulla da correggere: le anomalie non si calcolano.
            var anomalie = stato == StatoPeriodo.Chiuso ? [] : await verifica.AnomalieAsync(anno, mese, p?.AnomalieIgnorate ?? [], ct);
            var autori = await CommesseEndpoints.NomiDipendentiAsync(db, (p?.Registro ?? []).Select(r => (int?)r.DipendenteId), ct);
            return Results.Ok(new PeriodoDto(anno, mese, stato, p?.ChiusoIl,
                [.. (p?.Registro ?? []).OrderBy(r => r.CreatoIl).ThenBy(r => r.Id).Select(r => new RegistroPeriodoDto(r.DaStato,
                    r.AStato, r.Motivo, autori.GetValueOrDefault(r.DipendenteId, ""), r.CreatoIl))],
                kpi, anomalie, p?.AnomalieIgnorate.Count ?? 0));
        });

        g.MapPost("/{anno:int}/{mese:int}/avvia-verifica", (int anno, int mese, [AsParameters] Servizi s, CancellationToken ct) =>
            TransizioneAsync(anno, mese, StatoPeriodo.Aperto, StatoPeriodo.InVerifica, null, s, ct));

        g.MapPost("/{anno:int}/{mese:int}/riapri-modifiche", (int anno, int mese, [AsParameters] Servizi s, CancellationToken ct) =>
            TransizioneAsync(anno, mese, StatoPeriodo.InVerifica, StatoPeriodo.Aperto, null, s, ct));

        // Il costo congelato si svuota: la richiusura lo rilegge dalle decorrenze, comprese quelle inserite in ritardo.
        g.MapPost("/{anno:int}/{mese:int}/riapri", (int anno, int mese, RiapriRequest req, [AsParameters] Servizi s,
            CancellationToken ct) => TransizioneAsync(anno, mese, StatoPeriodo.Chiuso, StatoPeriodo.InVerifica,
                req.Motivo!.Trim(), s, ct)).Valida<RiapriRequest>();

        g.MapPost("/{anno:int}/{mese:int}/chiudi", async (int anno, int mese, ChiudiRequest? req, [AsParameters] Servizi s,
            VerificaMeseService verifica, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            var p = await BloccaAsync(s, anno, mese, ct);
            if (p.Stato != StatoPeriodo.InVerifica) return Esiti.Conflitto(MotivoTransizioneNonAmmessa(p.Stato, StatoPeriodo.Chiuso));

            var anomalie = await verifica.AnomalieAsync(anno, mese, p.AnomalieIgnorate, ct);
            var bloccanti = anomalie.Where(a => a.Bloccante).ToList();
            if (bloccanti.Count > 0)
                return ConflittoAnomalie(string.Join(" · ", bloccanti.Select(a => a.Descrizione)), bloccanti);
            if (anomalie.Count > 0 && req?.ConfermaAnomalie != true) return ConflittoAnomalie(AnomalieDaConfermare, anomalie);

            await verifica.CongelaCostiAsync(anno, mese, ct);
            p.Stato = StatoPeriodo.Chiuso;
            p.ChiusoIl = s.Clock.GetUtcNow();
            p.ChiusoDaId = s.Ctx.DipendenteId;
            Registra(p, StatoPeriodo.InVerifica, StatoPeriodo.Chiuso, null, s);
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            s.Periodi.Invalida();
            return Results.Ok(new StatoMeseDto(anno, mese, p.Stato, false));
        });

        g.MapPost("/{anno:int}/{mese:int}/anomalie/{chiave}/ignora", async (int anno, int mese, string chiave,
            [AsParameters] Servizi s, VerificaMeseService verifica, CancellationToken ct) =>
        {
            if (MeseNonValido(anno, mese) is { } errore) return errore;
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            var p = await BloccaAsync(s, anno, mese, ct);
            if (p.Stato == StatoPeriodo.Chiuso) return Esiti.Conflitto(RegolePeriodo.Chiuso);
            var anomalia = (await verifica.AnomalieAsync(anno, mese, p.AnomalieIgnorate, ct)).FirstOrDefault(a => a.Chiave == chiave);
            if (anomalia is null) return Results.NotFound();
            if (anomalia.Bloccante) return Esiti.Conflitto("Questa anomalia non si può ignorare: va risolta");
            p.AnomalieIgnorate = [.. p.AnomalieIgnorate, chiave];
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.NoContent();
        });
    }

    /// <summary>Dipendenze comuni delle operazioni che cambiano il periodo.</summary>
    public sealed record Servizi(AllestimentiDbContext Db, ContestoRichiesta Ctx, IStatoPeriodo Periodi, TimeProvider Clock);

    internal static IResult? MeseNonValido(int anno, int mese)
        => mese is < 1 or > 12 || anno is < 2000 or > 2100 ? Esiti.Campo("mese", "Mese non valido") : null;

    private static IResult ConflittoAnomalie(string titolo, List<AnomaliaDto> anomalie) => Results.Problem(statusCode: 409,
        title: titolo, type: "conflitto", extensions: new Dictionary<string, object?> { ["anomalie"] = anomalie });

    private static string MotivoTransizioneNonAmmessa(StatoPeriodo da, StatoPeriodo a) => (da, a) switch
    {
        (StatoPeriodo.Aperto, StatoPeriodo.Chiuso) => AvviaPrimaLaVerifica,
        (StatoPeriodo.Chiuso, _) => "Il mese è chiuso",
        (StatoPeriodo.InVerifica, StatoPeriodo.InVerifica) => "Il mese è già in verifica",
        (StatoPeriodo.Aperto, _) => "Il mese è già aperto",
        _ => "Il mese è in verifica",
    };

    private static async Task<IResult> TransizioneAsync(int anno, int mese, StatoPeriodo da, StatoPeriodo a, string? motivo,
        Servizi s, CancellationToken ct)
    {
        if (MeseNonValido(anno, mese) is { } errore) return errore;
        await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
        var p = await BloccaAsync(s, anno, mese, ct);
        if (p.Stato != da) return Esiti.Conflitto(MotivoTransizioneNonAmmessa(p.Stato, a));
        p.Stato = a;
        if (a != StatoPeriodo.Chiuso) { p.ChiusoIl = null; p.ChiusoDaId = null; }
        if (da == StatoPeriodo.Chiuso)
            await new VerificaMeseService(s.Db, s.Clock).SvuotaCostiAsync(anno, mese, ct);
        Registra(p, da, a, motivo, s);
        await s.Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        s.Periodi.Invalida();
        return Results.Ok(new StatoMeseDto(anno, mese, a, true));
    }

    private static void Registra(PeriodoMensile p, StatoPeriodo da, StatoPeriodo a, string? motivo, Servizi s)
        => p.Registro.Add(new RegistroPeriodo
        {
            DaStato = da, AStato = a, Motivo = motivo, DipendenteId = s.Ctx.DipendenteId, CreatoIl = s.Clock.GetUtcNow(),
        });

    /// <summary>
    /// Crea il periodo se manca (Aperto) e lo blocca con SELECT … FOR UPDATE fino alla fine della transazione: transizioni
    /// e chiusura dello stesso mese non si sovrappongono.
    /// </summary>
    private static async Task<PeriodoMensile> BloccaAsync(Servizi s, int anno, int mese, CancellationToken ct)
    {
        var azienda = s.Ctx.AziendaId;
        var ora = s.Clock.GetUtcNow();
        await s.Db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PeriodiMensili" ("AziendaId", "Anno", "Mese", "Stato", "AnomalieIgnorate", "CreatoIl", "ModificatoIl")
            VALUES ({azienda}, {(short)anno}, {(short)mese}, {(short)StatoPeriodo.Aperto}, ARRAY[]::text[], {ora}, {ora})
            ON CONFLICT ("AziendaId", "Anno", "Mese") DO NOTHING
            """, ct);
        var righe = await s.Db.PeriodiMensili.FromSqlInterpolated($"""
            SELECT * FROM "PeriodiMensili" WHERE "AziendaId" = {azienda} AND "Anno" = {(short)anno} AND "Mese" = {(short)mese} FOR UPDATE
            """).IgnoreQueryFilters().AsTracking().ToListAsync(ct);
        return righe.Single();
    }
}
