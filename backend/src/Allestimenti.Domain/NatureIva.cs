namespace Allestimenti.Domain;

/// <summary>Codici natura ammessi nella fattura elettronica (schema 1.2.x, specifiche 1.9/1.10).</summary>
public static class NatureIva
{
    public static readonly IReadOnlyList<string> Ammesse =
    [
        "N1", "N2.1", "N2.2", "N3.1", "N3.2", "N3.3", "N3.4", "N3.5", "N3.6", "N4", "N5",
        "N6.1", "N6.2", "N6.3", "N6.4", "N6.5", "N6.6", "N6.7", "N6.8", "N6.9", "N7",
    ];

    /// <summary>Senza sottocodice non sono più ammesse (controllo 00445).</summary>
    public static readonly IReadOnlyList<string> Generiche = ["N2", "N3", "N6"];

    public static bool Valida(string? natura) => natura is not null && Ammesse.Contains(natura);

    /// <summary>Il messaggio per una natura non ammessa; null se va bene.</summary>
    public static string? Errore(string? natura)
    {
        if (natura is null || Valida(natura)) return null;
        if (Generiche.Contains(natura))
            return $"La natura {natura} richiede il sottocodice: {string.Join(", ", Ammesse.Where(n => n.StartsWith(natura + ".")))}";
        return $"Natura non ammessa. Valori: {string.Join(", ", Ammesse)}";
    }
}
