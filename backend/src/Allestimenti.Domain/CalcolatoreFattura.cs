namespace Allestimenti.Domain;

/// <summary>Una quota di imponibile per aliquota (percentuale e natura).</summary>
public record QuotaIva(decimal Percentuale, string? Natura, decimal Imponibile);

/// <param name="Percentuale">Aliquota della riga.</param>
/// <param name="Importo">Con segno: negativo per sconti e storni. Le righe descrittive non entrano.</param>
public record RigaDaTotalizzare(decimal Percentuale, string? Natura, decimal Importo);

public record RiepilogoFattura(IReadOnlyList<RiepilogoIva> PerAliquota, decimal Imponibile, decimal Iva, decimal Totale);

/// <summary>Formule delle fatture (design D2 di add-fatturazione): acconto, saldo, sconto e storni.</summary>
public static class CalcolatoreFattura
{
    public static decimal Arrotonda(decimal v) => CalcolatorePreventivo.Arrotonda(v);

    /// <summary>Raggruppa per aliquota; l'IVA si arrotonda una volta per aliquota sulla somma degli importi.</summary>
    public static RiepilogoFattura Totali(IEnumerable<RigaDaTotalizzare> righe)
    {
        IReadOnlyList<RiepilogoIva> riepilogo =
        [
            .. righe.GroupBy(r => (r.Percentuale, r.Natura))
                .OrderByDescending(g => g.Key.Percentuale).ThenBy(g => g.Key.Natura, StringComparer.Ordinal)
                .Select(g =>
                {
                    var imponibile = g.Sum(r => r.Importo);
                    return new RiepilogoIva(g.Key.Percentuale, g.Key.Natura, imponibile, imponibile,
                        Arrotonda(imponibile * g.Key.Percentuale / 100));
                }),
        ];
        var imp = riepilogo.Sum(r => r.Imponibile);
        var iva = riepilogo.Sum(r => r.Iva);
        return new(riepilogo, imp, iva, imp + iva);
    }

    /// <summary>
    /// Ripartisce l'imponibile <paramref name="importo"/> tra le aliquote in proporzione agli imponibili; l'ultima
    /// prende il resto, così la somma è esatta.
    /// </summary>
    public static IReadOnlyList<QuotaIva> RipartisciAcconto(IReadOnlyList<QuotaIva> quote, decimal importo)
    {
        var ordinate = quote.Where(q => q.Imponibile != 0).OrderByDescending(q => q.Percentuale)
            .ThenBy(q => q.Natura, StringComparer.Ordinal).ToList();
        var totale = ordinate.Sum(q => q.Imponibile);
        if (ordinate.Count == 0 || totale == 0) return [];
        var risultato = new List<QuotaIva>(ordinate.Count);
        var assegnato = 0m;
        for (var i = 0; i < ordinate.Count; i++)
        {
            var parte = i == ordinate.Count - 1 ? importo - assegnato : Arrotonda(importo * ordinate[i].Imponibile / totale);
            assegnato += parte;
            risultato.Add(ordinate[i] with { Imponibile = parte });
        }
        return risultato;
    }

    /// <summary>Quanto resta da fatturare per aliquota: commessa meno già fatturato (al netto degli storni).</summary>
    public static IReadOnlyList<QuotaIva> Residuo(IEnumerable<QuotaIva> commessa, IEnumerable<QuotaIva> fatturato)
    {
        var f = fatturato.GroupBy(q => (q.Percentuale, q.Natura)).ToDictionary(g => g.Key, g => g.Sum(q => q.Imponibile));
        return [.. Somma(commessa).Select(q => q with { Imponibile = q.Imponibile - f.GetValueOrDefault((q.Percentuale, q.Natura)) })];
    }

    /// <summary>Somma le quote con la stessa aliquota.</summary>
    public static IReadOnlyList<QuotaIva> Somma(IEnumerable<QuotaIva> quote)
        => [.. quote.GroupBy(q => (q.Percentuale, q.Natura))
            .OrderByDescending(g => g.Key.Percentuale).ThenBy(g => g.Key.Natura, StringComparer.Ordinal)
            .Select(g => new QuotaIva(g.Key.Percentuale, g.Key.Natura, g.Sum(q => q.Imponibile)))];

    /// <summary>Sconto finale come differenza per aliquota: negativa se l'imponibile è sotto il lordo.</summary>
    public static IReadOnlyList<QuotaIva> Sconto(IEnumerable<QuotaIva> lordo, IEnumerable<QuotaIva> imponibile)
    {
        var l = Somma(lordo).ToDictionary(q => (q.Percentuale, q.Natura), q => q.Imponibile);
        return [.. Somma(imponibile).Select(q => q with { Imponibile = q.Imponibile - l.GetValueOrDefault((q.Percentuale, q.Natura)) })
            .Where(q => q.Imponibile != 0)];
    }
}

/// <summary>Imposta di bollo virtuale: 2 € sulle fatture con importi senza IVA oltre la soglia.</summary>
public static class BolloFattura
{
    public const decimal Soglia = 77.47m;

    /// <summary>
    /// Quote senza imposta soggette a bollo (nature N1-N5; da confermare col commercialista): propone il bollo se la
    /// loro somma supera la soglia.
    /// </summary>
    public static bool Suggerito(IEnumerable<RigaDaTotalizzare> righe)
        => righe.Where(r => r.Percentuale == 0 && r.Natura is { } n && !n.StartsWith("N6") && !n.StartsWith("N7"))
            .Sum(r => r.Importo) > Soglia;
}
