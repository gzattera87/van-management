namespace Allestimenti.Domain.Calendario;

/// <summary>
/// Festività nazionali italiane (calcolo locale, Pasqua compresa). Il santo patrono non è incluso: l'anomalia del giorno
/// senza ore si ignora a mano.
/// </summary>
public static class FestivitaItaliane
{
    public static bool EFestivo(DateOnly d) => Di(d.Year).Contains(d);

    public static bool ELavorativo(DateOnly d) => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !EFestivo(d);

    public static HashSet<DateOnly> Di(int anno) =>
    [
        new(anno, 1, 1), new(anno, 1, 6), Pasqua(anno), Pasqua(anno).AddDays(1), new(anno, 4, 25), new(anno, 5, 1),
        new(anno, 6, 2), new(anno, 8, 15), new(anno, 11, 1), new(anno, 12, 8), new(anno, 12, 25), new(anno, 12, 26),
    ];

    /// <summary>Domenica di Pasqua (algoritmo di Meeus/Jones/Butcher, calendario gregoriano).</summary>
    public static DateOnly Pasqua(int anno)
    {
        int a = anno % 19, b = anno / 100, c = anno % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
        int h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7;
        int m = (a + 11 * h + 22 * l) / 451;
        int mese = (h + l - 7 * m + 114) / 31, giorno = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(anno, mese, giorno);
    }
}
