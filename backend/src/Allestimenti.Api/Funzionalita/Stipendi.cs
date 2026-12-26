using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

// --- Contratti ---

public record CompensoDto(int Id, TipoCompenso Tipo, decimal Netto, decimal? Lordo, decimal? CostoAzienda,
    DateOnly? PagatoIl, string? Note, bool Incompleto);
public record RigaStipendiDto(int DipendenteId, string Nome, string Cognome, bool Attivo, List<CompensoDto> Compensi);
public record StipendiMeseDto(int Anno, int Mese, List<RigaStipendiDto> Righe);

/// <summary>Un compenso della tabella. Con tutti i campi vuoti si elimina quello che c'era.</summary>
public record CompensoRequest(int DipendenteId, TipoCompenso Tipo, decimal? Netto = null, decimal? Lordo = null,
    decimal? CostoAzienda = null, DateOnly? PagatoIl = null, string? Note = null)
{
    public bool Vuoto => Netto is null && Lordo is null && CostoAzienda is null && PagatoIl is null
        && string.IsNullOrWhiteSpace(Note);
}

/// <param name="Righe">Solo i compensi elencati cambiano: gli altri del mese restano come sono.</param>
public record StipendiMeseRequest(List<CompensoRequest> Righe);

public record PagaStipendiRequest(List<int> Ids, DateOnly? Data);

/// <param name="Mesi">Mesi completi tra gli ultimi 12 chiusi: con meno di 3 non si propone un valore.</param>
/// <param name="CostoInUso">La decorrenza in vigore oggi.</param>
/// <param name="PropostaDal">Il primo giorno del mese non chiuso più vecchio.</param>
public record CostoEffettivoDto(int Mesi, decimal CostoAzienda, int Minuti, decimal? CostoOrario, decimal? CostoInUso,
    DateOnly PropostaDal);

public sealed class CompensoValidator : AbstractValidator<CompensoRequest>
{
    public CompensoValidator()
    {
        RuleFor(x => x.Tipo).IsInEnum();
        When(x => !x.Vuoto, () =>
        {
            RuleFor(x => x.Netto).NotNull().WithMessage("Il netto è obbligatorio");
            RuleFor(x => x.Netto).GreaterThanOrEqualTo(0m).PrecisionScale(12, 2, true);
            RuleFor(x => x.Lordo).GreaterThanOrEqualTo(0m).PrecisionScale(12, 2, true);
            RuleFor(x => x.CostoAzienda).GreaterThanOrEqualTo(0m).PrecisionScale(12, 2, true);
            RuleFor(x => x.Note).MaximumLength(500);
        });
        // Negli altri importi (rimborsi, conguagli) i tre valori possono non essere in quest'ordine.
        When(x => x.Tipo != TipoCompenso.Altro, () =>
        {
            RuleFor(x => x.Lordo).Must((x, lordo) => !(lordo < x.Netto)).WithMessage("Il lordo non può essere sotto il netto");
            RuleFor(x => x.CostoAzienda).Must((x, costo) => !(costo < (x.Lordo ?? x.Netto)))
                .WithMessage("Il costo azienda non può essere sotto il lordo o il netto");
        });
    }
}

public sealed class StipendiMeseValidator : AbstractValidator<StipendiMeseRequest>
{
    public StipendiMeseValidator()
    {
        RuleFor(x => x.Righe).NotNull()
            .Must(r => r is null || r.DistinctBy(x => (x.DipendenteId, x.Tipo)).Count() == r.Count)
            .WithMessage("Un solo compenso per dipendente e tipo");
        RuleForEach(x => x.Righe).SetValidator(new CompensoValidator());
    }
}

public sealed class PagaStipendiValidator : AbstractValidator<PagaStipendiRequest>
{
    public PagaStipendiValidator()
    {
        RuleFor(x => x.Ids).NotEmpty().WithMessage("Scegli almeno un compenso");
        RuleFor(x => x.Data).NotNull().WithMessage("Indica la data del pagamento");
    }
}

// --- Endpoint ---

public static class StipendiEndpoints
{
    private const string Duplicato = "I compensi del mese sono cambiati nel frattempo: ricarica";

