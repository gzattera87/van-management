using System.Globalization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Calendario;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

// --- Contratti ---

/// <summary>
/// Assenza da registrare. In creazione <see cref="Al"/> (facoltativo) apre un intervallo: un'assenza per ogni giorno da
/// lunedì a venerdì non festivo; in modifica vale un giorno solo. <see cref="DipendenteId"/> conta solo nell'area
/// amministrativa: per gli altri ruoli l'assenza è sempre di chi la registra.
/// </summary>
public record AssenzaRequest(int? DipendenteId, DateOnly Dal, DateOnly? Al, TipoAssenza Tipo, bool GiornataIntera,
    int? Minuti, string? Note);

/// <summary>Con tipo e note: lo vedono solo l'interessato e l'Amministratore.</summary>
public record AssenzaDto(int Id, int DipendenteId, string DipendenteNome, DateOnly Data, TipoAssenza Tipo, bool GiornataIntera,
    int? Minuti, string? Note);

/// <summary>Quanto vede l'Ufficio: che la persona è assente e per quante ore, mai il tipo.</summary>
public record AssenzaPubblicaDto(int Id, int DipendenteId, string DipendenteNome, DateOnly Data, bool GiornataIntera,
    int? Minuti, string Stato);

public sealed class AssenzaValidator : AbstractValidator<AssenzaRequest>
{
    public AssenzaValidator()
    {
        RuleFor(x => x.Dal).NotEqual(default(DateOnly)).WithMessage("Indica la data");
        RuleFor(x => x.Al).Must((x, al) => al is null || al >= x.Dal).WithMessage("La data finale precede quella iniziale")
            .Must((x, al) => al is null || al.Value.DayNumber - x.Dal.DayNumber < AssenzeEndpoints.GiorniMassimi)
            .WithMessage($"Al massimo {AssenzeEndpoints.GiorniMassimi} giorni alla volta");
        RuleFor(x => x.Tipo).IsInEnum().WithMessage("Tipo di assenza non valido");
        RuleFor(x => x.Minuti).NotNull().WithMessage("Indica le ore di assenza")
            .GreaterThan(0).WithMessage("La durata deve essere maggiore di zero")
            .LessThanOrEqualTo(OreEndpoints.MinutiMassimiGiorno).WithMessage("Al massimo 16 ore")
            .When(x => !x.GiornataIntera);
        RuleFor(x => x.Note).MaximumLength(300);
    }
}

// --- Endpoint ---

public static class AssenzeEndpoints
{
    public const int GiorniMassimi = 62;
    public const string NessunGiornoLavorativo = "Nessun giorno lavorativo nell'intervallo";
    public const string UnGiornoAllaVolta = "Si modifica un giorno alla volta";

    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");

    public sealed record Servizi(AllestimentiDbContext Db, ContestoRichiesta Ctx, IStatoPeriodo Periodo, TimeProvider Clock);

    /// <summary>/aziende/{aziendaId}/assenze: le proprie assenze.</summary>
    public static void MapAssenze(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (DateOnly? dal, DateOnly? al, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            var da = dal ?? al ?? await s.Db.OggiAsync(s.Ctx.AziendaId, s.Clock, ct);
            var a = al ?? da;
            if (Intervallo(da, a) is { } errore) return errore;
            return Results.Ok(await Elenco(s.Db).Where(x => x.DipendenteId == s.Ctx.DipendenteId && x.Data >= da && x.Data <= a)
                .Select(Proiezione(s.Db)).ToListAsync(ct));
        });

        g.MapGet("/{id:int}", async (int id, [AsParameters] Servizi s, CancellationToken ct) =>
            await Elenco(s.Db).Where(x => x.Id == id && x.DipendenteId == s.Ctx.DipendenteId).Select(Proiezione(s.Db))
                .FirstOrDefaultAsync(ct) is { } dto ? Results.Ok(dto) : Results.NotFound());

        // Il dipendente è sempre quello di chi registra, qualunque valore invii il client.
        g.MapPost("/", (AssenzaRequest req, [AsParameters] Servizi s, CancellationToken ct)
            => s.Ctx.RegistraOre
                ? CreaAsync(req, s.Ctx.DipendenteId, s, ct)
                : Task.FromResult<IResult>(Results.Problem(statusCode: 403, title: "Non registri le ore")))
            .Valida<AssenzaRequest>();

        g.MapPut("/{id:int}", (int id, AssenzaRequest req, [AsParameters] Servizi s, CancellationToken ct)
            => AggiornaAsync(id, req with { DipendenteId = null }, s.Ctx.DipendenteId, s, ct)).Valida<AssenzaRequest>();

