using Allestimenti.Domain.Entita;

namespace Allestimenti.Domain;

/// <param name="AMagazzino">Solo per i materiali: se è gestito a magazzino conta ciò che si è prelevato.</param>
/// <param name="Costo">Null = sconosciuto.</param>
public record VoceConsuntivo(TipoVoceBudget Tipo, int? ArticoloId, int? TipoLavorazioneId, string Descrizione,
    decimal Quantita, int Minuti, decimal? Costo, bool AMagazzino = true);

/// <param name="CostoOrario">Reale o standard, secondo la vista; null = sconosciuto.</param>
public record OraConsuntivo(int Minuti, decimal? CostoOrario, int? TipoLavorazioneId);

/// <param name="Quantita">Con segno: negativa se esce dal magazzino.</param>
public record MovimentoConsuntivo(int Id, int ArticoloId, string Articolo, decimal Quantita, decimal? Valore,
    int? StornoDiId = null);

public record DatiConsuntivo(decimal Ricavo, IReadOnlyList<VoceConsuntivo> Voci, IReadOnlyList<OraConsuntivo> Ore,
    IReadOnlyList<MovimentoConsuntivo> Movimenti, IReadOnlyList<decimal> CostiEsterni);

public record CostiConsuntivo(decimal Manodopera, decimal Materiali, decimal Altro)
{
    public decimal Totale => Manodopera + Materiali + Altro;
}

/// <summary>Scostamento di un articolo: quantità e costo, previsti ed effettivi.</summary>
public record ScostamentoArticolo(int ArticoloId, string Descrizione, decimal QuantitaPrevista, decimal Quantita,
    decimal CostoPrevisto, decimal Costo, bool AMagazzino);

/// <summary>Scostamento di una lavorazione (null = ore o voci senza lavorazione).</summary>
public record ScostamentoLavorazione(int? TipoLavorazioneId, int MinutiPrevisti, int Minuti, decimal CostoPrevisto,
    decimal Costo);

public record RisultatoConsuntivo(decimal Ricavo, CostiConsuntivo Previsto, CostiConsuntivo Effettivo, int MinutiPrevisti,
    int Minuti, IReadOnlyList<string> Mancanze, IReadOnlyList<ScostamentoArticolo> Articoli,
    IReadOnlyList<ScostamentoLavorazione> Lavorazioni)
{
    public decimal Margine => Ricavo - Effettivo.Totale;
    public bool Parziale => Mancanze.Count > 0;
}

/// <summary>Confronto tra previsto ed effettivo di una commessa (design D2 di add-consuntivo).</summary>
public static class CalcolatoreConsuntivo
{
    public static decimal Arrotonda(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    public static decimal CostoOre(int minuti, decimal costoOrario) => Arrotonda(minuti * costoOrario / 60);

    /// <param name="mancaCostoOrario">Come si chiama, in questa vista, un costo orario sconosciuto.</param>
    public static RisultatoConsuntivo Calcola(DatiConsuntivo d, string mancaCostoOrario = "ore senza costo orario")
    {
        // Un movimento stornato e il suo storno si annullano: non contano, neanche tra quelli senza costo.
        var stornati = d.Movimenti.Select(m => m.StornoDiId).OfType<int>().ToHashSet();
        var movimenti = d.Movimenti.Where(m => m.StornoDiId is null && !stornati.Contains(m.Id)).ToList();

        // Gli articoli non a magazzino contano per il previsto: nessuno registra quante viti ha usato.
        var mossi = movimenti.Select(m => m.ArticoloId).ToHashSet();
        bool ContaIlPrevisto(VoceConsuntivo v) => v.Tipo == TipoVoceBudget.Materiale && !v.AMagazzino
            && (v.ArticoloId is not { } a || !mossi.Contains(a));

        decimal Somma(TipoVoceBudget tipo) => d.Voci.Where(v => v.Tipo == tipo).Sum(v => v.Costo ?? 0);
        var previsto = new CostiConsuntivo(Somma(TipoVoceBudget.Manodopera), Somma(TipoVoceBudget.Materiale),
            Somma(TipoVoceBudget.Altro));

        var ore = d.Ore.Select(o => (Ora: o, Costo: o.CostoOrario is { } c ? CostoOre(o.Minuti, c) : 0m)).ToList();
        var effettivo = new CostiConsuntivo(ore.Sum(o => o.Costo),
            -movimenti.Sum(m => m.Valore ?? 0) + d.Voci.Where(ContaIlPrevisto).Sum(v => v.Costo ?? 0),
            d.CostiEsterni.Sum());

        var mancanze = new List<string>();
        var senzaCosto = d.Ore.Where(o => o.CostoOrario is null).Sum(o => o.Minuti);
        if (senzaCosto > 0) mancanze.Add($"{Durata(senzaCosto)} di {mancaCostoOrario}");
        var materiali = movimenti.Where(m => m.Valore is null).Select(m => m.Articolo).Distinct().Order().ToList();
        if (materiali.Count > 0) mancanze.Add("Materiali movimentati senza costo: " + string.Join(", ", materiali));
        var voci = d.Voci.Where(v => v.Costo is null).Select(v => v.Descrizione).Distinct().ToList();
        if (voci.Count > 0) mancanze.Add("Voci di budget senza costo: " + string.Join(", ", voci));

        var vociMateriali = d.Voci.Where(v => v.Tipo == TipoVoceBudget.Materiale && v.ArticoloId is not null)
            .ToLookup(v => v.ArticoloId!.Value);
        var perArticolo = movimenti.ToLookup(m => m.ArticoloId);
        var articoli = vociMateriali.Select(g => g.Key).Union(perArticolo.Select(g => g.Key)).Select(id =>
        {
            var budget = vociMateriali[id].ToList();
            var mosse = perArticolo[id].ToList();
            var fisse = budget.Where(ContaIlPrevisto).ToList();
            return new ScostamentoArticolo(id, budget.FirstOrDefault()?.Descrizione ?? mosse[0].Articolo,
                budget.Sum(v => v.Quantita), fisse.Count > 0 ? fisse.Sum(v => v.Quantita) : -mosse.Sum(m => m.Quantita),
                budget.Sum(v => v.Costo ?? 0), -mosse.Sum(m => m.Valore ?? 0) + fisse.Sum(v => v.Costo ?? 0),
                fisse.Count == 0);
        }).OrderBy(a => a.Descrizione).ToList();

        var manodopera = d.Voci.Where(v => v.Tipo == TipoVoceBudget.Manodopera).ToLookup(v => v.TipoLavorazioneId);
        var perLavorazione = ore.ToLookup(o => o.Ora.TipoLavorazioneId);
        var lavorazioni = manodopera.Select(g => g.Key).Union(perLavorazione.Select(g => g.Key))
            .Select(id => new ScostamentoLavorazione(id, manodopera[id].Sum(v => v.Minuti),
                perLavorazione[id].Sum(o => o.Ora.Minuti), manodopera[id].Sum(v => v.Costo ?? 0),
                perLavorazione[id].Sum(o => o.Costo)))
            .ToList();

        return new(d.Ricavo, previsto, effettivo, lavorazioni.Sum(l => l.MinutiPrevisti), d.Ore.Sum(o => o.Minuti), mancanze,
            articoli, lavorazioni);
    }

    /// <summary>"1 h 30 min", per i messaggi.</summary>
    public static string Durata(int minuti)
        => minuti < 60 ? $"{minuti} min" : minuti % 60 == 0 ? $"{minuti / 60} h" : $"{minuti / 60} h {minuti % 60} min";
}
