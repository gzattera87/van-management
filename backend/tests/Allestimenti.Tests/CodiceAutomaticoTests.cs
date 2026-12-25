using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Infrastructure.Persistenza;
using static Allestimenti.Tests.ArticoliDiProva;

namespace Allestimenti.Tests;

[Collection("pg")]
public class PrefissoCategoriaTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _u = null!;
    private string _categorie = "";

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _u = _d.UfficioA();
        _categorie = Gestione(_d.AziendaA, "categorie-articolo");
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private Task<HttpResponseMessage> Crea(string nome, string? prefisso) => _u.PostAsJsonAsync(_categorie, new { nome, prefisso });

    private static async Task<string> Titolo(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        return (await r.Leggi<JsonElement>()).GetProperty("title").GetString()!;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("BATTERIE")]
    [InlineData("BAT1")]
    [InlineData("CAFFÈ")]
    public async Task Prefisso_mancante_o_non_valido_400(string? prefisso)
    {
        var r = await Crea("Batterie", prefisso);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True((await r.Leggi<JsonElement>()).GetProperty("errors").TryGetProperty("prefisso", out _));
    }

    [Fact]
    public async Task Prefisso_salvato_in_maiuscolo_e_modificabile_finche_non_usato()
    {
        var c = await _u.CategoriaAsync(_d.AziendaA, "Batterie", " batt ");
        Assert.Equal(("BATT", true), (c.Prefisso, c.PrefissoModificabile));

        var r = await _u.PutAsJsonAsync($"{_categorie}/{c.Id}", new { nome = "Batterie", prefisso = "ACCU" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("ACCU", (await _u.GetFromJsonAsync<CategoriaArticoloDto>($"{_categorie}/{c.Id}", Json))!.Prefisso);
    }

    [Fact]
    public async Task Prefisso_duplicato_409_anche_se_la_categoria_e_disattivata()
    {
        var batterie = await _u.CategoriaAsync(_d.AziendaA, "Batterie", "BATT");
        var cavi = await _u.CategoriaAsync(_d.AziendaA, "Cavi", "CAVI");

        Assert.Contains("\"Batterie\"", await Titolo(await Crea("Altra", "batt")));
        Assert.Contains("\"Batterie\"", await Titolo(await _u.PutAsJsonAsync($"{_categorie}/{cavi.Id}",
            new { nome = "Cavi", prefisso = "BATT" })));
        await _u.PutAsJsonAsync($"{_categorie}/{batterie.Id}", new { nome = "Batterie", prefisso = "BATT", attivo = false });
        Assert.Contains("\"Batterie\"", await Titolo(await Crea("Altra", "BATT")));
        // Il nome duplicato ha il suo messaggio.
        Assert.Contains("nome", await Titolo(await Crea("cavi", "ALTRO")));

        // In un'altra azienda lo stesso prefisso è libero.
        await _d.AdminB().CategoriaAsync(_d.AziendaB, "Batterie", "BATT");
    }

    [Fact]
    public async Task Due_prefissi_uguali_salvati_insieme_uno_solo_riesce()
    {
        var risposte = await Task.WhenAll(Crea("Uno", "STESSO"), Crea("Due", "STESSO"));
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], risposte.Select(r => r.StatusCode).Order());
    }

    [Fact]
    public async Task Prefisso_usato_non_cambia_neanche_dopo_l_eliminazione_dell_articolo()
    {
        var c = await _u.CategoriaAsync(_d.AziendaA, "Batterie", "BATT");
        var a = await _f.ArticoloAsync(_u, _d.AziendaA, c.Id, "Batteria");
        Assert.Equal(HttpStatusCode.NoContent, (await _u.DeleteAsync(Gestione(_d.AziendaA, $"articoli/{a.Id}"))).StatusCode);

        Assert.Contains("prefisso", await Titolo(await _u.PutAsJsonAsync($"{_categorie}/{c.Id}",
            new { nome = "Batterie", prefisso = "ACCU" })));
        var rinominata = await _u.PutAsJsonAsync($"{_categorie}/{c.Id}", new { nome = "Accumulatori", prefisso = "BATT" });
        Assert.Equal(HttpStatusCode.OK, rinominata.StatusCode);
        Assert.False((await rinominata.Leggi<CategoriaArticoloDto>()).PrefissoModificabile);

        // Chi ha assegnato codici si disattiva: il prefisso non passa a un'altra, che ripartirebbe da 1.
        Assert.Equal(HttpStatusCode.OK, (await _u.DeleteAsync($"{_categorie}/{c.Id}")).StatusCode);
        Assert.Contains("\"Accumulatori\"", await Titolo(await Crea("Nuove", "BATT")));
    }

    [Fact]
    public async Task Operatore_403_e_categoria_di_un_altra_azienda_404()
    {
        var diB = await _d.AdminB().CategoriaAsync(_d.AziendaB, "Di B", "DIB");
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().PostAsJsonAsync(_categorie,
            new { nome = "X", prefisso = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _u.PutAsJsonAsync($"{_categorie}/{diB.Id}",
            new { nome = "X", prefisso = "X" })).StatusCode);
    }
}