        g.MapDelete("/{id:int}", (int id, [AsParameters] Servizi s, CancellationToken ct)
            => EliminaAsync(id, s.Ctx.DipendenteId, s, ct));
    }

    /// <summary>/aziende/{aziendaId}/admin/assenze: le assenze di tutti, con il tipo.</summary>
    public static void MapAssenzeAdmin(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (DateOnly dal, DateOnly al, int? dipendenteId, AllestimentiDbContext db, CancellationToken ct) =>
        {
            if (Intervallo(dal, al) is { } errore) return errore;
            var q = Elenco(db).Where(x => x.Data >= dal && x.Data <= al);
            if (dipendenteId is { } dip) q = q.Where(x => x.DipendenteId == dip);
            return Results.Ok(await q.Select(Proiezione(db)).ToListAsync(ct));
        });

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await Elenco(db).Where(x => x.Id == id).Select(Proiezione(db)).FirstOrDefaultAsync(ct) is { } dto
                ? Results.Ok(dto) : Results.NotFound());

        g.MapPost("/", (AssenzaRequest req, [AsParameters] Servizi s, CancellationToken ct)
            => req.DipendenteId is { } dipendenteId
                ? CreaAsync(req, dipendenteId, s, ct)
                : Task.FromResult(Esiti.Campo("dipendenteId", "Indica il dipendente"))).Valida<AssenzaRequest>();

        g.MapPut("/{id:int}", (int id, AssenzaRequest req, [AsParameters] Servizi s, CancellationToken ct)
            => AggiornaAsync(id, req, null, s, ct)).Valida<AssenzaRequest>();

        g.MapDelete("/{id:int}", (int id, [AsParameters] Servizi s, CancellationToken ct) => EliminaAsync(id, null, s, ct));
    }

    /// <summary>
    /// /aziende/{aziendaId}/gestione/assenze: la disponibilità delle persone per l'Ufficio. Solo "Assente" e le ore:
    /// malattia e infortunio sono dati sulla salute e il tipo non esce dal perimetro dell'interessato e dell'Amministratore.
    /// </summary>
    public static void MapAssenzeGestione(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (DateOnly dal, DateOnly al, int? dipendenteId, AllestimentiDbContext db, CancellationToken ct) =>
        {
            if (Intervallo(dal, al) is { } errore) return errore;
            var q = Elenco(db).Where(x => x.Data >= dal && x.Data <= al);
            if (dipendenteId is { } dip) q = q.Where(x => x.DipendenteId == dip);
            var righe = await q.ToListAsync(ct);
            var nomi = await CommesseEndpoints.NomiDipendentiAsync(db, righe.Select(r => (int?)r.DipendenteId), ct);
            return Results.Ok(righe.Select(r => new AssenzaPubblicaDto(r.Id, r.DipendenteId,
                nomi.GetValueOrDefault(r.DipendenteId, ""), r.Data, r.GiornataIntera, r.Minuti, "Assente")).ToList());
        });
    }

    /// <summary>Giorni coperti da una richiesta di creazione: il giorno indicato o i lavorativi dell'intervallo.</summary>
    public static List<DateOnly> Giorni(DateOnly dal, DateOnly? al)
    {
        if (al is null || al == dal) return [dal];
        var giorni = new List<DateOnly>();
        for (var d = dal; d <= al; d = d.AddDays(1))
            if (FestivitaItaliane.ELavorativo(d)) giorni.Add(d);
        return giorni;
    }

    // --- Salvataggio ---

    private static async Task<IResult> CreaAsync(AssenzaRequest req, int dipendenteId, Servizi s, CancellationToken ct)
    {
        var giorni = Giorni(req.Dal, req.Al);
        if (giorni.Count == 0) return Esiti.Campo("al", NessunGiornoLavorativo);
        if (await VerificaAsync(req, dipendenteId, giorni, null, s, ct) is { } errore) return errore;

        var nuove = giorni.Select(d => Applica(new Assenza { CreatoDaId = s.Ctx.DipendenteId }, req, dipendenteId, d, s)).ToList();
        s.Db.Assenze.AddRange(nuove);
        await s.Db.SaveChangesAsync(ct);
        var ids = nuove.Select(x => x.Id).ToList();
        return Results.Created((string?)null,
            await Elenco(s.Db).Where(x => ids.Contains(x.Id)).Select(Proiezione(s.Db)).ToListAsync(ct));
    }

    private static async Task<IResult> AggiornaAsync(int id, AssenzaRequest req, int? soloDipendenteId, Servizi s, CancellationToken ct)
    {
        var x = await s.Db.Assenze.FirstOrDefaultAsync(a => a.Id == id && (soloDipendenteId == null || a.DipendenteId == soloDipendenteId), ct);
        if (x is null) return Results.NotFound();
        // Vale lo stato del mese d'origine e, se la data cambia, anche quello del mese di destinazione.
        if (await s.Periodo.MotivoBloccoAsync(x.Data, s.Ctx.Ruolo, ct) is { } blocco) return Esiti.Conflitto(blocco);
        if (req.Al is { } al && al != req.Dal) return Esiti.Campo("al", UnGiornoAllaVolta);

        var dipendenteId = req.DipendenteId ?? x.DipendenteId;
        if (await VerificaAsync(req, dipendenteId, [req.Dal], x, s, ct) is { } errore) return errore;
        Applica(x, req, dipendenteId, req.Dal, s);
        await s.Db.SaveChangesAsync(ct);
        return Results.Ok(await Elenco(s.Db).Where(a => a.Id == x.Id).Select(Proiezione(s.Db)).FirstAsync(ct));
    }

    private static async Task<IResult> EliminaAsync(int id, int? soloDipendenteId, Servizi s, CancellationToken ct)
    {
        var x = await s.Db.Assenze.FirstOrDefaultAsync(a => a.Id == id && (soloDipendenteId == null || a.DipendenteId == soloDipendenteId), ct);
        if (x is null) return Results.NotFound();
        if (await s.Periodo.MotivoBloccoAsync(x.Data, s.Ctx.Ruolo, ct) is { } blocco) return Esiti.Conflitto(blocco);
        s.Db.Assenze.Remove(x);
        await s.Db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>
    /// Dipendente dell'azienda corrente (query filtrate: uno di un'altra azienda risulta "non trovato") attivo e che
    /// registra le ore, passo delle durate, stato del mese di ogni giorno e sovrapposizioni con le assenze già registrate:
    /// una giornata intera esclude qualunque altra assenza nello stesso giorno.
    /// </summary>
    private static async Task<IResult?> VerificaAsync(AssenzaRequest req, int dipendenteId, List<DateOnly> giorni, Assenza? esistente,
        Servizi s, CancellationToken ct)
    {
        var d = await s.Db.Dipendenti.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dipendenteId, ct);
        if (d is null) return Esiti.Campo("dipendenteId", "Dipendente non trovato");
        if (esistente?.DipendenteId != d.Id)
        {
            if (!d.Attivo) return Esiti.Campo("dipendenteId", "Dipendente disattivato");
            if (!d.RegistraOre) return Esiti.Campo("dipendenteId", "Il dipendente non registra ore");
        }
        // Ferie, permessi e malattia sono istituti del lavoro dipendente: per un collaboratore non si raccolgono.
        if (d.Rapporto == RapportoPersona.Collaboratore && req.Tipo != TipoAssenza.Altro)
            return Esiti.Campo("tipo", "Per un collaboratore si registra solo l'indisponibilità");

        if (!req.GiornataIntera)
        {
            var passo = await s.Db.Aziende.Where(a => a.Id == s.Ctx.AziendaId).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct);
            if (req.Minuti % passo != 0) return Esiti.Campo("minuti", $"La durata deve essere un multiplo di {passo} minuti");
        }

        foreach (var mese in giorni.Select(g => new DateOnly(g.Year, g.Month, 1)).Distinct())
            if (await s.Periodo.MotivoBloccoAsync(mese, s.Ctx.Ruolo, ct) is { } blocco) return Esiti.Conflitto(blocco);

        var esistenteId = esistente?.Id ?? 0;
        var occupati = await s.Db.Assenze.AsNoTracking()
            .Where(a => a.DipendenteId == dipendenteId && giorni.Contains(a.Data) && a.Id != esistenteId
                        && (req.GiornataIntera || a.GiornataIntera))
            .Select(a => a.Data).Distinct().OrderBy(x => x).ToListAsync(ct);
        if (occupati.Count > 0)
            return Esiti.Campo("dal", $"Assenza già registrata: {string.Join(", ", occupati.Select(x => x.ToString("dd/MM", It)))}");
        return null;
    }

    private static Assenza Applica(Assenza x, AssenzaRequest req, int dipendenteId, DateOnly data, Servizi s)
    {
        x.DipendenteId = dipendenteId;
        x.Data = data;
        x.Tipo = req.Tipo;
        x.GiornataIntera = req.GiornataIntera;
        x.Minuti = req.GiornataIntera ? null : req.Minuti;
        x.Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        x.ModificatoDaId = s.Ctx.DipendenteId;
        return x;
    }

    // --- Lettura ---

    private static IResult? Intervallo(DateOnly da, DateOnly a)
    {
        if (a < da) return Esiti.Campo("al", "La data finale precede quella iniziale");
        if (a.DayNumber - da.DayNumber >= GiorniMassimi) return Esiti.Campo("al", $"Al massimo {GiorniMassimi} giorni alla volta");
        return null;
    }

    private static IQueryable<Assenza> Elenco(AllestimentiDbContext db)
        => db.Assenze.AsNoTracking().OrderBy(x => x.Data).ThenBy(x => x.DipendenteId).ThenBy(x => x.Id);

    private static System.Linq.Expressions.Expression<Func<Assenza, AssenzaDto>> Proiezione(AllestimentiDbContext db) => x => new AssenzaDto(
        x.Id, x.DipendenteId, db.Dipendenti.Where(d => d.Id == x.DipendenteId).Select(d => d.Nome + " " + d.Cognome).FirstOrDefault() ?? "",
        x.Data, x.Tipo, x.GiornataIntera, x.Minuti, x.Note);
}
