namespace Allestimenti.Domain;

/// <summary>Costo medio ponderato (design D2). Null = costo sconosciuto.</summary>
public static class CostoMedio
{
    /// <summary>Carico o reso: con giacenza a zero o negativa il medio è il costo di ciò che entra.</summary>
    public static decimal? DopoEntrata(decimal giacenza, decimal? medio, decimal quantita, decimal? costo)
    {
        if (costo is not { } c) return medio;
        if (giacenza <= 0 || medio is not { } m) return Arrotonda(c);
        return Arrotonda((giacenza * m + quantita * c) / (giacenza + quantita));
    }

    /// <summary>
    /// Storno: stessa quantità e stesso costo del movimento annullato, di segno opposto. Il valore tolto o rimesso è
    /// quello di allora; se non resta giacenza, o il medio diventerebbe negativo, il medio non cambia.
    /// </summary>
    public static decimal? DopoStorno(decimal giacenza, decimal? medio, decimal quantita, decimal? costo)
    {
        if (costo is not { } c) return medio;
        if (quantita > 0) return DopoEntrata(giacenza, medio, quantita, c);
        if (giacenza <= 0 || medio is not { } m || giacenza + quantita <= 0) return medio;
        var nuovo = (giacenza * m + quantita * c) / (giacenza + quantita);
        return nuovo < 0 ? medio : Arrotonda(nuovo);
    }

    /// <summary>Media ponderata dei costi noti (per il reso: i prelievi della commessa); null se nessuno è noto.</summary>
    public static decimal? Media(IEnumerable<(decimal Quantita, decimal? Costo)> entrate)
    {
        decimal quantita = 0, valore = 0;
        foreach (var (q, costo) in entrate)
        {
            if (costo is not { } c) continue;
            quantita += Math.Abs(q);
            valore += Math.Abs(q) * c;
        }
        return quantita == 0 ? null : Arrotonda(valore / quantita);
    }

    public static decimal? Valore(decimal quantita, decimal? costo)
        => costo is { } c ? Math.Round(quantita * c, 2, MidpointRounding.AwayFromZero) : null;

    private static decimal Arrotonda(decimal v) => Math.Round(v, 4, MidpointRounding.AwayFromZero);
}