    /// <summary>/aziende/{aziendaId}/admin: compensi, pagamenti, costo orario effettivo e previsione con gli stipendi.</summary>
    public static void MapStipendi(this RouteGroupBuilder g)
    {
        g.MapGet("/stipendi", async (int? anno, int? mese, AllestimentiDbContext db, CancellationToken ct) =>
            MeseNonValido(anno, mese) ?? Results.Ok(await TabellaAsync(db, anno!.Value, mese!.Value, ct)));
        g.MapPut("/stipendi/{anno:int}/{mese:int}", SalvaAsync).Valida<StipendiMeseRequest>();
        g.MapPost("/stipendi/paga", PagaAsync).Valida<PagaStipendiRequest>();
        g.MapGet("/dipendenti/{id:int}/costo-effettivo", CostoEffettivoAsync);
    }

    private static IResult? MeseNonValido(int? anno, int? mese)
        => anno is null or < 2000 or > 2100 ? Esiti.Campo("anno", "Anno non valido")
            : mese is null or < 1 or > 12 ? Esiti.Campo("mese", "Mese da 1 a 12")
            : null;

    /// <summary>I dipendenti assunti (mai i collaboratori) attivi, più chi è stato disattivato ma nel mese ha compensi, ore o assenze.</summary>
    private static async Task<StipendiMeseDto> TabellaAsync(AllestimentiDbContext db, int anno, int mese, CancellationToken ct)
    {
        var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
        var compensi = await db.CompensiMensili.AsNoTracking().Where(c => c.Anno == anno && c.Mese == mese)
            .OrderBy(c => c.Tipo).ToListAsync(ct);
        var conCompensi = compensi.Select(c => c.DipendenteId).Distinct().ToList();
        var dipendenti = await db.Dipendenti.AsNoTracking()
            .Where(d => d.Rapporto == RapportoPersona.Dipendente && (d.Attivo || conCompensi.Contains(d.Id)
                || db.RegistrazioniOre.Any(r => r.DipendenteId == d.Id && r.Data >= dal && r.Data <= al)
                || db.Assenze.Any(a => a.DipendenteId == d.Id && a.Data >= dal && a.Data <= al)))
            .OrderBy(d => d.Cognome).ThenBy(d => d.Nome).ThenBy(d => d.Id)
            .Select(d => new { d.Id, d.Nome, d.Cognome, d.Attivo }).ToListAsync(ct);
        var perDipendente = compensi.ToLookup(c => c.DipendenteId);
        return new StipendiMeseDto(anno, mese, [.. dipendenti.Select(d => new RigaStipendiDto(d.Id, d.Nome, d.Cognome, d.Attivo,
            [.. perDipendente[d.Id].Select(c => new CompensoDto(c.Id, c.Tipo, c.Netto, c.Lordo, c.CostoAzienda, c.PagatoIl,
                c.Note, c.CostoAzienda is null))]))]);
    }

    private static async Task<IResult> SalvaAsync(int anno, int mese, StipendiMeseRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        if (MeseNonValido(anno, mese) is { } errore) return errore;
        var ids = req.Righe.Select(r => r.DipendenteId).Distinct().ToList();
        if (await db.Dipendenti.CountAsync(d => ids.Contains(d.Id), ct) != ids.Count)
            return Esiti.Campo("righe", "Dipendente non trovato");
        if (await db.Dipendenti.AnyAsync(d => ids.Contains(d.Id) && d.Rapporto == RapportoPersona.Collaboratore, ct))
            return Esiti.Campo("righe", "Un collaboratore non ha compensi mensili: fattura");

        var esistenti = await db.CompensiMensili.Where(c => c.Anno == anno && c.Mese == mese && ids.Contains(c.DipendenteId))
            .ToDictionaryAsync(c => (c.DipendenteId, c.Tipo), ct);
        foreach (var r in req.Righe)
        {
            var c = esistenti.GetValueOrDefault((r.DipendenteId, r.Tipo));
            if (r.Vuoto)
            {
                if (c is not null) db.CompensiMensili.Remove(c);
                continue;
            }
            var nuovo = c is null;
            c ??= new CompensoMensile { DipendenteId = r.DipendenteId, Anno = (short)anno, Mese = (short)mese, Tipo = r.Tipo };
            var note = string.IsNullOrWhiteSpace(r.Note) ? null : r.Note.Trim();
            if (!nuovo && c.Netto == r.Netto && c.Lordo == r.Lordo && c.CostoAzienda == r.CostoAzienda
                && c.PagatoIl == r.PagatoIl && c.Note == note) continue;
            (c.Netto, c.Lordo, c.CostoAzienda, c.PagatoIl, c.Note) = (r.Netto!.Value, r.Lordo, r.CostoAzienda, r.PagatoIl, note);
            c.Firma(ctx, nuovo);
            if (nuovo) db.CompensiMensili.Add(c);
        }
        if (await db.SalvaOConflittoAsync(Duplicato, ct) is { } conflitto) return conflitto;
        return Results.Ok(await TabellaAsync(db, anno, mese, ct));
    }

