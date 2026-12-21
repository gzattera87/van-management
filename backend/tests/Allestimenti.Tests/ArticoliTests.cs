using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Api.Funzionalita.Importazioni;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Tests.Importazioni;

namespace Allestimenti.Tests;

[Collection("pg")]
public class ArticoliTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string Gestione(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/gestione/{percorso}";
    private static string Admin(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/admin/{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private static object Corpo(string codice, int unita, decimal prezzo = 10m, decimal? costo = null,
        string tipo = "Materiale", int? categoria = null, int? aliquota = null, bool magazzino = false) => new
    {
        codice, descrizione = "Articolo " + codice, tipo, unitaMisuraId = unita, prezzoListino = prezzo, costo,
        categoriaId = categoria, aliquotaIvaId = aliquota, gestitoAMagazzino = magazzino,
    };

    private async Task<ArticoloDto> CreaAsync(HttpClient c, int azienda, string codice, decimal prezzo = 10m,
        decimal? costo = null, int? categoria = null)
    {
        var r = await c.PostAsJsonAsync(Gestione(azienda, "articoli"),
            Corpo(codice, await _f.UnitaIdAsync(azienda, "pz"), prezzo, costo, categoria: categoria));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await Leggi<ArticoloDto>(r);
    }

    private static async Task<CategoriaArticoloDto> CategoriaAsync(HttpClient c, int azienda, string nome, int? padre = null)
    {
        var r = await c.PostAsJsonAsync(Gestione(azienda, "categorie-articolo"), new { nome, categoriaPadreId = padre });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await Leggi<CategoriaArticoloDto>(r);
    }

    private static async Task<List<ArticoloDto>> Elenco(HttpClient c, int azienda, string query = "")
        => (await c.GetFromJsonAsync<PaginaDto<ArticoloDto>>(Gestione(azienda, "articoli" + query), Json))!.Elementi;

    private static async Task<List<AliquotaIvaDto>> Aliquote(HttpClient c, int azienda)
        => (await c.GetFromJsonAsync<PaginaDto<AliquotaIvaDto>>(Gestione(azienda, "aliquote-iva?ordina=-percentuale"), Json))!
            .Elementi;

    [Fact]
    public async Task Nuovo_materiale_con_margine_e_aliquota_predefinita()
    {
        var d = await _f.CreaDueAziendeAsync();
        var ufficio = d.UfficioA();

        var a = await CreaAsync(ufficio, d.AziendaA, "BAT-LI-100", 890m, 610m);

        Assert.Equal((31.46m, true, "pz"), (a.Margine, a.Attivo, a.Unita));
        Assert.Equal((await Aliquote(ufficio, d.AziendaA)).Single(x => x.Predefinita).Id, a.AliquotaIvaId);
    }

    [Theory]
    [InlineData(10, null, null)]
    [InlineData(0, 5, null)]
    [InlineData(10, 0, 100.0)]
    [InlineData(10, 15, -50.0)]
    public async Task Margine_assente_o_negativo(double prezzo, int? costo, double? atteso)
    {
        var d = await _f.CreaDueAziendeAsync();
        var a = await CreaAsync(d.AdminA(), d.AziendaA, "M", (decimal)prezzo, costo);
        Assert.Equal((decimal?)atteso, a.Margine);
    }

    [Fact]
    public async Task Codice_duplicato_409_anche_se_disattivato_e_libero_in_un_altra_azienda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var a = await CreaAsync(admin, d.AziendaA, "ABC");
        var pz = await _f.UnitaIdAsync(d.AziendaA, "pz");

        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(Gestione(d.AziendaA, "articoli"), Corpo(" abc ", pz))).StatusCode);

        await _f.SeedAsync(db => db.Articoli.IgnoreQueryFilters().Where(x => x.Id == a.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Attivo, false)));
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(Gestione(d.AziendaA, "articoli"), Corpo("ABC", pz))).StatusCode);

        await CreaAsync(d.AdminB(), d.AziendaB, "ABC");
    }

    [Theory]
    [InlineData("Servizio", true)]
    [InlineData("Assieme", true)]
    [InlineData("Materiale", false)]
    public async Task Magazzino_solo_per_i_materiali(string tipo, bool rifiutato)
    {
        var d = await _f.CreaDueAziendeAsync();
        var pz = await _f.UnitaIdAsync(d.AziendaA, "pz");
        var r = await d.AdminA().PostAsJsonAsync(Gestione(d.AziendaA, "articoli"),
            Corpo("S", pz, tipo: tipo, magazzino: true));
        Assert.Equal(rifiutato ? HttpStatusCode.BadRequest : HttpStatusCode.Created, r.StatusCode);
    }

    [Fact]
    public async Task Riferimenti_di_un_altra_azienda_400_e_articolo_di_un_altra_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var categoriaB = await CategoriaAsync(d.AdminB(), d.AziendaB, "Di B");
        var aliquotaB = (await Aliquote(d.AdminB(), d.AziendaB))[0].Id;
        var diB = await CreaAsync(d.AdminB(), d.AziendaB, "B1");
        var pzA = await _f.UnitaIdAsync(d.AziendaA, "pz");
        var pzB = await _f.UnitaIdAsync(d.AziendaB, "pz");
        var articoli = Gestione(d.AziendaA, "articoli");

        foreach (var corpo in new[]
                 {
                     Corpo("A1", pzA, categoria: categoriaB.Id), Corpo("A2", pzB), Corpo("A3", pzA, aliquota: aliquotaB),
                 })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(articoli, corpo)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{articoli}/{diB.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"{articoli}/{diB.Id}", Corpo("x", pzA))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"{articoli}/{diB.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminB().GetAsync(articoli)).StatusCode);
        Assert.Empty(await Elenco(admin, d.AziendaA));
    }

    [Fact]
    public async Task Operatore_403_su_tutte_le_rotte_di_gestione()
    {
        var d = await _f.CreaDueAziendeAsync();
        var op = d.OperatoreA();
        foreach (var percorso in new[]
                 { "articoli", "articoli/cerca?q=a", "categorie-articolo", "tipi-lavorazione", "aliquote-iva" })
        {
            var r = await op.GetAsync(Gestione(d.AziendaA, percorso));
            Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
            var testo = await r.Content.ReadAsStringAsync();
            Assert.DoesNotContain("prezzo", testo, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("costo", testo, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Ufficio_legge_ma_non_modifica_aliquote_e_lavorazioni()
    {
        var d = await _f.CreaDueAziendeAsync();
        var ufficio = d.UfficioA();
        var lavorazione = (await ufficio.GetFromJsonAsync<PaginaDto<TipoLavorazioneDto>>(
            Gestione(d.AziendaA, "tipi-lavorazione"), Json))!.Elementi[0];
        Assert.Equal("Progettazione", lavorazione.Nome);

        Assert.Equal(HttpStatusCode.Forbidden, (await ufficio.PutAsJsonAsync(
            Admin(d.AziendaA, $"tipi-lavorazione/{lavorazione.Id}"),
            new { nome = "x", tariffaOraria = 1, costoOrarioStandard = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ufficio.PostAsJsonAsync(Admin(d.AziendaA, "aliquote-iva"),
            new { codice = "5", descrizione = "IVA 5%", percentuale = 5 })).StatusCode);
    }

    [Fact]
    public async Task Lavorazione_nuova_e_di_un_altra_azienda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        await admin.DeleteAsync(Admin(d.AziendaA, $"tipi-lavorazione/{await LavorazioneAsync(d.AziendaA, "Impianto elettrico")}"));

        var r = await admin.PostAsJsonAsync(Admin(d.AziendaA, "tipi-lavorazione"),
            new { nome = "Impianto elettrico", tariffaOraria = 48m, costoOrarioStandard = 26m });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var nuova = await Leggi<TipoLavorazioneDto>(r);
        Assert.Equal((48m, 26m, true), (nuova.TariffaOraria, nuova.CostoOrarioStandard, nuova.Attivo));

        var diB = await LavorazioneAsync(d.AziendaB, "Montaggio");
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"tipi-lavorazione/{diB}"),
            new { nome = "x", tariffaOraria = 1, costoOrarioStandard = 1 })).StatusCode);
    }

    private Task<int> LavorazioneAsync(int azienda, string nome) => _f.LeggiAsync(db => db.TipiLavorazione
        .IgnoreQueryFilters().Where(x => x.AziendaId == azienda && x.Nome == nome).Select(x => x.Id).SingleAsync());

    private sealed class SempreInUso : IVerificaUtilizzo
    {
        public Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct) => Task.FromResult(true);
    }

    [Fact]
    public async Task Articolo_e_lavorazione_mai_usati_cancellati_usati_disattivati()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var mai = await CreaAsync(admin, d.AziendaA, "MAI");
        var usato = await CreaAsync(admin, d.AziendaA, "USATO");

        Assert.Equal(HttpStatusCode.NoContent,
            (await admin.DeleteAsync(Gestione(d.AziendaA, $"articoli/{mai.Id}"))).StatusCode);

        // Nessun documento usa ancora articoli e lavorazioni: l'uso si simula.
        await using var app = _f.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.AddScoped<IVerificaUtilizzo>(_ => new SempreInUso())));
        var conUso = app.CreateClient();
        conUso.DefaultRequestHeaders.Authorization = admin.DefaultRequestHeaders.Authorization;
        Assert.Equal(HttpStatusCode.OK, (await conUso.DeleteAsync(Gestione(d.AziendaA, $"articoli/{usato.Id}"))).StatusCode);
        var lavorazione = await LavorazioneAsync(d.AziendaA, "Montaggio");
        Assert.Equal(HttpStatusCode.OK,
            (await conUso.DeleteAsync(Admin(d.AziendaA, $"tipi-lavorazione/{lavorazione}"))).StatusCode);

        Assert.Empty(await Elenco(admin, d.AziendaA));
        Assert.False(Assert.Single(await Elenco(admin, d.AziendaA, "?attivi=false")).Attivo);
        Assert.Empty(await admin.GetFromJsonAsync<List<ArticoloDto>>(Gestione(d.AziendaA, "articoli/cerca?q=usato"), Json) ?? []);
    }

    [Fact]
    public async Task Categorie_su_due_livelli_e_filtro_con_le_sottocategorie()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var impianto = await CategoriaAsync(admin, d.AziendaA, "Impianto elettrico");
        var cavi = await CategoriaAsync(admin, d.AziendaA, "Cavi", impianto.Id);
        var categorie = Gestione(d.AziendaA, "categorie-articolo");

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync(categorie, new { nome = "Terzo", categoriaPadreId = cavi.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(categorie, new { nome = "impianto ELETTRICO" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"{categorie}/{impianto.Id}")).StatusCode);

        await CreaAsync(admin, d.AziendaA, "PADRE", categoria: impianto.Id);
        await CreaAsync(admin, d.AziendaA, "FIGLIO", categoria: cavi.Id);
        await CreaAsync(admin, d.AziendaA, "ALTRO");

        var filtrati = await Elenco(admin, d.AziendaA, $"?categoriaId={impianto.Id}");
        Assert.Equal(["FIGLIO", "PADRE"], filtrati.Select(x => x.Codice));
        Assert.Equal("Impianto elettrico / Cavi", filtrati[0].Categoria);
        Assert.Empty(await Elenco(admin, d.AziendaA, "?tipo=Servizio"));

        // In uso → disattivata.
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"{categorie}/{cavi.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await d.AdminB().GetAsync(Gestione(d.AziendaB, $"categorie-articolo/{impianto.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Ricerca_rapida_senza_accenti_con_il_codice_esatto_per_primo()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        for (var i = 0; i < 25; i++) await CreaAsync(admin, d.AziendaA, $"Z-BAT{i:00}");
        await CreaAsync(admin, d.AziendaA, "BAT");
        var pz = await _f.UnitaIdAsync(d.AziendaA, "pz");
        await admin.PostAsJsonAsync(Gestione(d.AziendaA, "articoli"),
            new { codice = "UM", descrizione = "Deumidità", tipo = "Materiale", unitaMisuraId = pz, prezzoListino = 1 });

        async Task<List<ArticoloDto>> Cerca(string q)
            => (await admin.GetFromJsonAsync<List<ArticoloDto>>(Gestione(d.AziendaA, $"articoli/cerca?q={q}"), Json))!;

        var bat = await Cerca("bat");
        Assert.Equal((ArticoliEndpoints.MassimoRicerca, "BAT"), (bat.Count, bat[0].Codice));
        Assert.Equal("UM", Assert.Single(await Cerca("umidita")).Codice);
    }

    [Theory]
    [InlineData(12.40, 5, 0.50, 13.00)]
    [InlineData(12.40, 5, 0.01, 13.02)]
    [InlineData(12.40, 5, 0.10, 13.00)]
    [InlineData(12.40, 5, 1.00, 13.00)]
    [InlineData(10.05, 0, 0.10, 10.10)]
    [InlineData(10.00, -12.5, 0.01, 8.75)]
    public void Arrotondamento_del_listino(double prezzo, double percentuale, double passo, double atteso)
        => Assert.Equal((decimal)atteso, Listino.NuovoPrezzo((decimal)prezzo, (decimal)percentuale, (decimal)passo));

    [Fact]
    public async Task Listino_anteprima_conferma_e_conflitto()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var categoria = await CategoriaAsync(admin, d.AziendaA, "Cat");
        var dentro = await CreaAsync(admin, d.AziendaA, "DENTRO", 12.40m, categoria: categoria.Id);
        var fuori = await CreaAsync(admin, d.AziendaA, "FUORI", 100m);
        var url = Gestione(d.AziendaA, "articoli/aggiorna-listino");
        object Richiesta(bool applica, string? impronta = null)
            => new { categoriaId = categoria.Id, percentuale = 5, passo = 0.50, applica, impronta };
        async Task<decimal> Prezzo(int id) => (await Elenco(admin, d.AziendaA)).Single(x => x.Id == id).PrezzoListino;

        var anteprima = await Leggi<AggiornamentoListinoDto>(await admin.PostAsJsonAsync(url, Richiesta(false)));
        Assert.Equal((13.00m, 1, false), (Assert.Single(anteprima.Righe).PrezzoNuovo, anteprima.Variati, anteprima.Applicato));
        Assert.Equal(12.40m, await Prezzo(dentro.Id));

        await _f.SeedAsync(db => db.Articoli.IgnoreQueryFilters().Where(x => x.Id == dentro.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PrezzoListino, 20m)));
        var conflitto = await admin.PostAsJsonAsync(url, Richiesta(true, anteprima.Impronta));
        Assert.Equal(HttpStatusCode.Conflict, conflitto.StatusCode);
        Assert.Equal(20m, await Prezzo(dentro.Id));

        var nuova = await Leggi<AggiornamentoListinoDto>(await admin.PostAsJsonAsync(url, Richiesta(false)));
        var esito = await admin.PostAsJsonAsync(url, Richiesta(true, nuova.Impronta));
        Assert.Equal(HttpStatusCode.OK, esito.StatusCode);
        Assert.Equal(21m, await Prezzo(dentro.Id));
        Assert.Equal(100m, await Prezzo(fuori.Id));
    }

    [Fact]
    public async Task Natura_obbligatoria_solo_con_percentuale_zero()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var url = Admin(d.AziendaA, "aliquote-iva");

        var senza = await admin.PostAsJsonAsync(url, new { codice = "N4", descrizione = "Esente", percentuale = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, senza.StatusCode);
        Assert.True((await Leggi<JsonElement>(senza)).GetProperty("errors").TryGetProperty("natura", out _));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(url,
            new { codice = "5", descrizione = "IVA 5%", percentuale = 5, natura = "N4" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(url,
            new { codice = "N4", descrizione = "Esente", percentuale = 0, natura = "N4", riferimentoNormativo = "Art. 8 DPR 633/72" })).StatusCode);
        var generica = await admin.PostAsJsonAsync(url,
            new { codice = "N2", descrizione = "Non soggetta", percentuale = 0, natura = "N2", riferimentoNormativo = "Art. 7" });
        Assert.Equal(HttpStatusCode.BadRequest, generica.StatusCode);
        Assert.Contains("N2.1", (await Leggi<JsonElement>(generica)).GetProperty("errors").GetProperty("natura")[0].GetString());
        var senzaRiferimento = await admin.PostAsJsonAsync(url,
            new { codice = "N5", descrizione = "Regime margine", percentuale = 0, natura = "N5" });
        Assert.Equal(HttpStatusCode.BadRequest, senzaRiferimento.StatusCode);
        Assert.True((await Leggi<JsonElement>(senzaRiferimento)).GetProperty("errors").TryGetProperty("riferimentoNormativo", out _));
    }

    [Fact]
    public async Task Cambio_dell_aliquota_predefinita()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var aliquote = await Aliquote(admin, d.AziendaA);
        var (vecchia, altra) = (aliquote[0], aliquote[1]);
        Assert.Equal((22m, true), (vecchia.Percentuale, vecchia.Predefinita));
        var url = Admin(d.AziendaA, "aliquote-iva");

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync($"{url}/{vecchia.Id}")).StatusCode);
        var r = await admin.PutAsJsonAsync($"{url}/{altra.Id}",
            new { altra.Codice, altra.Descrizione, altra.Percentuale, predefinita = true });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);

        Assert.Equal(altra.Id, Assert.Single(await Aliquote(admin, d.AziendaA), x => x.Predefinita).Id);
        Assert.Equal(altra.Id, (await CreaAsync(admin, d.AziendaA, "NUOVO")).AliquotaIvaId);

        var diB = (await Aliquote(d.AdminB(), d.AziendaB))[0];
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"{url}/{diB.Id}",
            new { diB.Codice, diB.Descrizione, diB.Percentuale })).StatusCode);
    }

    [Fact]
    public async Task Import_con_categorie_nuove_e_unita_sconosciuta()
    {
        var d = await _f.CreaDueAziendeAsync();
        var ufficio = d.UfficioA();
        await CreaAsync(ufficio, d.AziendaA, "GIA");
        string[] colonne = ["Codice", "Descrizione", "Categoria", "Unità di misura", "Prezzo di listino"];
        var file = FileExcelDiProva.Crea(colonne,
        [
            ["R1", "Stufa", "Riscaldamento", "pz", 100],
            ["R2", "Tubo", "Riscaldamento / Tubi", "m", 5],
            ["R3", "Raccordo", "riscaldamento/tubi", "PZ", 2],
            ["R4", "Ignoto", null, "bancale", 2],
            ["gia", "Doppione", null, "pz", 2],
        ], "Articoli");

        var anteprima = await ufficio.LeggiAnteprimaAsync<DatiArticolo>(d.AziendaA, "articoli", file);

        Assert.Equal((3, 1, 1), (anteprima.Valide, anteprima.Errori, anteprima.GiaPresenti));
        Assert.Contains("Riscaldamento", anteprima.Elementi[0].Avviso);
        Assert.Equal(["Riga 5: Unità di misura sconosciuta"], anteprima.Elementi[3].Errori);
        Assert.Empty(await ufficio.GetFromJsonAsync<List<CategoriaArticoloDto>>(Gestione(d.AziendaA, "categorie-articolo"), Json) ?? []);

        var r = await ufficio.ConfermaAsync(d.AziendaA, "articoli", anteprima.Validi());
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);

        var categorie = (await ufficio.GetFromJsonAsync<List<CategoriaArticoloDto>>(
            Gestione(d.AziendaA, "categorie-articolo"), Json))!;
        Assert.Equal(["Riscaldamento", "Tubi"], categorie.Select(c => c.Nome));
        Assert.Equal(categorie[0].Id, categorie[1].CategoriaPadreId);
        var articoli = await Elenco(ufficio, d.AziendaA);
        Assert.Equal(["GIA", "R1", "R2", "R3"], articoli.Select(a => a.Codice));
        Assert.Equal((TipoArticolo.Materiale, "Riscaldamento / Tubi"), (articoli[3].Tipo, articoli[3].Categoria));

        var modello = await ufficio.GetAsync(FileExcelDiProva.Url(d.AziendaA, "articoli", "modello"));
        Assert.Equal(HttpStatusCode.OK, modello.StatusCode);
    }

    [Fact]
    public async Task Una_nuova_azienda_ha_aliquote_e_lavorazioni_iniziali()
    {
        await using var scope = _f.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Allestimenti.Infrastructure.Persistenza.AllestimentiDbContext>();
        var azienda = new Azienda { RagioneSociale = "Nuova" };
        db.Aziende.Add(azienda);
        await db.SaveChangesAsync();
        var dati = scope.ServiceProvider.GetRequiredService<IDatiInizialiAzienda>();
        await dati.CreaAsync(azienda.Id, default);
        await dati.CreaAsync(azienda.Id, default);

        Assert.Equal(3, await db.AliquoteIva.IgnoreQueryFilters().CountAsync(x => x.AziendaId == azienda.Id));
        Assert.Equal(7, await db.TipiLavorazione.IgnoreQueryFilters().CountAsync(x => x.AziendaId == azienda.Id));
    }
}
