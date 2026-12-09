using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

// --- Contratti: tutti gli endpoint accettano ?dal=yyyy-MM&al=yyyy-MM (default: ultimi 12 mesi) ---

/// <summary>Un mese dell'andamento; <c>Mese</c> è "yyyy-MM". <c>Provvisorio</c> = mese non chiuso (valori correnti).</summary>
public record AndamentoMeseDto(string Mese, decimal Imponibile, int Minuti, bool Provvisorio, decimal ImponibileAnnoPrima);
/// <summary><c>EuroOra</c> = imponibile ÷ ore lavorate; null se il cliente non ha ore (es. solo canone).</summary>
public record DashboardClienteDto(int ClienteId, string Nome, decimal Imponibile, int Minuti, decimal? EuroOra);
public record DashboardAttivitaDto(int TipoAttivitaId, string Nome, int Minuti, decimal Importo);
/// <summary>
/// <c>CostoInterno</c> = minuti/60 × CostoInternoOrario attuale; <c>Margine</c> = importo manodopera − costo interno.
/// Entrambi null se il dipendente non ha CostoInternoOrario: le sue ore sono escluse dal margine.
/// </summary>
public record DashboardDipendenteDto(int DipendenteId, string Nome, int Minuti, decimal ImportoManodopera, decimal? CostoInterno,
    decimal? Margine);
/// <summary><c>IncidenzaPercentuale</c> = importo trasferte ÷ importo totale degli interventi × 100 (1 decimale).</summary>
public record DashboardTrasferteDto(decimal Km, decimal Importo, decimal IncidenzaPercentuale);
public record DashboardAttrezzaturaDto(int AttrezzaturaId, string Nome, TipoCosto TipoCosto, decimal Quantita, decimal Importo);

/// <summary>Intervallo di mesi chiuso [Dal, Al], primo giorno di ciascun mese.</summary>
public readonly record struct IntervalloMesi(DateOnly Dal, DateOnly Al)
{
    public const int MaxMesi = 36;

    public DateOnly UltimoGiorno => Al.AddMonths(1).AddDays(-1);

    public IEnumerable<DateOnly> Mesi()
    {
        for (var m = Dal; m <= Al; m = m.AddMonths(1)) yield return m;
    }

    public IntervalloMesi AnnoPrima => new(Dal.AddYears(-1), Al.AddYears(-1));

    public static string Chiave(DateOnly mese) => mese.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>Legge "yyyy-MM"; senza parametri gli ultimi 12 mesi fino al mese corrente. Errore come ProblemDetails.</summary>
    public static (IntervalloMesi Intervallo, IResult? Errore) Leggi(string? dal, string? al, DateOnly oggi)
    {
        var corrente = new DateOnly(oggi.Year, oggi.Month, 1);
        if (!Mese(al, corrente, out var a)) return (default, Esiti.Campo("al", "Mese non valido: usa il formato aaaa-mm"));
        if (!Mese(dal, a.AddMonths(-11), out var d)) return (default, Esiti.Campo("dal", "Mese non valido: usa il formato aaaa-mm"));
        if (d > a) return (default, Esiti.Campo("dal", "Il mese iniziale non può seguire quello finale"));
        if ((a.Year - d.Year) * 12 + a.Month - d.Month + 1 > MaxMesi)
            return (default, Esiti.Campo("dal", $"L'intervallo non può superare {MaxMesi} mesi"));
        return (new IntervalloMesi(d, a), null);
    }

    private static bool Mese(string? testo, DateOnly predefinito, out DateOnly mese)
    {
        mese = predefinito;
        if (string.IsNullOrWhiteSpace(testo)) return true;
        if (!DateOnly.TryParseExact(testo.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var m)
            || m.Year is < 2000 or > 2100) return false;
        mese = m;
        return true;
    }
}

/// <summary>
/// Indicatori aggregati dell'azienda corrente (query filtrate dal DbContext). Imponibile e minuti per cliente e mese
/// vengono, per i mesi chiusi, dai totali salvati alla chiusura (<see cref="ReportClienteMese"/>) e, per gli altri, dal
/// <see cref="ReportClienteBuilder"/>: coincidono quindi con il riepilogo clienti di ogni mese, canoni compresi.
/// Attività, dipendenti, trasferte e attrezzature si aggregano dagli interventi (a valore di consuntivo).
/// </summary>
public sealed class DashboardService(RapportiniDbContext db, ReportClienteBuilder report)
{
    private sealed record RigaClienteMese(DateOnly Mese, int ClienteId, string Nome, int Minuti, decimal Imponibile);

    public async Task<List<AndamentoMeseDto>> AndamentoAsync(IntervalloMesi intervallo, CancellationToken ct)
    {
        var (correnti, chiusi) = await RigheClientiAsync(intervallo, ct);
        var (prima, _) = await RigheClientiAsync(intervallo.AnnoPrima, ct);
        return intervallo.Mesi().Select(m =>
        {
            var delMese = correnti.Where(r => r.Mese == m).ToList();
            return new AndamentoMeseDto(IntervalloMesi.Chiave(m), delMese.Sum(r => r.Imponibile), delMese.Sum(r => r.Minuti),
                !chiusi.Contains(m), prima.Where(r => r.Mese == m.AddYears(-1)).Sum(r => r.Imponibile));
        }).ToList();
    }

