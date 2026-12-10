using ClosedXML.Excel;
using Rapportini.Api.Funzionalita.Importazioni;

namespace Rapportini.Tests.Importazioni;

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
    public void Modello_mezzi_ha_foglio_dati_istruzioni_ed_elenchi_nascosto()
    {
        using var wb = Apri(new TracciatoMezzi());
        Assert.Equal(["Mezzi", "Istruzioni", "Elenchi"], wb.Worksheets.Select(w => w.Name));
        Assert.Equal(XLWorksheetVisibility.Hidden, wb.Worksheet("Elenchi").Visibility);
        Assert.Equal(["Nome", "Targa", "Costo al km"], Intestazioni(wb.Worksheet("Mezzi")));
        Assert.Contains("Mezzi", wb.Worksheet("Istruzioni").Cell(1, 1).GetString());
        Assert.Equal("modello-mezzi.xlsx", ModelloExcel.NomeFile(new TracciatoMezzi()));
    }

    [Fact]
    public void Modello_clienti_ha_tutte_le_colonne_e_cap_partita_iva_come_testo()
    {
        using var wb = Apri(new TracciatoClienti());
        var ws = wb.Worksheet("Clienti");
        Assert.Equal(["Nome", "Tipo", "Partita IVA", "Codice fiscale", "Codice SDI", "PEC", "Email", "Telefono",
            "Addebita trasferta", "Note", "Etichetta indirizzo", "Via", "CAP", "Comune", "Provincia", "Note accesso"], Intestazioni(ws));
        Assert.Equal("@", ws.Cell(2, 3).Style.NumberFormat.Format);
        Assert.Equal("@", ws.Cell(50, 13).Style.NumberFormat.Format);
    }

    [Fact]
    public void Tendine_con_valori_fissi_e_solo_avviso()
    {
        using var clienti = Apri(new TracciatoClienti());
        var (tipi, stile) = Tendina(clienti, clienti.Worksheet("Clienti"), "Tipo");
        Assert.Equal(["Privato", "Azienda", "Condominio", "Ente"], tipi);
        Assert.Equal(XLErrorStyle.Warning, stile);
        Assert.Equal(["Sì", "No"], Tendina(clienti, clienti.Worksheet("Clienti"), "Addebita trasferta").Valori);

        using var dipendenti = Apri(new TracciatoDipendenti());
        Assert.Equal(["Amministratore", "Operatore"], Tendina(dipendenti, dipendenti.Worksheet("Dipendenti"), "Ruolo").Valori);
        Assert.Equal(["Sì", "No"], Tendina(dipendenti, dipendenti.Worksheet("Dipendenti"), "Registra ore").Valori);

        using var attrezzature = Apri(new TracciatoAttrezzature());
        Assert.Equal(["Orario", "Unitario"], Tendina(attrezzature, attrezzature.Worksheet("Attrezzature"), "Tipo costo").Valori);
    }

    [Fact]
    public void Formati_valuta()
    {
        using var mezzi = Apri(new TracciatoMezzi());
        Assert.Equal("#,##0.000", mezzi.Worksheet("Mezzi").Cell(2, 3).Style.NumberFormat.Format);
        using var tipi = Apri(new TracciatoTipiAttivita());
        Assert.Equal("#,##0.00", tipi.Worksheet("Tipi di attività").Cell(2, 2).Style.NumberFormat.Format);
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
