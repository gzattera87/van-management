using ClosedXML.Excel;
using Allestimenti.Api.Funzionalita.Importazioni;

namespace Allestimenti.Tests.Importazioni;

public class LettoreExcelTests
{
    private static readonly ModelloDiProva Mezzi = new("Mezzi", new("Nome", "Nome", Obbligatoria: true), new("Targa", "Targa"),
        new("CostoKm", "Costo al km", Tipo: TipoColonna.Numero));
    private static readonly string[] IntestazioniMezzi = ["Nome", "Targa", "Costo al km"];

    private static List<RigaLetta> Leggi(IModello m, byte[] file) => LettoreExcel.Leggi(new MemoryStream(file), m);

    [Fact]
    public void Colonne_riordinate_lette_per_intestazione()
    {
        var file = FileExcelDiProva.Crea(["Costo al km", "  TARGA ", "Nome"], [[0.35, "ab 123 cd", "Furgone"]]);
        var riga = Assert.Single(Leggi(Mezzi, file));
        Assert.Equal("Furgone", riga.Testo("Nome"));
        Assert.Equal("ab 123 cd", riga.Testo("Targa"));
        Assert.Equal(0.35m, riga.Numero("CostoKm"));
        Assert.Equal(2, riga.Riga);
    }

    [Fact]
    public void Intestazione_obbligatoria_mancante()
    {
        var file = FileExcelDiProva.Crea(IntestazioniMezzi, [["Furgone", null, null]]);
        var ex = Assert.Throws<FileNonValidoException>(() => Leggi(new TracciatoDipendenti(), file));
        Assert.Contains("Colonne mancanti nella prima riga: Cognome, Email", ex.Message);
    }

    [Fact]
    public void Al_massimo_2000_righe_compilate()
    {
        var duemila = Enumerable.Range(1, 2000).Select(i => new object?[] { $"Mezzo {i}" }).ToList();
        Assert.Equal(2000, Leggi(Mezzi, FileExcelDiProva.Crea(IntestazioniMezzi, duemila)).Count);

        var file = FileExcelDiProva.Crea(IntestazioniMezzi, [.. duemila, ["Mezzo 2001"]]);
        var ex = Assert.Throws<FileNonValidoException>(() => Leggi(Mezzi, file));
        Assert.Contains("2000", ex.Message);
    }

    [Fact]
    public void Righe_vuote_ignorate_con_i_numeri_di_riga_del_file()
    {
        var file = FileExcelDiProva.Crea(IntestazioniMezzi, [["A"], [], ["B"], [null, null, null], ["C"]]);
        Assert.Equal([2, 4, 6], Leggi(Mezzi, file).Select(r => r.Riga));
    }

    [Theory]
    [InlineData("1.234,50", "1234.50")]
    [InlineData("1234.50", "1234.50")]
    [InlineData("12,345", "12.345")]
    [InlineData("1.234", "1234")]
    [InlineData("0.345", "0.345")]
    [InlineData("€ 12,00", "12.00")]
    [InlineData("-3,5", "-3.5")]
    public void Numeri_scritti_come_testo(string testo, string atteso)
        => Assert.Equal(decimal.Parse(atteso, System.Globalization.CultureInfo.InvariantCulture), LettoreExcel.InterpretaNumero(testo));

    [Fact]
    public void Numeri_da_cella_o_da_testo_e_testo_non_numerico_in_errore()
    {
        var file = FileExcelDiProva.Crea(IntestazioniMezzi, [["A", null, 1234.5], ["B", null, "1.234,50"], ["C", null, 12.34], ["D", null, "tanto"]]);
        var righe = Leggi(Mezzi, file);
        Assert.Equal(1234.5m, righe[0].Numero("CostoKm"));
        Assert.Equal(1234.50m, righe[1].Numero("CostoKm"));
        Assert.Equal(12.34m, righe[2].Numero("CostoKm"));
        Assert.Null(righe[3].Numero("CostoKm"));
        var motivo = Assert.Single(righe[3].Errori);
        Assert.Equal("CostoKm", motivo.Colonna);
        Assert.Contains("Costo al km", motivo.Testo);
    }

    [Fact]
    public void Cap_e_partita_iva_numerici_riprendono_gli_zeri_iniziali()
    {
        var clienti = new ModelloDiProva("Clienti", new("Nome", "Nome"), new("PartitaIva", "Partita IVA", Cifre: 11), new("Via", "Via"),
            new("Cap", "CAP", Cifre: 5), new("Comune", "Comune"), new("Provincia", "Provincia"));
        var file = FileExcelDiProva.Crea(["Nome", "Partita IVA", "Via", "CAP", "Comune", "Provincia"],
            [["Rossi", 1234567890d, "Via Roma 1", 1234, "Aosta", "AO"]]);
        var riga = Assert.Single(Leggi(clienti, file));
        Assert.Equal("01234", riga.Testo("Cap"));
        Assert.Equal("01234567890", riga.Testo("PartitaIva"));
    }

    [Fact]
    public void Scelte_senza_distinzione_di_maiuscole_e_valori_fuori_elenco()
    {
        var file = FileExcelDiProva.Crea(["Nome", "Cognome", "Email", "Ruolo", "Registra ore"],
            [["A", "B", "a@b.it", "  operatore ", "si"], ["C", "D", "c@d.it", "Capo", "NO"]]);
        var righe = Leggi(new TracciatoDipendenti(), file);
        Assert.Equal("Operatore", righe[0].Testo("Ruolo"));
        Assert.Equal("Sì", righe[0].Testo("RegistraOre"));
        Assert.Equal("No", righe[1].Testo("RegistraOre"));
        Assert.Equal("Ruolo non valido: Amministratore, Operatore o Ufficio", Assert.Single(righe[1].Errori).Testo);
    }

    [Fact]
    public void Cella_con_errore_di_excel()
    {
        var file = FileExcelDiProva.Crea(IntestazioniMezzi, [["A", XLError.DivisionByZero, null]]);
        var motivo = Assert.Single(Assert.Single(Leggi(Mezzi, file)).Errori);
        Assert.Contains("errore di Excel", motivo.Testo);
    }

    [Fact]
    public void Foglio_col_nome_dell_anagrafica_o_il_primo()
    {
        using var wb = new XLWorkbook();
        wb.Worksheets.Add("Altro").Cell(1, 1).Value = "niente";
        var ws = wb.Worksheets.Add("mezzi");
        ws.Cell(1, 1).Value = "Nome";
        ws.Cell(2, 1).Value = "Furgone";
        using var flusso = new MemoryStream();
        wb.SaveAs(flusso);
        Assert.Equal("Furgone", Assert.Single(Leggi(Mezzi, flusso.ToArray())).Testo("Nome"));

        // Senza un foglio "Mezzi" si legge il primo.
        Assert.Single(Leggi(Mezzi, FileExcelDiProva.Crea(IntestazioniMezzi, [["X"]], foglio: "Foglio1")));
    }

    [Fact]
    public void File_non_excel()
    {
        var ex = Assert.Throws<FileNonValidoException>(() => Leggi(Mezzi, "nome;targa\nFurgone;AB123CD"u8.ToArray()));
        Assert.Contains(".xlsx", ex.Message);
    }
}
