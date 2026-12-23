using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record RifCommessa(int Id, short Anno, int Numero, string Titolo, string Cliente);

// --- Situazione (Amministratore e Ufficio): prezzi e ore, nessun costo ---

public record StatoConteggioDto(StatoCommessa Stato, int Quante);
public record RitardoDto(RifCommessa Commessa, DateOnly ConsegnaPrevista, int Giorni);
public record DaFatturareDto(RifCommessa Commessa, decimal Importo);
public record SenzaRegistrazioniDto(RifCommessa Commessa, bool SenzaOre, bool SenzaPrelievi);

/// <param name="MinutiPrevisti">Delle commesse non ancora consegnate, come quelli effettivi.</param>
/// <param name="Residuo">Imponibile ancora da fatturare su tutte le commesse.</param>
/// <param name="Consegnate">Consegnate con un residuo: da mettere in evidenza.</param>
public record CruscottoDto(List<StatoConteggioDto> Stati, List<RitardoDto> InRitardo, int MinutiPrevisti, int Minuti,
    decimal Residuo, List<DaFatturareDto> Consegnate, decimal FatturatoMese, List<SenzaRegistrazioniDto> SenzaRegistrazioni);

// --- Risultati per periodo (solo Amministratore) ---

/// <param name="Provvisorio">Il consuntivo non è chiuso.</param>
public record MargineDto(RifCommessa Commessa, TipoCommessa Tipo, DateOnly ConsegnatoIl, decimal Ricavo, decimal Costo,
    decimal Margine, bool Provvisorio, bool Parziale);

public record MargineTipoDto(TipoCommessa Tipo, int Quante, decimal Ricavo, decimal Costo, decimal Margine, bool Provvisorio);

/// <param name="Percentuale">Null se non c'erano ore previste.</param>
public record ScostamentoOreDto(int? TipoLavorazioneId, string Nome, int MinutiPrevisti, int Minuti, decimal? Percentuale);

/// <param name="Provvisorio">Il periodo comprende mesi non chiusi.</param>
public record AttivitaInterneDto(int Minuti, decimal Costo, int MinutiSenzaCosto, bool Provvisorio);

public record RisultatiDto(DateOnly Dal, DateOnly Al, List<MargineDto> Commesse, List<MargineTipoDto> Tipi,
    List<ScostamentoOreDto> Lavorazioni, AttivitaInterneDto AttivitaInterne);

public static class CruscottoEndpoints
{
    /// <summary>/aziende/{aziendaId}/gestione/cruscotto.</summary>
    public static void MapCruscotto(this RouteGroupBuilder g) => g.MapGet("/cruscotto", SituazioneAsync);

    /// <summary>/aziende/{aziendaId}/admin/cruscotto?dal=&amp;al=.</summary>
    public static void MapCruscottoAdmin(this RouteGroupBuilder g) => g.MapGet("/cruscotto", RisultatiAsync);

