namespace Allestimenti.Domain;

/// <summary>Controlli su partita IVA e codice fiscale italiani (recuperati da green-sheets).</summary>
public static class CodiciFiscali
{
    /// <summary>Partita IVA: 11 cifre con carattere di controllo (algoritmo di Luhn).</summary>
    public static bool PartitaIvaValida(string? s)
    {
        if (s is not { Length: 11 } || !s.All(char.IsAsciiDigit)) return false;
        var somma = 0;
        for (var i = 0; i < 10; i++)
        {
            var d = s[i] - '0';
            if (i % 2 == 1) { d *= 2; if (d > 9) d -= 9; }
            somma += d;
        }
        return (10 - somma % 10) % 10 == s[10] - '0';
    }

    // Valori dei caratteri in posizione dispari (1ª, 3ª...) per il controllo del codice fiscale: 0–9 come A–J.
    private static readonly int[] Dispari =
        [1, 0, 5, 7, 9, 13, 15, 17, 19, 21, 2, 4, 18, 20, 11, 3, 6, 8, 12, 14, 16, 10, 22, 25, 24, 23];

    /// <summary>Codice fiscale di persona (16 caratteri con controllo) o di soggetto diverso (11 cifre, come la P.IVA).</summary>
    public static bool CodiceFiscaleValido(string? s)
    {
        if (s is null) return false;
        s = s.ToUpperInvariant();
        if (s.Length == 11) return PartitaIvaValida(s);
        if (s.Length != 16 || !s.All(c => char.IsAsciiDigit(c) || c is >= 'A' and <= 'Z')) return false;
        var somma = 0;
        for (var i = 0; i < 15; i++)
        {
            var v = char.IsAsciiDigit(s[i]) ? s[i] - '0' : s[i] - 'A';
            somma += i % 2 == 0 ? Dispari[v] : v;
        }
        return s[15] == (char)('A' + somma % 26);
    }
}
