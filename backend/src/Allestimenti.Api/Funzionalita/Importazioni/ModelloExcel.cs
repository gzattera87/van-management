using ClosedXML.Excel;

namespace Allestimenti.Api.Funzionalita.Importazioni;

/// <summary>Genera al volo il modello .xlsx di un'anagrafica: foglio dati, foglio "Istruzioni" e tendine.</summary>
public static class ModelloExcel
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string FoglioIstruzioni = "Istruzioni";
    public const string FoglioElenchi = "Elenchi";
    public const int RigheFormattate = 100;

    public static string NomeFile(IModello m) => $"modello-{m.Nome}.xlsx";

    public static byte[] Genera(IModello m)
    {
        using var cartella = new XLWorkbook();
        var dati = cartella.Worksheets.Add(m.Foglio);
        var istruzioni = cartella.Worksheets.Add(FoglioIstruzioni);
        var elenchi = cartella.Worksheets.Add(FoglioElenchi);

        var colonnaElenco = 0;
        for (var i = 0; i < m.Colonne.Count; i++)
        {
            var col = m.Colonne[i];
            var n = i + 1;
            dati.Cell(1, n).Value = col.Intestazione;
            dati.Column(n).Width = col.Larghezza;
            var corpo = dati.Range(2, n, RigheFormattate + 1, n);
            if (col.Formato is not null) corpo.Style.NumberFormat.Format = col.Formato;

            if ((col.Tipo == TipoColonna.Scelta ? col.Scelte : col.Suggerimenti) is { Count: > 0 } scelte)
            {
                colonnaElenco++;
                elenchi.Cell(1, colonnaElenco).Value = col.Intestazione;
                for (var s = 0; s < scelte.Count; s++) elenchi.Cell(s + 2, colonnaElenco).Value = scelte[s];
                var convalida = corpo.CreateDataValidation();
                convalida.List(elenchi.Range(2, colonnaElenco, scelte.Count + 1, colonnaElenco), true);
                // La tendina è solo una comodità: avvisa ma lascia scrivere, la validazione vera è del server.
                convalida.ErrorStyle = XLErrorStyle.Warning;
            }
        }
        var riga = 2;
        foreach (var valori in m.RigheIniziali)
        {
            for (var i = 0; i < valori.Length; i++)
            {
                if (valori[i] is not { } valore) continue;
                var cella = dati.Cell(riga, i + 1);
                if (m.Colonne[i].Formato is { } formato) cella.Style.NumberFormat.Format = formato;
                cella.Value = valore is decimal d ? d : valore.ToString();
            }
            riga++;
        }
        var intestazione = dati.Range(1, 1, 1, m.Colonne.Count);
        intestazione.Style.Font.Bold = true;
        intestazione.Style.Fill.BackgroundColor = XLColor.LightGray;
        dati.SheetView.FreezeRows(1);

        ScriviIstruzioni(istruzioni, m);
        elenchi.Hide();

        using var flusso = new MemoryStream();
        cartella.SaveAs(flusso);
        return flusso.ToArray();
    }

    private static void ScriviIstruzioni(IXLWorksheet foglio, IModello m)
    {
        var obbligatorie = string.Join(", ", m.Colonne.Where(c => c.Obbligatoria).Select(c => c.Intestazione));
        List<string> righe =
        [
            $"Come compilare il foglio «{m.Foglio}»",
            "",
            "• Una riga per ogni elemento; le righe completamente vuote sono ignorate.",
            $"• Colonne obbligatorie: {obbligatorie}. Le altre si possono lasciare vuote.",
            "• Numeri: se scritti come testo, con la virgola per i decimali (1.234,50).",
            "• Per i valori a scelta usa il menu a tendina; maiuscole e minuscole sono indifferenti.",
            .. m.Istruzioni.Select(i => "• " + i),
            "",
            $"Limiti: file .xlsx fino a 5 MB e {LettoreExcel.RigheMassime} righe.",
            "Non cambiare i nomi delle colonne nella prima riga: puoi però riordinarle.",
            "Gli elementi già presenti nell'azienda non vengono importati né modificati.",
        ];
        for (var i = 0; i < righe.Count; i++) foglio.Cell(i + 1, 1).Value = righe[i];
        foglio.Cell(1, 1).Style.Font.Bold = true;
        foglio.Column(1).Width = 110;
    }
}