    private static async Task<IResult> PagaAsync(PagaStipendiRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        CancellationToken ct)
    {
        var ids = req.Ids.Distinct().ToList();
        var compensi = await db.CompensiMensili.Where(c => ids.Contains(c.Id)).ToListAsync(ct);
        if (compensi.Count != ids.Count) return Esiti.Campo("ids", "Compenso non trovato");
        foreach (var c in compensi)
        {
            c.PagatoIl = req.Data;
            c.Firma(ctx, false);
        }
        if (await db.SalvaOConflittoAsync(Duplicato, ct) is { } conflitto) return conflitto;
        return Results.NoContent();
    }

    private static async Task<IResult> CostoEffettivoAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx,
        TimeProvider clock, CancellationToken ct)
    {
        if (await db.Dipendenti.Where(d => d.Id == id).Select(d => (RapportoPersona?)d.Rapporto).FirstOrDefaultAsync(ct)
            is not { } rapporto) return Results.NotFound();
        if (rapporto == RapportoPersona.Collaboratore)
            return Esiti.Conflitto("Il costo effettivo non si calcola per un collaboratore: la sua tariffa è concordata");
        var oggi = await db.OggiAsync(ctx.AziendaId, clock, ct);

        var chiusi = await db.PeriodiMensili.AsNoTracking().Where(p => p.Stato == StatoPeriodo.Chiuso)
            .OrderByDescending(p => p.Anno).ThenByDescending(p => p.Mese)
            .Select(p => new { p.Anno, p.Mese }).ToListAsync(ct);
        var mesi = new List<MeseLavorato>();
        foreach (var p in chiusi.Take(CalcolatoreCostoOrario.MesiPieni))
        {
            var (dal, al) = PeriodoMensile.Intervallo(p.Anno, p.Mese);
            var compensi = await db.CompensiMensili.AsNoTracking()
                .Where(c => c.DipendenteId == id && c.Anno == p.Anno && c.Mese == p.Mese).ToListAsync(ct);
            var minuti = await db.RegistrazioniOre.Where(r => r.DipendenteId == id && r.Data >= dal && r.Data <= al)
                .SumAsync(r => r.Minuti, ct);
            mesi.Add(new MeseLavorato(p.Anno, p.Mese, compensi, minuti));
        }
        var esito = CalcolatoreCostoOrario.Calcola(mesi);

        // Il primo mese non chiuso, a partire da quello della prima registrazione di ore dell'azienda.
        var prima = await db.RegistrazioniOre.MinAsync(r => (DateOnly?)r.Data, ct) ?? oggi;
        var proposta = new DateOnly(prima.Year, prima.Month, 1);
        var mesiChiusi = chiusi.Select(p => new DateOnly(p.Anno, p.Mese, 1)).ToHashSet();
        while (mesiChiusi.Contains(proposta)) proposta = proposta.AddMonths(1);

        var inUso = await db.CostiDipendenti.AsNoTracking().Where(c => c.DipendenteId == id).Alla(oggi)
            .Select(c => (decimal?)c.CostoOrario).FirstOrDefaultAsync(ct);
        return Results.Ok(new CostoEffettivoDto(esito.Mesi, esito.CostoAzienda, esito.Minuti, esito.CostoOrario, inUso, proposta));
    }
}
