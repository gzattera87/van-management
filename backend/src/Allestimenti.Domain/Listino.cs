namespace Allestimenti.Domain;

/// <summary>Formule del listino (design D2).</summary>
public static class Listino
{
    public static readonly decimal[] PassiAmmessi = [0.01m, 0.10m, 0.50m, 1.00m];

    /// <summary>Margine % sul prezzo; null se il prezzo è 0 o il costo è sconosciuto.</summary>
    public static decimal? Margine(decimal prezzo, decimal? costo)
        => prezzo == 0 || costo is null
            ? null
            : Math.Round((prezzo - costo.Value) / prezzo * 100, 2, MidpointRounding.AwayFromZero);

    /// <summary>Prezzo variato di <paramref name="percentuale"/> e arrotondato al multiplo di <paramref name="passo"/>.</summary>
    public static decimal NuovoPrezzo(decimal prezzo, decimal percentuale, decimal passo)
        => Math.Round(prezzo * (1 + percentuale / 100) / passo, 0, MidpointRounding.AwayFromZero) * passo;
}