    private static async Task<IResult> SituazioneAsync(AllestimentiDbContext db, IAziendaCorrente azienda,
        TimeProvider clock, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var tutte = await db.Commesse.AsNoTracking().Where(c => c.Stato != StatoCommessa.Annullata).ToListAsync(ct);
        var ids = tutte.Select(c => c.Id).ToList();
        var caricatore = new CaricatoreConsuntivo(db);
        var fatturato = await caricatore.FatturatoAsync(ids, ct);

        // Il residuo di un Intervento senza preventivo non ancora fatturato è la sua proposta: va calcolata.
        var daProporre = tutte.Where(c => c.PreventivoId is null && fatturato.GetValueOrDefault(c.Id) <= 0).ToList();
        var proposte = await caricatore.CaricaAsync(daProporre, false, ct);
        var residui = tutte.ToDictionary(c => c.Id, c =>
            c.PreventivoId is not null ? Math.Max(0, c.RicavoPrevisto - fatturato.GetValueOrDefault(c.Id))
            : proposte.TryGetValue(c.Id, out var p) ? p.Residuo : 0);

        var aperte = tutte.Where(c => c.Stato != StatoCommessa.Consegnata).Select(c => c.Id).ToList();
        var previsti = await db.FasiCommessa.Where(f => aperte.Contains(f.CommessaId)).SumAsync(f => f.MinutiPrevisti, ct);
        var effettivi = await db.RegistrazioniOre.Where(r => r.CommessaId != null && aperte.Contains(r.CommessaId.Value))
            .SumAsync(r => r.Minuti, ct);

        var consegnate = tutte.Where(c => c.Stato == StatoCommessa.Consegnata).Select(c => c.Id).ToList();
        var conOre = (await db.RegistrazioniOre.Where(r => r.CommessaId != null && consegnate.Contains(r.CommessaId.Value))
            .Select(r => r.CommessaId!.Value).Distinct().ToListAsync(ct)).ToHashSet();
        var conPrelievi = (await db.MovimentiMagazzino
            .Where(m => m.CommessaId != null && consegnate.Contains(m.CommessaId.Value))
            .GroupBy(m => m.CommessaId!.Value).Where(g => g.Sum(m => m.Quantita) != 0).Select(g => g.Key)
            .ToListAsync(ct)).ToHashSet();

        // Fatturato del mese: i documenti emessi (non le bozze né gli scarti), con le note di credito in meno.
        var (dal, al) = PeriodoMensile.Intervallo(oggi.Year, oggi.Month);
        var mese = await db.Fatture.Where(f => f.Data >= dal && f.Data <= al && f.Numero != null
                && f.Stato != StatoFattura.Bozza && f.Stato != StatoFattura.Scartata)
            .SumAsync(f => f.Tipo == TipoFattura.NotaCredito ? -f.Imponibile : f.Imponibile, ct);

        var clienti = await ClientiAsync(db, tutte, ct);
        RifCommessa Rif(Commessa c) => new(c.Id, c.Anno, c.Numero, c.Titolo, clienti.GetValueOrDefault(c.SoggettoId, ""));
        var recenti = tutte.OrderByDescending(c => c.Anno).ThenByDescending(c => c.Numero).ToList();

        return Results.Ok(new CruscottoDto(
            [.. tutte.GroupBy(c => c.Stato).OrderBy(g => g.Key).Select(g => new StatoConteggioDto(g.Key, g.Count()))],
            [
                .. tutte.Where(c => c.ConsegnaPrevista < oggi
                        && c.Stato is not (StatoCommessa.Completata or StatoCommessa.Consegnata))
                    .OrderBy(c => c.ConsegnaPrevista)
                    .Select(c => new RitardoDto(Rif(c), c.ConsegnaPrevista!.Value,
                        oggi.DayNumber - c.ConsegnaPrevista.Value.DayNumber)),
            ],
            previsti, effettivi, residui.Values.Sum(),
            [
                .. recenti.Where(c => c.Stato == StatoCommessa.Consegnata && residui[c.Id] > 0)
                    .Select(c => new DaFatturareDto(Rif(c), residui[c.Id])),
            ],
            mese,
            [
                .. recenti.Where(c => c.Stato == StatoCommessa.Consegnata
                        && (!conOre.Contains(c.Id) || !conPrelievi.Contains(c.Id)))
                    .Select(c => new SenzaRegistrazioniDto(Rif(c), !conOre.Contains(c.Id), !conPrelievi.Contains(c.Id))),
            ]));
    }

