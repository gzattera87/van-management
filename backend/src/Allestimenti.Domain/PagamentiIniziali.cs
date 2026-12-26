namespace Allestimenti.Domain;

/// <summary>Condizioni e modalità di ogni azienda. La migration "CondizioniPagamento" le inserisce per quelle esistenti.</summary>
public static class PagamentiIniziali
{
    public const string CondizionePredefinita = "30 giorni";

    public static readonly IReadOnlyList<(string Nome, RataPagamento[] Rate)> Condizioni =
    [
        ("Rimessa diretta", [new(100, 0)]),
        (CondizionePredefinita, [new(100, 30)]),
        ("60 giorni", [new(100, 60)]),
        ("30 giorni fine mese", [new(100, 30, true)]),
        ("60 giorni fine mese", [new(100, 60, true)]),
        ("30/60 fine mese", [new(50, 30, true), new(50, 60, true)]),
        ("30/60/90 fine mese", [new(33.33m, 30, true), new(33.33m, 60, true), new(33.34m, 90, true)]),
    ];

    /// <summary>La prima è la predefinita.</summary>
    public static readonly IReadOnlyList<(string Nome, string Codice)> Modalita =
    [
        ("Bonifico", "MP05"), ("Contanti", "MP01"), ("Carta di pagamento", "MP08"), ("Ri.Ba.", "MP12"), ("Assegno", "MP02"),
    ];
}
