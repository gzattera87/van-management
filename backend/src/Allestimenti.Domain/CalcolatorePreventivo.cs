namespace Allestimenti.Domain;

/// <param name="Nota">Solo testo: non ha importo, IVA né costo.</param>
public record RigaDaCalcolare(decimal Quantita, decimal PrezzoUnitario, decimal ScontoPercento,
    decimal PercentualeIva, string? NaturaIva, decimal? CostoUnitario, bool Nota = false);

public record SezioneDaCalcolare(bool Facoltativa, bool Selezionata, IReadOnlyList<RigaDaCalcolare> Righe)
{
    /// <summary>Contano le non facoltative e le facoltative selezionate.</summary>
    public bool Conta => !Facoltativa || Selezionata;
}

/// <param name="Lordo">Somma degli importi di riga, prima dello sconto finale.</param>
public record RiepilogoIva(decimal Percentuale, string? Natura, decimal Lordo, decimal Imponibile, decimal Iva);

/// <param name="Importi">Importi di riga, per sezione e nell'ordine ricevuto, anche delle opzioni non scelte.</param>
/// <param name="ImportiSezioni">Somma delle righe di ogni sezione, prima dello sconto finale.</param>
/// <param name="CostoTotale">Somma dei costi noti: parziale se <paramref name="CostoParziale"/>.</param>
public record TotaliPreventivo(IReadOnlyList<IReadOnlyList<decimal>> Importi, IReadOnlyList<decimal> ImportiSezioni,
    IReadOnlyList<RiepilogoIva> Riepilogo, decimal Imponibile, decimal Iva, decimal Totale, decimal CostoTotale,
    bool CostoParziale)
{
    public decimal Margine => Imponibile - CostoTotale;
}

/// <summary>Formule del preventivo (design D2 di add-preventivi).</summary>
public static class CalcolatorePreventivo
{
    public static decimal Arrotonda(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    public static decimal ImportoRiga(decimal quantita, decimal prezzoUnitario, decimal scontoPercento)
        => Arrotonda(quantita * prezzoUnitario * (1 - scontoPercento / 100));

    public static TotaliPreventivo Calcola(IReadOnlyList<SezioneDaCalcolare> sezioni, decimal scontoFinale)
    {
        IReadOnlyList<IReadOnlyList<decimal>> importi =
        [
            .. sezioni.Select(s => (IReadOnlyList<decimal>)
                [.. s.Righe.Select(r => r.Nota ? 0m : ImportoRiga(r.Quantita, r.PrezzoUnitario, r.ScontoPercento))]),
        ];
        var contate = sezioni.Zip(importi).Where(x => x.First.Conta)
            .SelectMany(x => x.First.Righe.Zip(x.Second))
            .Where(x => !x.First.Nota)
            .ToList();

        IReadOnlyList<RiepilogoIva> riepilogo =
        [
            .. contate.GroupBy(x => (x.First.PercentualeIva, x.First.NaturaIva))
                .OrderByDescending(g => g.Key.PercentualeIva).ThenBy(g => g.Key.NaturaIva)
                .Select(g =>
                {
                    var lordo = g.Sum(x => x.Second);
                    var imponibile = Arrotonda(lordo * (1 - scontoFinale / 100));
                    return new RiepilogoIva(g.Key.PercentualeIva, g.Key.NaturaIva, lordo, imponibile,
                        Arrotonda(imponibile * g.Key.PercentualeIva / 100));
                }),
        ];
        var totaleImponibile = riepilogo.Sum(r => r.Imponibile);
        var iva = riepilogo.Sum(r => r.Iva);
        return new(importi, [.. importi.Select(i => i.Sum())], riepilogo, totaleImponibile, iva, totaleImponibile + iva,
            contate.Sum(x => Arrotonda(x.First.Quantita * (x.First.CostoUnitario ?? 0))),
            contate.Any(x => x.First.CostoUnitario is null));
    }
}
