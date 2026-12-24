namespace Allestimenti.Domain;

public static class CalcolatoreAcquisti
{
    public static decimal Importo(decimal quantita, decimal prezzoUnitario, decimal scontoPercento)
        => Math.Round(quantita * prezzoUnitario * (100 - scontoPercento) / 100, 2, MidpointRounding.AwayFromZero);

    /// <summary>Il prezzo unitario netto di sconto: il costo a cui la merce entra in magazzino.</summary>
    public static decimal CostoNetto(decimal prezzoUnitario, decimal scontoPercento)
        => Math.Round(prezzoUnitario * (100 - scontoPercento) / 100, 4, MidpointRounding.AwayFromZero);

    /// <summary>Quanto manca per coprire commesse aperte e scorta minima, tolto ciò che c'è e ciò che arriva.</summary>
    public static decimal DaOrdinare(decimal impegnato, decimal? scortaMinima, decimal giacenza, decimal inArrivo)
        => Math.Max(0, impegnato + (scortaMinima ?? 0) - giacenza - inArrivo);
}