    public async Task<List<DashboardClienteDto>> ClientiAsync(IntervalloMesi intervallo, CancellationToken ct)
    {
        var (righe, _) = await RigheClientiAsync(intervallo, ct);
        return righe.GroupBy(r => r.ClienteId)
            .Select(g =>
            {
                var imponibile = g.Sum(r => r.Imponibile);
                var minuti = g.Sum(r => r.Minuti);
                return new DashboardClienteDto(g.Key, g.First().Nome, imponibile, minuti, EuroOra(imponibile, minuti));
            })
            .OrderByDescending(c => c.Imponibile).ThenBy(c => c.Nome).ToList();
    }

    public async Task<List<DashboardAttivitaDto>> AttivitaAsync(IntervalloMesi intervallo, CancellationToken ct)
    {
        var (dal, al) = (intervallo.Dal, intervallo.UltimoGiorno);
        var righe = await db.Interventi.AsNoTracking().Where(i => i.Data >= dal && i.Data <= al)
            .SelectMany(i => i.Attivita)
            .GroupBy(r => new { r.TipoAttivitaId, r.TipoAttivita!.Nome })
            .Select(g => new DashboardAttivitaDto(g.Key.TipoAttivitaId, g.Key.Nome, g.Sum(r => r.Minuti), g.Sum(r => r.Importo)))
            .ToListAsync(ct);
        return righe.OrderByDescending(r => r.Minuti).ThenBy(r => r.Nome).ToList();
    }

    public async Task<List<DashboardDipendenteDto>> DipendentiAsync(IntervalloMesi intervallo, CancellationToken ct)
    {
        var (dal, al) = (intervallo.Dal, intervallo.UltimoGiorno);
        var righe = await db.Interventi.AsNoTracking().Where(i => i.Data >= dal && i.Data <= al)
            .GroupBy(i => new { i.DipendenteId, i.Dipendente!.Nome, i.Dipendente.Cognome, i.Dipendente.CostoInternoOrario })
            .Select(g => new
            {
                g.Key.DipendenteId, g.Key.Nome, g.Key.Cognome, g.Key.CostoInternoOrario,
                Minuti = g.Sum(i => i.MinutiTotali), Manodopera = g.Sum(i => i.ImportoManodopera),
            })
            .ToListAsync(ct);
        return righe.Select(r =>
            {
                decimal? costo = r.CostoInternoOrario is { } c ? Arrotonda(r.Minuti / 60m * c) : null;
                return new DashboardDipendenteDto(r.DipendenteId, $"{r.Nome} {r.Cognome}", r.Minuti, r.Manodopera, costo,
                    costo is null ? null : r.Manodopera - costo.Value);
            })
            .OrderByDescending(r => r.Minuti).ThenBy(r => r.Nome).ToList();
    }

