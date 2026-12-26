using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Calendario;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public enum TipoAnomalia
{
    GiornoSenzaOre,
    GiornataLunga,
    OreSuAssenza,
    AttivitaInterneElevate,
    CostoMancante,
}

/// <summary>
/// Problema da controllare prima di chiudere il mese. <see cref="Chiave"/> è stabile (stessi dati → stessa chiave) e
/// serve a ignorarla; <see cref="Bloccante"/> impedisce la chiusura e non si può ignorare.
/// </summary>
public record AnomaliaDto(string Chiave, TipoAnomalia Tipo, string Descrizione, bool Bloccante, DateOnly? Data, int? DipendenteId);

/// <summary>Anomalie del mese (una query per tipo, poi confronto in memoria) e costi orari da congelare alla chiusura.</summary>
public sealed class VerificaMeseService(AllestimentiDbContext db, TimeProvider clock)
{
    /// <summary>Oltre questa quota delle ore del mese, le attività interne di una persona sono un'anomalia.</summary>
    public const decimal QuotaAttivitaInterne = 0.20m;

    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
    private static string Giorno(DateOnly d) => d.ToString("ddd dd/MM", It);

    /// <summary>Anomalie non ignorate, ordinate per tipo e data.</summary>
    public async Task<List<AnomaliaDto>> AnomalieAsync(int anno, int mese, IReadOnlyCollection<string> ignorate, CancellationToken ct)
    {
        var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
        var ore = await db.RegistrazioniOre.AsNoTracking().Where(r => r.Data >= dal && r.Data <= al)
            .Select(r => new { r.DipendenteId, r.Data, r.Minuti, r.CommessaId, Interna = r.CommessaId == null }).ToListAsync(ct);
        var assenzeIntere = (await db.Assenze.AsNoTracking().Where(x => x.GiornataIntera && x.Data >= dal && x.Data <= al)
            .Select(x => new { x.DipendenteId, x.Data }).ToListAsync(ct)).Select(x => (x.DipendenteId, x.Data)).ToHashSet();
        var nomi = await db.Dipendenti.AsNoTracking().Select(d => new { d.Id, d.Nome, d.Cognome, d.Attivo, d.RegistraOre, d.Rapporto })
            .ToDictionaryAsync(d => d.Id, ct);
        string Nome(int id) => nomi.TryGetValue(id, out var d) ? $"{d.Nome} {d.Cognome}" : "?";

        var anomalie = new List<AnomaliaDto>();

        // GiornoSenzaOre: giorni lavorativi fino a ieri senza ore, per chi registra le ore. Un'assenza a giornata
        // intera copre il giorno; una a ore no (il resto della giornata andava lavorato). Un collaboratore non viene
        // tutti i giorni: conta solo quando aveva un lavoro pianificato.
        var ieri = (await db.OggiAsync(db.AziendaCorrenteId, clock, ct)).AddDays(-1);
        var lavorati = ore.Select(r => (r.DipendenteId, r.Data)).ToHashSet();
        lavorati.UnionWith(assenzeIntere);
        var previsti = (await PianificazioneEndpoints.Previsti(db).Where(l => l.Data >= dal && l.Data <= al)
            .Select(l => new { l.DipendenteId, l.Data }).ToListAsync(ct)).Select(l => (l.DipendenteId, l.Data)).ToHashSet();
        for (var d = dal; d <= al && d <= ieri; d = d.AddDays(1))
        {
            if (!FestivitaItaliane.ELavorativo(d)) continue;
            foreach (var p in nomi.Values.Where(p => p.Attivo && p.RegistraOre).OrderBy(p => p.Cognome).ThenBy(p => p.Nome))
                if (!lavorati.Contains((p.Id, d))
                    && (p.Rapporto != RapportoPersona.Collaboratore || previsti.Contains((p.Id, d))))
                    anomalie.Add(new($"GiornoSenzaOre:{p.Id}:{d:yyyy-MM-dd}", TipoAnomalia.GiornoSenzaOre,
                        $"{p.Nome} {p.Cognome}: nessuna ora {Giorno(d)}", false, d, p.Id));
        }

        foreach (var g in ore.GroupBy(r => (r.DipendenteId, r.Data)).Where(g => g.Sum(r => r.Minuti) > OreEndpoints.MinutiAvviso))
        {
            var minuti = g.Sum(r => r.Minuti);
            anomalie.Add(new($"GiornataLunga:{g.Key.DipendenteId}:{g.Key.Data:yyyy-MM-dd}", TipoAnomalia.GiornataLunga,
                $"{Nome(g.Key.DipendenteId)}: {minuti / 60} h {minuti % 60:00} {Giorno(g.Key.Data)}", false, g.Key.Data,
                g.Key.DipendenteId));
        }

        foreach (var g in ore.Where(r => assenzeIntere.Contains((r.DipendenteId, r.Data))).GroupBy(r => (r.DipendenteId, r.Data)))
            anomalie.Add(new($"OreSuAssenza:{g.Key.DipendenteId}:{g.Key.Data:yyyy-MM-dd}", TipoAnomalia.OreSuAssenza,
                $"{Nome(g.Key.DipendenteId)}: ore registrate in un giorno di assenza {Giorno(g.Key.Data)}", false, g.Key.Data,
                g.Key.DipendenteId));

        foreach (var g in ore.GroupBy(r => r.DipendenteId))
        {
            var totale = g.Sum(r => r.Minuti);
            var interne = g.Where(r => r.Interna).Sum(r => r.Minuti);
            if (totale > 0 && interne > totale * QuotaAttivitaInterne)
                anomalie.Add(new($"AttivitaInterneElevate:{g.Key}", TipoAnomalia.AttivitaInterneElevate,
                    $"{Nome(g.Key)}: attività interne al {Math.Round(100m * interne / totale, 0)}% delle ore del mese", false, null,
                    g.Key));
        }

        // CostoMancante: una persona con ore in un giorno in cui nessun costo orario è in vigore. Quelle comprese in un
        // compenso a corpo non ne hanno bisogno.
        var aCorpo = await OreACorpo.CaricaAsync(db, ct);
        var costi = await CostiAsync(ore.Select(r => r.DipendenteId).Distinct().ToList(), ct);
        foreach (var g in ore.GroupBy(r => r.DipendenteId))
        {
            var primo = g.Where(r => !aCorpo.Comprende(r.CommessaId, g.Key) && Costo(costi, g.Key, r.Data) is null).Select(r => (DateOnly?)r.Data).Min();
            if (primo is { } data)
                anomalie.Add(new($"CostoMancante:{g.Key}", TipoAnomalia.CostoMancante,
                    $"{Nome(g.Key)}: costo orario mancante dal {data:dd/MM}", true, data, g.Key));
        }

        return anomalie.Where(a => !ignorate.Contains(a.Chiave)).OrderBy(a => a.Tipo).ThenBy(a => a.Data).ToList();
    }