[Collection("pg")]
public class CodiceAutomaticoTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _u = null!;
    private string _articoli = "";
    private int _pz;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _u = _d.UfficioA();
        _articoli = Gestione(_d.AziendaA, "articoli");
        _pz = await _f.UnitaIdAsync(_d.AziendaA, "pz");
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private Task<CategoriaArticoloDto> Categoria(string prefisso, int? padre = null)
        => _u.CategoriaAsync(_d.AziendaA, "Categoria " + prefisso, prefisso, padre);

    private async Task<string> Codice(int categoria, string descrizione = "Articolo")
        => (await _f.ArticoloAsync(_u, _d.AziendaA, categoria, descrizione)).Codice;

    private Task NumeroAsync(int categoria, long ultimo) => _f.SeedAsync(db => db.CategorieArticolo.IgnoreQueryFilters()
        .Where(x => x.Id == categoria).ExecuteUpdateAsync(s => s.SetProperty(x => x.UltimoNumero, ultimo)));

    /// <summary>Assegna nel database, come fa l'API dentro la sua transazione.</summary>
    private async Task<List<string>> Assegna(int categoria, int quanti)
    {
        var codici = new List<string>();
        await _f.SeedAsync(async db =>
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            codici = await db.AssegnaAsync(_d.AziendaA, categoria, quanti, default);
            await tx.CommitAsync();
        });
        return codici;
    }

    [Fact]
    public async Task Blocco_di_numeri_saltando_i_codici_scritti_a_mano()
    {
        var batt = await Categoria("BATT");
        var vecchio = await _f.ArticoloAsync(_u, _d.AziendaA, (await Categoria("ALTRO")).Id, "Vecchio");
        await _f.ImpostaCodiceAsync(vecchio.Id, "batt0000000002");

        Assert.Equal(["BATT0000000001", "BATT0000000003", "BATT0000000004"], await Assegna(batt.Id, 3));
        Assert.Equal("BATT0000000005", await Codice(batt.Id));
    }

    [Fact]
    public async Task Numeratore_esaurito_409()
    {
        var batt = await Categoria("BATT");
        await NumeroAsync(batt.Id, 9_999_999_998);
        Assert.Equal("BATT9999999999", await Codice(batt.Id));

        var r = await _u.PostAsJsonAsync(_articoli, Corpo("Di troppo", _pz, batt.Id));
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        await Assert.ThrowsAsync<NumeratoreEsauritoException>(() => Assegna(batt.Id, 1));
    }

    [Fact]
    public async Task Fuori_transazione_e_un_errore()
    {
        var batt = await Categoria("BATT");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _f.SeedAsync(db => db.AssegnaAsync(_d.AziendaA, batt.Id, 1, default)));
    }

    [Fact]
    public async Task Numeratori_separati_e_prefisso_della_sottocategoria()
    {
        var elettr = await Categoria("ELETTR");
        var batt = await Categoria("BATT", elettr.Id);

        Assert.Equal("ELETTR0000000001", await Codice(elettr.Id));
        Assert.Equal("ELETTR0000000002", await Codice(elettr.Id));
        Assert.Equal("BATT0000000001", await Codice(batt.Id));
    }

    [Fact]
    public async Task Creazioni_contemporanee_numeri_consecutivi()
    {
        var batt = await Categoria("BATT");
        var codici = await Task.WhenAll(Codice(batt.Id, "Uno"), Codice(batt.Id, "Due"), Codice(batt.Id, "Tre"));
        Assert.Equal(["BATT0000000001", "BATT0000000002", "BATT0000000003"], codici.Order());
    }

    [Fact]
    public async Task Creazione_rifiutata_e_articolo_eliminato_non_riusano_ne_consumano_numeri()
    {
        var batt = await Categoria("BATT");
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _u.PostAsJsonAsync(_articoli, Corpo("Senza categoria", _pz, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _u.PostAsJsonAsync(_articoli, Corpo("Unità sbagliata", 999_999, batt.Id))).StatusCode);

        var primo = await _f.ArticoloAsync(_u, _d.AziendaA, batt.Id, "Uno");
        Assert.Equal("BATT0000000001", primo.Codice);
        await _u.DeleteAsync($"{_articoli}/{primo.Id}");
        Assert.Equal("BATT0000000002", await Codice(batt.Id));
    }

    [Fact]
    public async Task Il_codice_inviato_e_ignorato_e_non_cambia_con_la_categoria()
    {
        var batt = await Categoria("BATT");
        var cavi = await Categoria("CAVI");
        object Richiesta(int categoria) => new
        { codice = "MIO", descrizione = "Batteria", tipo = "Materiale", unitaMisuraId = _pz, prezzoListino = 1, categoriaId = categoria };

        var creato = await (await _u.PostAsJsonAsync(_articoli, Richiesta(batt.Id))).Leggi<ArticoloDto>();
        Assert.Equal("BATT0000000001", creato.Codice);
        var spostato = await (await _u.PutAsJsonAsync($"{_articoli}/{creato.Id}", Richiesta(cavi.Id))).Leggi<ArticoloDto>();
        Assert.Equal(("BATT0000000001", cavi.Id), (spostato.Codice, spostato.CategoriaId));
    }

    [Fact]
    public async Task La_categoria_non_si_toglie_ma_chi_non_l_ha_mai_avuta_resta_modificabile()
    {
        var a = await _f.ArticoloAsync(_u, _d.AziendaA, (await Categoria("BATT")).Id, "Batteria");
        var senza = Corpo("Batteria", _pz, null, prezzo: 20m);

        Assert.Equal(HttpStatusCode.BadRequest, (await _u.PutAsJsonAsync($"{_articoli}/{a.Id}", senza)).StatusCode);

        await _f.SeedAsync(db => db.Articoli.IgnoreQueryFilters().Where(x => x.Id == a.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CategoriaId, (int?)null)));
        var r = await _u.PutAsJsonAsync($"{_articoli}/{a.Id}", senza);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var dopo = await r.Leggi<ArticoloDto>();
        Assert.Equal((a.Codice, 20m, (int?)null), (dopo.Codice, dopo.PrezzoListino, dopo.CategoriaId));
    }
}