    public async Task<DashboardTrasferteDto> TrasferteAsync(IntervalloMesi intervallo, CancellationToken ct)
    {
        var (dal, al) = (intervallo.Dal, intervallo.UltimoGiorno);
        var t = await db.Interventi.AsNoTracking().Where(i => i.Data >= dal && i.Data <= al)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Km = g.Sum(i => i.KmTrasferta ?? 0m), Importo = g.Sum(i => i.ImportoTrasferta), Totale = g.Sum(i => i.ImportoTotale),
            })
            .FirstOrDefaultAsync(ct);
        if (t is null) return new DashboardTrasferteDto(0, 0, 0);
        var incidenza = t.Totale == 0 ? 0 : Math.Round(t.Importo / t.Totale * 100m, 1, MidpointRounding.AwayFromZero);
        return new DashboardTrasferteDto(t.Km, t.Importo, incidenza);
    }

    public async Task<List<DashboardAttrezzaturaDto>> AttrezzatureAsync(IntervalloMesi intervallo, CancellationToken ct)
    {
        var (dal, al) = (intervallo.Dal, intervallo.UltimoGiorno);
        var righe = await db.Interventi.AsNoTracking().Where(i => i.Data >= dal && i.Data <= al)
            .SelectMany(i => i.Attrezzature)
            .GroupBy(u => new { u.AttrezzaturaId, u.Attrezzatura!.Nome, u.Attrezzatura.TipoCosto })
            .Select(g => new DashboardAttrezzaturaDto(g.Key.AttrezzaturaId, g.Key.Nome, g.Key.TipoCosto, g.Sum(u => u.Quantita),
                g.Sum(u => u.Importo)))
            .ToListAsync(ct);
        return righe.OrderByDescending(r => r.Importo).ThenBy(r => r.Nome).ToList();
    }

    /// <summary>
    /// Imponibile e minuti per cliente e mese nell'intervallo, con l'insieme dei mesi chiusi. I mesi non chiusi si calcolano
    /// solo se hanno interventi o un contratto di canone attivo (altrimenti sono vuoti).
    /// </summary>
    private async Task<(List<RigaClienteMese> Righe, HashSet<DateOnly> Chiusi)> RigheClientiAsync(IntervalloMesi intervallo,
        CancellationToken ct)
    {
        var (dal, al) = (intervallo.Dal, intervallo.UltimoGiorno);
        int Indice(int anno, int mese) => anno * 12 + mese;
        var (iDal, iAl) = (Indice(dal.Year, dal.Month), Indice(al.Year, al.Month));

        var chiusi = (await db.PeriodiMensili.AsNoTracking()
                .Where(p => p.Stato == StatoPeriodo.Chiuso && p.Anno * 12 + p.Mese >= iDal && p.Anno * 12 + p.Mese <= iAl)
                .Select(p => new { p.Anno, p.Mese }).ToListAsync(ct))
            .Select(p => new DateOnly(p.Anno, p.Mese, 1)).ToHashSet();

        var righe = (await db.ReportClientiMese.AsNoTracking()
                .Where(r => r.PeriodoMensile!.Stato == StatoPeriodo.Chiuso
                    && r.PeriodoMensile.Anno * 12 + r.PeriodoMensile.Mese >= iDal && r.PeriodoMensile.Anno * 12 + r.PeriodoMensile.Mese <= iAl)
                .Select(r => new { r.PeriodoMensile!.Anno, r.PeriodoMensile.Mese, r.ClienteId, r.Cliente!.Nome, r.Minuti, r.Imponibile })
                .ToListAsync(ct))
            .Select(r => new RigaClienteMese(new DateOnly(r.Anno, r.Mese, 1), r.ClienteId, r.Nome, r.Minuti, r.Imponibile))
            .ToList();

        var conInterventi = (await db.Interventi.AsNoTracking().Where(i => i.Data >= dal && i.Data <= al)
                .Select(i => new { i.Data.Year, i.Data.Month }).Distinct().ToListAsync(ct))
            .Select(m => new DateOnly(m.Year, m.Month, 1)).ToHashSet();
        var contratti = await db.ContrattiCanone.AsNoTracking().Where(c => c.Dal <= al && (c.Al == null || c.Al >= dal))
            .Select(c => new { c.Dal, c.Al }).ToListAsync(ct);

        foreach (var m in intervallo.Mesi().Where(m => !chiusi.Contains(m)))
        {
            var fine = m.AddMonths(1).AddDays(-1);
            if (!conInterventi.Contains(m) && !contratti.Any(c => c.Dal <= fine && (c.Al == null || c.Al >= m))) continue;
            foreach (var r in await report.MeseAsync(m.Year, m.Month, ct))
                righe.Add(new RigaClienteMese(m, r.Cliente.Id, r.Cliente.Nome, r.Minuti, r.Imponibile));
        }
        return (righe, chiusi);
    }

    public static decimal? EuroOra(decimal imponibile, int minuti)
        => minuti == 0 ? null : Arrotonda(imponibile * 60m / minuti);

    private static decimal Arrotonda(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}

public static class DashboardEndpoints
{
    /// <summary>/aziende/{aziendaId}/admin/dashboard: indicatori per un intervallo di mesi (solo amministratore).</summary>
    public static void MapDashboard(this RouteGroupBuilder g)
    {
        g.MapGet("/andamento", (string? dal, string? al, DashboardService s, TimeProvider clock, CancellationToken ct)
            => Esegui(dal, al, clock, i => s.AndamentoAsync(i, ct)));
        g.MapGet("/clienti", (string? dal, string? al, DashboardService s, TimeProvider clock, CancellationToken ct)
            => Esegui(dal, al, clock, i => s.ClientiAsync(i, ct)));
        g.MapGet("/attivita", (string? dal, string? al, DashboardService s, TimeProvider clock, CancellationToken ct)
            => Esegui(dal, al, clock, i => s.AttivitaAsync(i, ct)));
        g.MapGet("/dipendenti", (string? dal, string? al, DashboardService s, TimeProvider clock, CancellationToken ct)
            => Esegui(dal, al, clock, i => s.DipendentiAsync(i, ct)));
        g.MapGet("/trasferte", (string? dal, string? al, DashboardService s, TimeProvider clock, CancellationToken ct)
            => Esegui(dal, al, clock, i => s.TrasferteAsync(i, ct)));
        g.MapGet("/attrezzature", (string? dal, string? al, DashboardService s, TimeProvider clock, CancellationToken ct)
            => Esegui(dal, al, clock, i => s.AttrezzatureAsync(i, ct)));
    }

    private static async Task<IResult> Esegui<T>(string? dal, string? al, TimeProvider clock, Func<IntervalloMesi, Task<T>> query)
    {
        var (intervallo, errore) = IntervalloMesi.Leggi(dal, al, ValidatoreIntervento.OggiIn(clock));
        return errore ?? Results.Ok(await query(intervallo));
    }
}
