using System.Globalization;
using System.Text;
using ClosedXML.Excel;

namespace Allestimenti.Api.Funzionalita.Importazioni;

/// <summary>
/// Legge il foglio dati di un modello compilato: colonne riconosciute per intestazione (in qualsiasi ordine), un valore
/// per colonna e i motivi delle celle non interpretabili. Non conserva nulla: lavora sullo stream in memoria.
/// </summary>
public static class LettoreExcel
{
    public const long DimensioneMassima = 5 * 1024 * 1024;
    public const int RigheMassime = 2000;

    public static List<RigaLetta> Leggi(Stream contenuto, IModello m)
    {
        if (contenuto.CanSeek && contenuto.Length > DimensioneMassima)
            throw new FileNonValidoException("Il file supera 5 MB.");

        XLWorkbook cartella;
        try
        {
            cartella = new XLWorkbook(contenuto);
        }
        catch (Exception)
        {
            throw new FileNonValidoException("Il file non è un documento Excel (.xlsx) valido.");
        }

        using (cartella)
        {
            var foglio = cartella.Worksheets.FirstOrDefault(f => string.Equals(f.Name, m.Foglio, StringComparison.OrdinalIgnoreCase))
                ?? cartella.Worksheets.FirstOrDefault()
                ?? throw new FileNonValidoException("Il file non contiene fogli.");

            var colonne = TrovaColonne(foglio, m);
            var ultima = foglio.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() ?? 1;
            var righe = new List<RigaLetta>();
            for (var numero = 2; numero <= ultima; numero++)
            {
                if (colonne.All(c => foglio.Cell(numero, c.Indice).IsEmpty(XLCellsUsedOptions.Contents))) continue;
                if (righe.Count == RigheMassime)
                    throw new FileNonValidoException($"Il file ha più di {RigheMassime} righe compilate: dividilo in più file.");
                righe.Add(LeggiRiga(foglio, numero, colonne));
            }
            return righe;
        }
    }

    private sealed record Posizione(ColonnaModello Colonna, int Indice);

    private static List<Posizione> TrovaColonne(IXLWorksheet foglio, IModello m)
    {
        var perNome = m.Colonne.ToDictionary(c => Normalizza(c.Intestazione));
        var trovate = new Dictionary<string, Posizione>();
        var ultima = foglio.Row(1).LastCellUsed(XLCellsUsedOptions.Contents)?.Address.ColumnNumber ?? 0;
        for (var c = 1; c <= ultima; c++)
            if (perNome.TryGetValue(Normalizza(foglio.Cell(1, c).GetFormattedString()), out var col))
                trovate.TryAdd(col.Chiave, new Posizione(col, c));

        var mancanti = m.Colonne.Where(c => c.Obbligatoria && !trovate.ContainsKey(c.Chiave)).Select(c => c.Intestazione).ToList();
        if (mancanti.Count > 0)
            throw new FileNonValidoException(
                $"Colonne mancanti nella prima riga: {string.Join(", ", mancanti)}. Usa il modello scaricato dall'app.");
        return [.. trovate.Values];
    }

    /// <summary>Trim, minuscole, senza accenti, spazi singoli e senza l'asterisco finale ("Unità di misura *").</summary>
    public static string Normalizza(string testo)
    {
        var sb = new StringBuilder();
        foreach (var ch in testo.Trim().TrimEnd('*').Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return string.Join(' ', sb.ToString().Normalize(NormalizationForm.FormC)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static RigaLetta LeggiRiga(IXLWorksheet foglio, int numero, List<Posizione> colonne)
    {
        var valori = new Dictionary<string, object?>();
        var errori = new List<Motivo>();
        foreach (var (col, indice) in colonne)
        {
            var cella = foglio.Cell(numero, indice);
            if (cella.IsEmpty(XLCellsUsedOptions.Contents)) continue;
            var valore = cella.Value;
            if (valore.IsError)
            {
                errori.Add(new Motivo(numero, col.Chiave, $"{col.Intestazione}: la cella contiene un errore di Excel"));
                continue;
            }
            valori[col.Chiave] = col.Tipo switch
            {
                TipoColonna.Numero => Numero(cella, col, numero, errori),
                TipoColonna.Scelta => Scelta(cella, col, numero, errori),
                _ => Testo(cella, col),
            };
        }
        return new RigaLetta(numero, valori, errori);
    }

    private static string? Testo(IXLCell cella, ColonnaModello col)
    {
        var v = cella.Value;
        string testo;
        if (v.IsNumber)
        {
            var n = v.GetNumber();
            // Excel trasforma CAP e partite IVA in numeri e perde gli zeri iniziali: si ripristinano.
            testo = n == Math.Floor(n) && Math.Abs(n) < 1e15
                ? ((long)n).ToString(CultureInfo.InvariantCulture)
                : n.ToString("R", CultureInfo.InvariantCulture);
            if (col.Cifre is { } cifre && n >= 0 && n == Math.Floor(n)) testo = testo.PadLeft(cifre, '0');
        }
        else testo = cella.GetFormattedString();
        testo = testo.Trim();
        return testo.Length == 0 ? null : testo;
    }

    private static decimal? Numero(IXLCell cella, ColonnaModello col, int numero, List<Motivo> errori)
    {
        var v = cella.Value;
        // Passando dal testo "R" si evita il rumore binario del double (12,34 → 12,3399999…).
        if (v.IsNumber)
            return decimal.Parse(v.GetNumber().ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float,
                CultureInfo.InvariantCulture);
        if (v.IsText)
        {
            if (string.IsNullOrWhiteSpace(v.GetText())) return null;
            if (InterpretaNumero(v.GetText()) is { } n) return n;
        }
        errori.Add(new Motivo(numero, col.Chiave, $"{col.Intestazione}: non è un numero valido (es. 1.234,50)"));
        return null;
    }

    private static string? Scelta(IXLCell cella, ColonnaModello col, int numero, List<Motivo> errori)
    {
        var testo = cella.GetFormattedString().Trim();
        if (testo.Length == 0) return null;
        var scelte = col.Scelte ?? [];
        var chiave = Normalizza(testo);
        if (scelte.FirstOrDefault(s => Normalizza(s) == chiave) is { } trovata) return trovata;
        errori.Add(new Motivo(numero, col.Chiave, $"{col.Intestazione} non valido: {ElencoScelte(scelte)}"));
        return null;
    }

    /// <summary>"A, B o C".</summary>
    public static string ElencoScelte(IReadOnlyList<string> scelte)
        => scelte.Count <= 1 ? string.Join("", scelte) : $"{string.Join(", ", scelte.Take(scelte.Count - 1))} o {scelte[^1]}";

    /// <summary>
    /// Testo con "," decimale e "." delle migliaia. Con soli punti: più punti = migliaia; un punto seguito da 3 cifre è
    /// delle migliaia (1.234), salvo con parte intera 0 (0.345); altrimenti è il decimale (1234.50).
    /// </summary>
    public static decimal? InterpretaNumero(string testo)
    {
        var t = testo.Replace("€", "").Replace(" ", "").Replace(" ", "").Trim();
        if (t.Length == 0) return null;

        if (t.Contains(','))
        {
            if (t.Count(c => c == ',') > 1) return null;
            t = t.Replace(".", "").Replace(',', '.');
        }
        else if (t.Count(c => c == '.') > 1) t = t.Replace(".", "");
        else if (t.IndexOf('.') is var p and > 0 && t.Length - p - 1 == 3 && t[..p].TrimStart('-', '+') is not ("0" or ""))
            t = t.Replace(".", "");

        return decimal.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var n) ? n : null;
    }
}