    /// <summary>Scrive su ogni registrazione del mese il costo orario in vigore quel giorno (il chiamante salva).</summary>
    public async Task CongelaCostiAsync(int anno, int mese, CancellationToken ct)
    {
        var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
        var righe = await db.RegistrazioniOre.Where(r => r.Data >= dal && r.Data <= al).ToListAsync(ct);
        var costi = await CostiAsync(righe.Select(r => r.DipendenteId).Distinct().ToList(), ct);
        foreach (var r in righe) r.CostoOrarioApplicato = Costo(costi, r.DipendenteId, r.Data);
    }

    /// <summary>Alla riapertura il costo si svuota: una richiusura lo rilegge dalle decorrenze.</summary>
    public Task SvuotaCostiAsync(int anno, int mese, CancellationToken ct)
    {
        var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
        return db.RegistrazioniOre.Where(r => r.Data >= dal && r.Data <= al)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.CostoOrarioApplicato, (decimal?)null), ct);
    }

    private async Task<Dictionary<int, List<CostoDipendente>>> CostiAsync(List<int> dipendenti, CancellationToken ct)
        => (await db.CostiDipendenti.AsNoTracking().Where(c => dipendenti.Contains(c.DipendenteId)).ToListAsync(ct))
            .GroupBy(c => c.DipendenteId).ToDictionary(g => g.Key, g => g.ToList());

    private static decimal? Costo(Dictionary<int, List<CostoDipendente>> costi, int dipendenteId, DateOnly data)
        => costi.TryGetValue(dipendenteId, out var c) ? CostoInVigore.Alla(c, data) : null;
}
