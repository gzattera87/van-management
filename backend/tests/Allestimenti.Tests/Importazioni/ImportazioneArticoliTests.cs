using System.Net;
using System.Net.Http.Json;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Api.Funzionalita.Importazioni;
using Allestimenti.Domain.Entita;
using Microsoft.EntityFrameworkCore;
using static Allestimenti.Tests.ArticoliDiProva;
using static Allestimenti.Tests.Importazioni.FileExcelDiProva;

namespace Allestimenti.Tests.Importazioni;

[Collection("pg")]
public class ImportazioneArticoliTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly string[] Colonne = ["Descrizione", "Categoria", "Unità di misura", "Prezzo di listino"];

    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _u = null!;
    private CategoriaArticoloDto _batt = null!;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _u = _d.UfficioA();
        _batt = await _u.CategoriaAsync(_d.AziendaA, "Batterie", "BATT");
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private Task<AnteprimaDto<DatiArticolo>> Anteprima(params object?[][] righe)
        => _u.LeggiAnteprimaAsync<DatiArticolo>(_d.AziendaA, "articoli", Crea(Colonne, righe, "Articoli"));

    private Task<List<string>> Codici() => _f.LeggiAsync(db => db.Articoli.IgnoreQueryFilters()
        .Where(x => x.AziendaId == _d.AziendaA).OrderBy(x => x.Id).Select(x => x.Codice + " " + x.Descrizione).ToListAsync());

    [Fact]
    public async Task Codici_assegnati_alla_conferma_nell_ordine_del_file_per_ogni_categoria()
    {
        await _u.CategoriaAsync(_d.AziendaA, "Cavi", "CAVI", _batt.Id);
        await _f.SeedAsync(db => db.CategorieArticolo.IgnoreQueryFilters().Where(x => x.Id == _batt.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UltimoNumero, 5L)));

        var a = await Anteprima(["Uno", "Batterie", "pz", 1], ["Cavo", "batterie/cavi", "PZ", 1],
            ["Due", "Batterie", "pz", 1], ["Tre", "Batterie", "pz", 1]);
        Assert.Equal(4, a.Valide);
        Assert.Empty(await Codici());

        // L'ordine è quello delle righe, non quello in cui il client manda gli elementi.
        var r = await _u.ConfermaAsync(_d.AziendaA, "articoli", a.Validi().AsEnumerable().Reverse());
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(["BATT0000000006 Uno", "CAVI0000000001 Cavo", "BATT0000000007 Due", "BATT0000000008 Tre"],
            await Codici());
    }

    [Fact]
    public async Task Categoria_mancante_o_vuota_e_unita_sconosciuta_sono_errori()
    {
        var a = await Anteprima(["Stufa", "Riscaldamento", "pz", 1], ["Ignoto", null, "pz", 1],
            ["Sacco", "Batterie", "bancale", 1]);

        Assert.Equal(3, a.Errori);
        Assert.Equal(["Riga 2: La categoria \"Riscaldamento\" non esiste: importa prima le categorie"], a.Elementi[0].Errori);
        Assert.Equal(["Riga 3: Categoria: obbligatoria"], a.Elementi[1].Errori);
        Assert.Equal(["Riga 4: Unità di misura sconosciuta"], a.Elementi[2].Errori);
        Assert.Single((await _u.GetFromJsonAsync<List<CategoriaArticoloDto>>(Gestione(_d.AziendaA, "categorie-articolo"), ArticoliDiProva.Json))!);
    }

    [Fact]
    public async Task Stesso_file_due_volte_e_descrizioni_ripetute_creano_sempre_articoli_nuovi()
    {
        object?[][] righe = [["DOCCINO ESTERNO", "Batterie", "pz", 1], ["Doccino esterno", "Batterie", "pz", 1]];
        for (var volta = 0; volta < 2; volta++)
        {
            var a = await Anteprima(righe);
            Assert.Equal((2, 0), (a.Valide, a.GiaPresenti));
            Assert.Equal(HttpStatusCode.OK, (await _u.ConfermaAsync(_d.AziendaA, "articoli", a.Validi())).StatusCode);
        }
        Assert.Equal(4, (await Codici()).Distinct().Count());
    }

    [Fact]
    public async Task Conferma_rifiutata_non_crea_nulla_e_non_consuma_numeri()
    {
        var a = await Anteprima(["Uno", "Batterie", "pz", 1]);
        var elementi = a.Validi();
        elementi.Add(elementi[0] with { Riga = 3, Categoria = "Sparita" });

        Assert.Equal(HttpStatusCode.BadRequest, (await _u.ConfermaAsync(_d.AziendaA, "articoli", elementi)).StatusCode);
        Assert.Empty(await Codici());
        var primo = await _f.ArticoloAsync(_u, _d.AziendaA, _batt.Id, "Dopo");
        Assert.Equal("BATT0000000001", primo.Codice);
    }

    [Fact]
    public async Task Il_modello_non_ha_la_colonna_Codice_e_quella_di_un_vecchio_file_e_ignorata()
    {
        var modello = await _u.GetAsync(Url(_d.AziendaA, "articoli", "modello"));
        Assert.Equal(HttpStatusCode.OK, modello.StatusCode);
        using var cartella = new ClosedXML.Excel.XLWorkbook(await modello.Content.ReadAsStreamAsync());
        var intestazioni = cartella.Worksheet("Articoli").Row(1).CellsUsed().Select(c => c.GetString()).ToList();
        Assert.Equal("Descrizione", intestazioni[0]);
        Assert.DoesNotContain("Codice", intestazioni);

        var a = await _u.LeggiAnteprimaAsync<DatiArticolo>(_d.AziendaA, "articoli",
            Crea(["Codice", .. Colonne], [["MIO", "Uno", "Batterie", "pz", 1]], "Articoli"));
        await _u.ConfermaAsync(_d.AziendaA, "articoli", a.Validi());
        Assert.Equal(["BATT0000000001 Uno"], await Codici());
    }
}