[Collection("pg")]
public class ArticoliSimiliTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _u = null!;
    private int _categoria;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _u = _d.UfficioA();
        _categoria = (await _u.CategoriaAsync(_d.AziendaA, "Varie", "VAR")).Id;
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private Task<ArticoloDto> Crea(string descrizione) => _f.ArticoloAsync(_u, _d.AziendaA, _categoria, descrizione, 12m);

    private async Task<List<ArticoloSimileDto>> Simili(string testo, HttpClient? c = null, int? azienda = null)
        => (await (c ?? _u).GetFromJsonAsync<List<ArticoloSimileDto>>(
            Gestione(azienda ?? _d.AziendaA, "articoli/simili?descrizione=" + Uri.EscapeDataString(testo)), Json))!;

    [Theory]
    [InlineData("Boiler Quick 20L", "Boiler Quik 20L")]
    [InlineData("Doccino esterno", "DOCCINO ESTERNO")]
    [InlineData("Manodopera impianto acqua", "Mano d'opera impianto acqua")]
    [InlineData("Lynx Distributor", "Lynx Distributor (M10) LYN060102010")]
    [InlineData("Deumidità caffè", "deumidita CAFFE")]
    [InlineData("Caffe", "caffè")]
    [InlineData("Boiler Quick", "%boiler_ quick% \\")]
    public async Task Trova_il_simile(string esistente, string scritto)
    {
        var a = await Crea(esistente);
        var s = Assert.Single(await Simili(scritto));
        Assert.Equal((a.Codice, esistente, "Varie", 12m, true),
            (s.Codice, s.Descrizione, s.Categoria, s.PrezzoListino, s.Attivo));
    }

    [Theory]
    [InlineData("Finestra laterale portellone posteriore")]
    [InlineData("di 20 la")]
    [InlineData("%%% ___")]
    [InlineData("")]
    public async Task Troppo_diverso_o_troppo_corto_non_trova_nulla(string scritto)
    {
        await Crea("Finestra scorrevole di 20 la");
        Assert.Empty(await Simili(scritto));
    }

    [Fact]
    public async Task Ordine_di_pertinenza_disattivati_compresi_al_massimo_dieci()
    {
        await Crea("Lavandino");
        var bagno = await Crea("Lavandino bagno");
        Assert.Equal(["Lavandino bagno", "Lavandino"], (await Simili("Lavandino bagno")).Select(x => x.Descrizione));

        await _f.SeedAsync(db => db.Articoli.IgnoreQueryFilters().Where(x => x.Id == bagno.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Attivo, false)));
        Assert.False((await Simili("Lavandino bagno"))[0].Attivo);

        for (var i = 0; i < 12; i++) await Crea("Kit viti " + i);
        Assert.Equal(ArticoliEndpoints.MassimoSimili, (await Simili("kit viti")).Count);
    }

    [Fact]
    public async Task Isolati_per_azienda_e_vietati_all_Operatore()
    {
        await Crea("Doccino esterno");
        Assert.Empty(await Simili("Doccino esterno", _d.AdminB(), _d.AziendaB));

        var r = await _d.OperatoreA().GetAsync(Gestione(_d.AziendaA, "articoli/simili?descrizione=doccino"));
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.DoesNotContain("prezzo", await r.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }
}
