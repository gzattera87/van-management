using System.Net;
using System.Net.Http.Json;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Api.Funzionalita.Importazioni;
using Microsoft.EntityFrameworkCore;
using static Allestimenti.Tests.Importazioni.FileExcelDiProva;

namespace Allestimenti.Tests.Importazioni;

[Collection("pg")]
public class ImportazioneCategorieTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly string[] Colonne = ["Categoria"];

    [Fact]
    public async Task Modello_scaricabile_dall_Ufficio_con_la_colonna_Categoria()
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.UfficioA().GetAsync(Url(d.AziendaA, "categorie", "modello"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using var cartella = new ClosedXML.Excel.XLWorkbook(await r.Content.ReadAsStreamAsync());
        Assert.Equal("Categoria", cartella.Worksheet("Categorie").Cell(1, 1).GetString());
        Assert.NotNull(cartella.Worksheet("Istruzioni"));
    }

    [Fact]
    public async Task Superiore_mancante_segnalata_in_anteprima_e_creata_prima_dei_figli_in_coda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var ufficio = d.UfficioA();
        await ufficio.PostAsJsonAsync($"/api/v1/aziende/{d.AziendaA}/gestione/categorie-articolo", new { nome = "Esistente" });

        var a = await ufficio.LeggiAnteprimaAsync<DatiCategoria>(d.AziendaA, "categorie", Crea(Colonne,
            [["Rivestimenti / Pannelli"], ["Rivestimenti / Colle"], ["esistente"], ["Esistente / Nuova"]]));

        Assert.Equal([StatoElemento.Valido, StatoElemento.Valido, StatoElemento.GiaPresente, StatoElemento.Valido],
            a.Elementi.Select(e => e.Stato));
        Assert.Equal("La categoria superiore \"Rivestimenti\" verrà creata", a.Elementi[0].Avviso);
        Assert.Null(a.Elementi[3].Avviso);
        Assert.False(await _f.LeggiAsync(db => db.CategorieArticolo.IgnoreQueryFilters().AnyAsync(x => x.Nome == "Rivestimenti")));

        var r = await ufficio.ConfermaAsync(d.AziendaA, "categorie", a.Validi());
        Assert.Equal(3, (await r.Content.ReadFromJsonAsync<EsitoImportazioneDto>())!.Creati);

        var tutte = await _f.LeggiAsync(db => db.CategorieArticolo.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA).OrderBy(x => x.Ordine).ToListAsync());
        Assert.Equal(["Esistente", "Rivestimenti", "Pannelli", "Colle", "Nuova"], tutte.Select(x => x.Nome));
        var rivestimenti = tutte.Single(x => x.Nome == "Rivestimenti");
        Assert.Null(rivestimenti.CategoriaPadreId);
        Assert.All(tutte.Where(x => x.Nome is "Pannelli" or "Colle"), x => Assert.Equal(rivestimenti.Id, x.CategoriaPadreId));
        Assert.Equal(tutte.Select(x => x.Ordine).Order(), tutte.Select(x => x.Ordine));
        Assert.Equal(tutte.Count, tutte.Select(x => x.Ordine).Distinct().Count());
    }

    [Fact]
    public async Task Piu_di_due_livelli_o_livello_vuoto_sono_errori_con_numero_di_riga()
    {
        var d = await _f.CreaDueAziendeAsync();
        var a = await d.UfficioA().LeggiAnteprimaAsync<DatiCategoria>(d.AziendaA, "categorie",
            Crea(Colonne, [["A / B / C"], ["A / "], ["Ok"]]));

        Assert.Equal([StatoElemento.Errore, StatoElemento.Errore, StatoElemento.Valido], a.Elementi.Select(e => e.Stato));
        Assert.StartsWith("Riga 2: Categoria: al massimo due livelli", a.Elementi[0].Errori.Single());
        Assert.StartsWith("Riga 3:", a.Elementi[1].Errori.Single());
    }

    [Fact]
    public async Task Conferma_con_percorso_non_valido_400_e_niente_salvato()
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.UfficioA().ConfermaAsync(d.AziendaA, "categorie", [new DatiCategoria(2, "A / B / C")]);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.False(await _f.LeggiAsync(db => db.CategorieArticolo.IgnoreQueryFilters().AnyAsync(x => x.Nome == "A")));
    }

    [Fact]
    public async Task Operatore_403()
    {
        var d = await _f.CreaDueAziendeAsync();
        var op = d.OperatoreA();
        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync(Url(d.AziendaA, "categorie", "modello"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.AnteprimaAsync(d.AziendaA, "categorie", Crea(Colonne, [["A"]]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.ConfermaAsync(d.AziendaA, "categorie", [new DatiCategoria(2, "A")])).StatusCode);
    }
}

[Collection("pg")]
public class ImportazioneTipiLavorazioneTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly string[] Colonne = ["Nome", "Tariffa oraria", "Costo orario standard", "Aliquota IVA"];

    [Fact]
    public async Task Aliquota_vuota_usa_la_predefinita_e_il_tipo_va_in_coda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiTipoLavorazione>(d.AziendaA, "tipi-lavorazione", Crea(Colonne,
            [["Tappezzeria", 45m, 20m, null], ["Vetroresina", 50m, 25m, "10"]]));
        Assert.Equal([StatoElemento.Valido, StatoElemento.Valido], a.Elementi.Select(e => e.Stato));

        var r = await admin.ConfermaAsync(d.AziendaA, "tipi-lavorazione", a.Validi());
        Assert.Equal(2, (await r.Content.ReadFromJsonAsync<EsitoImportazioneDto>())!.Creati);

        var (tipi, aliquote) = await _f.LeggiAsync(async db => (
            await db.TipiLavorazione.IgnoreQueryFilters().Where(x => x.AziendaId == d.AziendaA).OrderBy(x => x.Ordine).ToListAsync(),
            await db.AliquoteIva.IgnoreQueryFilters().Where(x => x.AziendaId == d.AziendaA).ToListAsync()));
        var tappezzeria = tipi.Single(x => x.Nome == "Tappezzeria");
        var vetroresina = tipi.Single(x => x.Nome == "Vetroresina");
        Assert.Equal(aliquote.Single(x => x.Predefinita).Id, tappezzeria.AliquotaIvaId);
        Assert.Equal(aliquote.Single(x => x.Codice == "10").Id, vetroresina.AliquotaIvaId);
        Assert.Equal((45m, 20m), (tappezzeria.TariffaOraria, tappezzeria.CostoOrarioStandard));
        Assert.Equal(["Tappezzeria", "Vetroresina"], tipi.TakeLast(2).Select(x => x.Nome));
        Assert.True(tappezzeria.Ordine < vetroresina.Ordine);
    }

    [Fact]
    public async Task Codice_sconosciuto_tariffa_mancante_e_duplicato_per_nome()
    {
        var d = await _f.CreaDueAziendeAsync();
        var a = await d.AdminA().LeggiAnteprimaAsync<DatiTipoLavorazione>(d.AziendaA, "tipi-lavorazione", Crea(Colonne,
            [["Uno", 40m, 20m, "XX"], ["Due", null, 20m, null], ["falegnameria", 40m, 20m, null], ["Tre", 40m, 20m, null],
                ["TRE", 40m, 20m, null]]));

        Assert.Equal([StatoElemento.Errore, StatoElemento.Errore, StatoElemento.GiaPresente, StatoElemento.Valido,
            StatoElemento.Errore], a.Elementi.Select(e => e.Stato));
        Assert.Contains("Riga 2: Aliquota IVA sconosciuta", a.Elementi[0].Errori);
        Assert.Contains(a.Elementi[1].Errori, e => e.StartsWith("Riga 3:") && e.Contains("tariffa", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(["Riga 6: Ripetuto alla riga 5"], a.Elementi[4].Errori);
    }

    [Fact]
    public async Task Ufficio_403_su_modello_anteprima_e_conferma()
    {
        var d = await _f.CreaDueAziendeAsync();
        var ufficio = d.UfficioA();
        Assert.Equal(HttpStatusCode.Forbidden, (await ufficio.GetAsync(Url(d.AziendaA, "tipi-lavorazione", "modello"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await ufficio.AnteprimaAsync(d.AziendaA, "tipi-lavorazione", Crea(Colonne, [["Uno", 1m, 1m, null]]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await ufficio.ConfermaAsync(d.AziendaA, "tipi-lavorazione", [new DatiTipoLavorazione(2, "Uno", 1m, 1m, null)])).StatusCode);
    }
}

[Collection("pg")]
public class ImportazioneAliquoteIvaTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly string[] Colonne = ["Codice", "Descrizione", "Percentuale", "Natura", "Riferimento normativo"];

    [Fact]
    public async Task Importazione_valida_crea_aliquote_attive_mai_predefinite()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiAliquotaIva>(d.AziendaA, "aliquote-iva", Crea(Colonne,
            [["5", "IVA 5%", 5m, null, null], ["N4", "Esente", 0m, "N4", "Art. 10"], ["N3", "Non imp.", 0m, "n3.2", "Art. 8"]]));
        Assert.Equal([StatoElemento.Valido, StatoElemento.Valido, StatoElemento.Valido], a.Elementi.Select(e => e.Stato));

        var r = await admin.ConfermaAsync(d.AziendaA, "aliquote-iva", a.Validi());
        Assert.Equal(3, (await r.Content.ReadFromJsonAsync<EsitoImportazioneDto>())!.Creati);

        var aliquote = await _f.LeggiAsync(db => db.AliquoteIva.IgnoreQueryFilters().Where(x => x.AziendaId == d.AziendaA).ToListAsync());
        var nuove = aliquote.Where(x => x.Codice is "5" or "N4" or "N3").ToList();
        Assert.Equal(3, nuove.Count);
        Assert.All(nuove, x => { Assert.True(x.Attivo); Assert.False(x.Predefinita); });
        Assert.Equal("N3.2", nuove.Single(x => x.Codice == "N3").Natura);
        Assert.Single(aliquote, x => x.Predefinita);
    }

    [Fact]
    public async Task Zero_senza_natura_natura_con_percentuale_e_codice_duplicato()
    {
        var d = await _f.CreaDueAziendeAsync();
        var a = await d.AdminA().LeggiAnteprimaAsync<DatiAliquotaIva>(d.AziendaA, "aliquote-iva", Crea(Colonne,
            [["Z", "Zero", 0m, null, "Art. 1"], ["Y", "Con natura", 4m, "N4", null], ["22", "Già", 22m, null, null],
                ["W", "Uno", 3m, null, null], ["w", "Due", 3m, null, null]]));

        Assert.Equal([StatoElemento.Errore, StatoElemento.Errore, StatoElemento.GiaPresente, StatoElemento.Valido,
            StatoElemento.Errore], a.Elementi.Select(e => e.Stato));
        Assert.Contains(a.Elementi[0].Errori, e => e.StartsWith("Riga 2:") && e.Contains("natura", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(a.Elementi[1].Errori, e => e.StartsWith("Riga 3:") && e.Contains("natura", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(["Riga 6: Ripetuto alla riga 5"], a.Elementi[4].Errori);
    }

    [Fact]
    public async Task Ufficio_403_su_modello_anteprima_e_conferma()
    {
        var d = await _f.CreaDueAziendeAsync();
        var ufficio = d.UfficioA();
        Assert.Equal(HttpStatusCode.Forbidden, (await ufficio.GetAsync(Url(d.AziendaA, "aliquote-iva", "modello"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await ufficio.AnteprimaAsync(d.AziendaA, "aliquote-iva", Crea(Colonne, [["5", "x", 5m, null, null]]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await ufficio.ConfermaAsync(d.AziendaA, "aliquote-iva", [new DatiAliquotaIva(2, "5", "x", 5m, null, null)])).StatusCode);
    }
}
