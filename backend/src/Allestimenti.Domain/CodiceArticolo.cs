using System.Globalization;
using System.Text.RegularExpressions;

namespace Allestimenti.Domain;

/// <summary>Codice articolo: prefisso della categoria + numero su 10 cifre (design D2).</summary>
public static partial class CodiceArticolo
{
    public const int LunghezzaPrefisso = 6;
    public const long MassimoNumero = 9_999_999_999;
    /// <summary>Espressione regolare del prefisso, usata anche nel vincolo del database.</summary>
    public const string Formato = "^[A-Z]{1,6}$";

    [GeneratedRegex(@"^[A-Z]{1,6}\z")]
    private static partial Regex Valido();

    /// <summary>Senza spazi esterni e maiuscolo: accenti, cifre e simboli restano e rendono il prefisso non valido.</summary>
    public static string Normalizza(string? prefisso) => (prefisso ?? "").Trim().ToUpperInvariant();

    /// <summary>Vero se il prefisso, già normalizzato, ha da 1 a 6 lettere dalla A alla Z.</summary>
    public static bool PrefissoValido(string prefisso) => Valido().IsMatch(prefisso);

    public static string Componi(string prefisso, long numero) => prefisso + numero.ToString("D10", CultureInfo.InvariantCulture);
}