    /// <summary>
    /// Contano le commesse consegnate nel periodo, per intero: il confronto tra previsto ed effettivo ha senso solo a
    /// lavoro finito. Le attività interne contano per la data delle ore.
    /// </summary>
    private static async Task<IResult> RisultatiAsync(DateOnly dal, DateOnly al, AllestimentiDbContext db,
        CancellationToken ct)
    {
        if (al < dal) return Esiti.Campo("al", "La data finale precede quella iniziale");

        var commesse = await db.Commesse.AsNoTracking()
            .Where(c => c.Stato == StatoCommessa.Consegnata && c.ConsegnatoIl >= dal && c.ConsegnatoIl <= al)
            .OrderBy(c => c.ConsegnatoIl).ThenBy(c => c.Numero).ToListAsync(ct);
        var ids = commesse.Select(c => c.Id).ToList();
        var caricatore = new CaricatoreConsuntivo(db);
        var dati = await caricatore.CaricaAsync(commesse, true, ct);
        var chiusure = await db.ConsuntiviCommessa.AsNoTracking().Where(c => c.Chiuso && ids.Contains(c.CommessaId))
            .ToDictionaryAsync(c => c.CommessaId, ct);
        var clienti = await ClientiAsync(db, commesse, ct);

        var margini = new List<MargineDto>();
        var lavorazioni = new List<ScostamentoLavorazione>();
        foreach (var c in commesse)
        {
            var r = ConsuntivoEndpoints.Calcola(dati[c.Id], true);
            var f = chiusure.GetValueOrDefault(c.Id);
            var ricavo = f?.Ricavo ?? r.Ricavo;
            var costo = f is null ? r.Effettivo.Totale : f.CostoManodopera + f.CostoMateriali + f.CostoAltro;
            margini.Add(new(new(c.Id, c.Anno, c.Numero, c.Titolo, clienti.GetValueOrDefault(c.SoggettoId, "")), c.Tipo,
                c.ConsegnatoIl!.Value, ricavo, costo, ricavo - costo, f is null, f?.Parziale ?? r.Parziale));
            // Senza preventivo non ci sono ore previste: le sue gonfierebbero lo scostamento.
            if (c.PreventivoId is not null) lavorazioni.AddRange(r.Lavorazioni);
        }

        var interne = await db.RegistrazioniOre.AsNoTracking()
            .Where(r => r.CommessaId == null && r.Data >= dal && r.Data <= al).ToListAsync(ct);
        var costoOrario = await caricatore.CostiRealiAsync(interne, ct);
        var chiusi = await db.PeriodiMensili.CountAsync(p => p.Stato == StatoPeriodo.Chiuso
            && p.Anno * 12 + p.Mese >= dal.Year * 12 + dal.Month && p.Anno * 12 + p.Mese <= al.Year * 12 + al.Month, ct);
        var mesi = (al.Year - dal.Year) * 12 + al.Month - dal.Month + 1;

        return Results.Ok(new RisultatiDto(dal, al, margini,
            [
                .. margini.GroupBy(m => m.Tipo).OrderBy(g => g.Key).Select(g => new MargineTipoDto(g.Key, g.Count(),
                    g.Sum(m => m.Ricavo), g.Sum(m => m.Costo), g.Sum(m => m.Margine), g.Any(m => m.Provvisorio))),
            ],
            [
                .. lavorazioni.GroupBy(l => l.TipoLavorazioneId).Select(g =>
                    {
                        var previsti = g.Sum(l => l.MinutiPrevisti);
                        var minuti = g.Sum(l => l.Minuti);
                        return new ScostamentoOreDto(g.Key,
                            g.Key is { } t ? caricatore.Lavorazioni[t].Nome : "Senza lavorazione", previsti, minuti,
                            previsti == 0 ? null
                                : Math.Round((minuti - previsti) * 100m / previsti, 1, MidpointRounding.AwayFromZero));
                    })
                    .OrderBy(l => l.TipoLavorazioneId is null).ThenBy(l => l.Nome),
            ],
            new(interne.Sum(r => r.Minuti),
                interne.Sum(r => costoOrario(r) is { } c ? CalcolatoreConsuntivo.CostoOre(r.Minuti, c) : 0),
                interne.Where(r => costoOrario(r) is null).Sum(r => r.Minuti), chiusi < mesi)));
    }

    private static async Task<Dictionary<int, string>> ClientiAsync(AllestimentiDbContext db,
        IEnumerable<Commessa> commesse, CancellationToken ct)
    {
        var ids = commesse.Select(c => c.SoggettoId).Distinct().ToList();
        return await db.Soggetti.AsNoTracking().Where(s => ids.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.NomeCompleto, ct);
    }
}
