using ClosedXML.Excel;
using Allestimenti.Api.Funzionalita.Importazioni;

namespace Allestimenti.Tests.Importazioni;

public class ModelloExcelTests
{
    private static XLWorkbook Apri(IModello m) => new(new MemoryStream(ModelloExcel.Genera(m)));

    private static List<string> Intestazioni(IXLWorksheet ws)
        => [.. ws.Row(1).CellsUsed().Select(c => c.GetString())];

    /// <summary>Valori della tendina sulla colonna con quell'intestazione (letti dal foglio Elenchi).</summary>
    private static (List<string> Valori, XLErrorStyle Stile) Tendina(XLWorkbook wb, IXLWorksheet ws, string intestazione)
    {
        var colonna = ws.Row(1).CellsUsed().Single(c => c.GetString() == intestazione).Address.ColumnNumber;
        var dv = ws.DataValidations.Single(v => v.Ranges.Any(r => r.Contains(ws.Cell(2, colonna))));
        Assert.Equal(XLAllowedValues.List, dv.AllowedValues);
        var riferimento = dv.Value.TrimStart('=').Replace("'", "");
        var valori = wb.Range(riferimento).Cells().Select(c => c.GetString()).ToList();
        return (valori, dv.ErrorStyle);
    }

    [Fact]
    public void Modello_unita_ha_foglio_dati_istruzioni_ed_elenchi_nascosto()
    {
        using var wb = Apri(new TracciatoUnitaMisura());
        Assert.Equal(["Unità di misura", "Istruzioni", "Elenchi"], wb.Worksheets.Select(w => w.Name));
        Assert.Equal(XLWorksheetVisibility.Hidden, wb.Worksheet("Elenchi").Visibility);
        var ws = wb.Worksheet("Unità di misura");
        Assert.Equal(["Sigla", "Descrizione", "Decimali"], Intestazioni(ws));
        Assert.Equal("@", ws.Cell(2, 1).Style.NumberFormat.Format);
        Assert.Contains("Unità di misura", wb.Worksheet("Istruzioni").Cell(1, 1).GetString());
        Assert.Equal("modello-unita-misura.xlsx", ModelloExcel.NomeFile(new TracciatoUnitaMisura()));
    }

    [Fact]
    public void Tendine_con_valori_fissi_e_solo_avviso()
    {
        using var dipendenti = Apri(new TracciatoDipendenti());
        var (ruoli, stile) = Tendina(dipendenti, dipendenti.Worksheet("Dipendenti"), "Ruolo");
        Assert.Equal(["Amministratore", "Operatore", "Ufficio"], ruoli);
        Assert.Equal(XLErrorStyle.Warning, stile);
        Assert.Equal(["Sì", "No"], Tendina(dipendenti, dipendenti.Worksheet("Dipendenti"), "Registra ore").Valori);
    }

    private sealed class ModelloConSuggerimenti : IModello
    {
        public string Nome => "prova";
        public string Foglio => "Prova";
        public IReadOnlyList<ColonnaModello> Colonne { get; } = [new("Unita", "Unità", Suggerimenti: ["pz", "sacco"])];
        public IReadOnlyList<string> Istruzioni { get; } = [];
    }

    [Fact]
    public void Colonna_di_testo_con_suggerimenti_ha_la_tendina_con_solo_avviso()
    {
        using var wb = Apri(new ModelloConSuggerimenti());
        var (valori, stile) = Tendina(wb, wb.Worksheet("Prova"), "Unità");
        Assert.Equal(["pz", "sacco"], valori);
        Assert.Equal(XLErrorStyle.Warning, stile);
    }
}
