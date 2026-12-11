using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

[Collection("pg")]
public class AnagraficheTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string Admin(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/admin/{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private static object NuovoDipendente(string email, string ruolo = "Operatore", bool registraOre = true, decimal? costo = 32m)
        => new { nome = "Luca", cognome = "Bianchi", email, ruolo, registraOre, costoOrario = costo };

    private static async Task<DipendenteDto> TrovaDipendente(HttpClient admin, int azienda, string email)
        => (await admin.GetFromJsonAsync<List<DipendenteDto>>(Admin(azienda, "dipendenti"), Json))!
            .Single(d => d.Email == email.ToLowerInvariant());

    // --- 4.1 Validazioni dipendente ---

    [Fact]
    public async Task Nuovo_operatore_salvato_attivo_e_non_collegato()
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().PostAsJsonAsync(Admin(d.AziendaA, "dipendenti"), NuovoDipendente("Luca.Bianchi@gmail.com"));

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var dip = await Leggi<DipendenteDto>(r);
        Assert.Equal("luca.bianchi@gmail.com", dip.Email);
        Assert.Equal(RuoloDipendente.Operatore, dip.Ruolo);
        Assert.Equal(32m, dip.CostoOrario);
        Assert.True(dip.Attivo);
        Assert.False(dip.Collegato);

        // Al primo login Luca entra nell'azienda.
        var me = await _f.Client("uid-luca", "luca.bianchi@gmail.com").MeAsync();
        Assert.Contains(me!.Aziende, a => a.Id == d.AziendaA);
    }

    [Fact]
    public async Task Costo_orario_obbligatorio_per_chi_registra_ore()
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().PostAsJsonAsync(Admin(d.AziendaA, "dipendenti"), NuovoDipendente("x@test.it", costo: null));

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var problema = await Leggi<JsonElement>(r);
        Assert.True(problema.GetProperty("errors").TryGetProperty("costoOrario", out _));

        // Chi non registra ore può non avere tariffa.
        Assert.Equal(HttpStatusCode.Created, (await d.AdminA().PostAsJsonAsync(Admin(d.AziendaA, "dipendenti"),
            NuovoDipendente("y@test.it", "Amministratore", registraOre: false, costo: null))).StatusCode);
    }

    [Fact]
    public async Task Ore_di_lavoro_al_giorno_predefinite_part_time_e_fuori_intervallo()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();

        // Senza il campo (client vecchi, importazione): 8 ore.
        var r = await admin.PostAsJsonAsync(Admin(d.AziendaA, "dipendenti"), NuovoDipendente("ore@test.it"));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var dip = await Leggi<DipendenteDto>(r);
        Assert.Equal(8m, dip.OreGiornata);

        // Part-time: 4 ore.
        var ahmed = new { nome = "Ahmed", cognome = "Rossi", email = "ore@test.it", ruolo = "Operatore", registraOre = true,
            costoOrario = 30m, oreGiornata = 4m };
        var put = await admin.PutAsJsonAsync(Admin(d.AziendaA, $"dipendenti/{dip.Id}"), ahmed);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(4m, (await Leggi<DipendenteDto>(put)).OreGiornata);
        Assert.Equal(4m, (await TrovaDipendente(admin, d.AziendaA, "ore@test.it")).OreGiornata);

        foreach (var ore in new[] { 0m, 25m })
        {
            var ko = await admin.PostAsJsonAsync(Admin(d.AziendaA, "dipendenti"), ahmed with { email = $"ore{ore}@test.it", oreGiornata = ore });
            Assert.Equal(HttpStatusCode.BadRequest, ko.StatusCode);
            Assert.True((await Leggi<JsonElement>(ko)).GetProperty("errors").TryGetProperty("oreGiornata", out _));
        }
    }

    [Fact]
    public async Task Costo_negativo_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().PostAsJsonAsync(Admin(d.AziendaA, "dipendenti"), NuovoDipendente("neg@test.it", costo: -1m));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Email_duplicata_nella_stessa_azienda_409()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();

        var r = await admin.PostAsJsonAsync(Admin(d.AziendaA, "dipendenti"), NuovoDipendente(d.EmailOperatoreA.ToUpperInvariant()));
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);

        // Anche in modifica, verso l'email di un collega.
        var admDip = await TrovaDipendente(admin, d.AziendaA, d.EmailAdminA);
        var put = await admin.PutAsJsonAsync(Admin(d.AziendaA, $"dipendenti/{admDip.Id}"),
            NuovoDipendente(d.EmailOperatoreA, "Amministratore"));
        Assert.Equal(HttpStatusCode.Conflict, put.StatusCode);
    }

    [Fact]
    public async Task Non_si_toglie_l_ultimo_amministratore()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var io = await TrovaDipendente(admin, d.AziendaA, d.EmailAdminA);

        var dis = await admin.PostAsync(Admin(d.AziendaA, $"dipendenti/{io.Id}/disattiva"), null);
        Assert.Equal(HttpStatusCode.Conflict, dis.StatusCode);
        Assert.Contains("Deve restare almeno un amministratore attivo", await dis.Content.ReadAsStringAsync());

        var declassa = await admin.PutAsJsonAsync(Admin(d.AziendaA, $"dipendenti/{io.Id}"), NuovoDipendente(d.EmailAdminA, "Operatore"));
        Assert.Equal(HttpStatusCode.Conflict, declassa.StatusCode);

        // Con un secondo amministratore attivo il declassamento è ammesso.
        await admin.PostAsJsonAsync(Admin(d.AziendaA, "dipendenti"), NuovoDipendente("secondo@test.it", "Amministratore"));
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"dipendenti/{io.Id}"),
            NuovoDipendente(d.EmailAdminA, "Operatore"))).StatusCode);
        // Il ruolo cambia subito: niente più area amministrativa.
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Admin(d.AziendaA, "dipendenti"))).StatusCode);
    }

    [Fact]
    public async Task Disattivazione_toglie_l_accesso_e_riattivazione_lo_ripristina()
    {
        var d = await _f.CreaDueAziendeAsync();
        var op = d.OperatoreA();
        Assert.Equal(HttpStatusCode.OK, (await op.GetAsync($"/api/v1/aziende/{d.AziendaA}/cataloghi")).StatusCode);
        var dip = await TrovaDipendente(d.AdminA(), d.AziendaA, d.EmailOperatoreA);

        Assert.Equal(HttpStatusCode.NoContent, (await d.AdminA().PostAsync(Admin(d.AziendaA, $"dipendenti/{dip.Id}/disattiva"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await op.GetAsync($"/api/v1/aziende/{d.AziendaA}/cataloghi")).StatusCode);

        var attivi = await d.AdminA().GetFromJsonAsync<List<DipendenteDto>>(Admin(d.AziendaA, "dipendenti?attivi=true"), Json);
        Assert.DoesNotContain(attivi!, x => x.Id == dip.Id);
        var disattivi = await d.AdminA().GetFromJsonAsync<List<DipendenteDto>>(Admin(d.AziendaA, "dipendenti?attivi=false"), Json);
        Assert.Contains(disattivi!, x => x.Id == dip.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await d.AdminA().PostAsync(Admin(d.AziendaA, $"dipendenti/{dip.Id}/riattiva"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await op.GetAsync($"/api/v1/aziende/{d.AziendaA}/cataloghi")).StatusCode);
    }

    // --- 4.2 Collegamento agli account ---

    [Fact]
    public async Task Cambio_email_azzera_il_collegamento()
    {
        var d = await _f.CreaDueAziendeAsync();
        var op = d.OperatoreA();
        Assert.Equal(HttpStatusCode.OK, (await op.GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);
        var dip = await TrovaDipendente(d.AdminA(), d.AziendaA, d.EmailOperatoreA);
        Assert.True(dip.Collegato);

        var r = await d.AdminA().PutAsJsonAsync(Admin(d.AziendaA, $"dipendenti/{dip.Id}"), NuovoDipendente("nuova-" + d.EmailOperatoreA));

        Assert.False((await Leggi<DipendenteDto>(r)).Collegato);
        Assert.Null(await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.Id == dip.Id).Select(x => x.UtenteId).SingleAsync()));
        Assert.Equal(HttpStatusCode.NotFound, (await op.GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);
    }

    [Fact]
    public async Task Stessa_email_in_un_altra_azienda_ammessa_e_collegata_subito()
    {
        var d = await _f.CreaDueAziendeAsync();
        await d.OperatoreB().MeAsync(); // l'account esiste già

        var r = await d.AdminA().PostAsJsonAsync(Admin(d.AziendaA, "dipendenti"), NuovoDipendente(d.EmailOperatoreB));

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.True((await Leggi<DipendenteDto>(r)).Collegato);
        Assert.Equal(HttpStatusCode.OK, (await d.OperatoreB().GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);
    }

    // --- 4.3 Attrezzature e impostazioni ---

    [Fact]
    public async Task Attrezzatura_unitaria_senza_unita_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().PostAsJsonAsync(Admin(d.AziendaA, "attrezzature"),
            new { nome = "Conferimento verde", tipoCosto = "Unitario", costo = 35.00m });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True((await Leggi<JsonElement>(r)).GetProperty("errors").TryGetProperty("unitaMisuraId", out _));
    }

    private static async Task<string> ErroreUnita(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        return (await Leggi<JsonElement>(r)).GetProperty("errors").GetProperty("unitaMisuraId")[0].GetString()!;
    }

    [Fact]
    public async Task Attrezzatura_unitaria_con_unita_non_valida_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var disattivata = await _f.UnitaIdAsync(d.AziendaA, "kg");
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"unita-misura/{disattivata}"),
            new { sigla = "kg", attivo = false })).StatusCode);

        Task<HttpResponseMessage> Crea(int unitaMisuraId) => admin.PostAsJsonAsync(Admin(d.AziendaA, "attrezzature"),
            new { nome = "Concime", tipoCosto = "Unitario", costo = 3m, unitaMisuraId });

        Assert.Equal("Unità di misura non trovata", await ErroreUnita(await Crea(await _f.UnitaIdAsync(d.AziendaB, "sacco"))));
        Assert.Equal("Unità di misura non trovata", await ErroreUnita(await Crea(999999)));
        Assert.Equal("Unità di misura disattivata", await ErroreUnita(await Crea(disattivata)));
        Assert.Equal("Per un costo a ore scegli il tipo Orario",
            await ErroreUnita(await Crea(await _f.UnitaIdAsync(d.AziendaA, "h"))));
        Assert.Equal(0, await _f.LeggiAsync(db => db.Attrezzature.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaA)));
    }

    [Fact]
    public async Task Unita_disattivata_gia_in_uso_resta_salvabile()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var sacco = await _f.UnitaIdAsync(d.AziendaA, "sacco");
        var terriccio = await Leggi<AttrezzaturaDto>(await admin.PostAsJsonAsync(Admin(d.AziendaA, "attrezzature"),
            new { nome = "Terriccio", tipoCosto = "Unitario", costo = 8m, unitaMisuraId = sacco }));
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync(Admin(d.AziendaA, $"unita-misura/{sacco}"))).StatusCode);

        var r = await admin.PutAsJsonAsync(Admin(d.AziendaA, $"attrezzature/{terriccio.Id}"),
            new { nome = "Terriccio", tipoCosto = "Unitario", costo = 9m, unitaMisuraId = sacco });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var salvato = await Leggi<AttrezzaturaDto>(r);
        Assert.Equal((9m, sacco, "sacco"), (salvato.Costo, salvato.UnitaMisuraId, salvato.UnitaMisura));
    }

    [Fact]
    public async Task Attrezzature_orarie_in_ore_unitarie_con_la_loro_unita_costo_zero_ammesso()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();

        var orario = await Leggi<AttrezzaturaDto>(await admin.PostAsJsonAsync(Admin(d.AziendaA, "attrezzature"),
            new { nome = "Decespugliatore", tipoCosto = "Orario", costo = 5.00m, unitaMisuraId = await _f.UnitaIdAsync(d.AziendaA, "pz") }));
        Assert.Equal("h", orario.UnitaMisura);
        Assert.Equal(await _f.UnitaIdAsync(d.AziendaA, "h"), orario.UnitaMisuraId);

        var viaggio = await _f.UnitaIdAsync(d.AziendaA, "viaggio");
        var r = await admin.PostAsJsonAsync(Admin(d.AziendaA, "attrezzature"),
            new { nome = "Conferimento verde", tipoCosto = "Unitario", costo = 35.00m, unitaMisuraId = viaggio });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var conferimento = await Leggi<AttrezzaturaDto>(r);
        Assert.Equal((viaggio, "viaggio"), (conferimento.UnitaMisuraId, conferimento.UnitaMisura));

        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(Admin(d.AziendaA, "attrezzature"),
            new { nome = "Rastrello", tipoCosto = "Orario", costo = 0m })).StatusCode);
    }

    [Fact]
    public async Task Impostazioni_predefinite_validazione_e_indipendenza_tra_aziende()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var imp = await admin.GetFromJsonAsync<ImpostazioniDto>(Admin(d.AziendaA, "impostazioni"), Json);
        Assert.Equal(0.40m, imp!.CostoKmPredefinito);
        Assert.Equal(22m, imp.AliquotaIva);
        Assert.Equal(15, imp.ArrotondamentoMinuti);
        Assert.True(imp.ContaAndataRitorno);

        var sette = await admin.PutAsJsonAsync(Admin(d.AziendaA, "impostazioni"), imp with { ArrotondamentoMinuti = 7 });
        Assert.Equal(HttpStatusCode.BadRequest, sette.StatusCode);
        Assert.True((await Leggi<JsonElement>(sette)).GetProperty("errors").TryGetProperty("arrotondamentoMinuti", out _));

        var r = await admin.PutAsJsonAsync(Admin(d.AziendaA, "impostazioni"), imp with { AliquotaIva = 10m, ArrotondamentoMinuti = 30 });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(10m, (await Leggi<ImpostazioniDto>(r)).AliquotaIva);

        var b = await d.AdminB().GetFromJsonAsync<ImpostazioniDto>(Admin(d.AziendaB, "impostazioni"), Json);
        Assert.Equal(22m, b!.AliquotaIva);
        Assert.Equal(15, b.ArrotondamentoMinuti);
    }

    // --- Tipi di attività e mezzi ---

    [Fact]
    public async Task Tipi_attivita_crud_nome_unico_e_riordino()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();

        var tosatura = await Leggi<TipoAttivitaDto>(await admin.PostAsJsonAsync(Admin(d.AziendaA, "tipi-attivita"), new { nome = "Tosatura prato" }));
        var prog = await Leggi<TipoAttivitaDto>(await admin.PostAsJsonAsync(Admin(d.AziendaA, "tipi-attivita"), new { nome = "Progettazione", tariffaOraria = 60m }));
        Assert.Null(tosatura.TariffaOraria);
        Assert.Equal(60m, prog.TariffaOraria);
        Assert.True(prog.Ordine > tosatura.Ordine);

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(Admin(d.AziendaA, "tipi-attivita"), new { nome = "tosatura PRATO" })).StatusCode);
        // Stesso nome in un'altra azienda: ammesso.
        Assert.Equal(HttpStatusCode.Created, (await d.AdminB().PostAsJsonAsync(Admin(d.AziendaB, "tipi-attivita"), new { nome = "Tosatura prato" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(Admin(d.AziendaA, "tipi-attivita/ordine"),
            new { ids = new[] { prog.Id, tosatura.Id } })).StatusCode);
        var elenco = await admin.GetFromJsonAsync<List<TipoAttivitaDto>>(Admin(d.AziendaA, "tipi-attivita"), Json);
        Assert.Equal([prog.Id, tosatura.Id], elenco!.Select(x => x.Id));

        // Mai usata: cancellata.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Admin(d.AziendaA, $"tipi-attivita/{tosatura.Id}"))).StatusCode);
        Assert.Equal(0, await _f.LeggiAsync(db => db.TipiAttivita.IgnoreQueryFilters().CountAsync(x => x.Id == tosatura.Id)));
    }

    [Fact]
    public async Task Disattivata_libera_il_nome_e_sparisce_dal_catalogo()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var x = await Leggi<TipoAttivitaDto>(await admin.PostAsJsonAsync(Admin(d.AziendaA, "tipi-attivita"), new { nome = "Semina" }));

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"tipi-attivita/{x.Id}"), new { nome = "Semina", attivo = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(Admin(d.AziendaA, "tipi-attivita"), new { nome = "Semina" })).StatusCode);
        // Riattivarla ora creerebbe un doppione tra gli attivi.
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"tipi-attivita/{x.Id}"), new { nome = "Semina", attivo = true })).StatusCode);

        var cat = await d.OperatoreA().GetFromJsonAsync<CataloghiDto>($"/api/v1/aziende/{d.AziendaA}/cataloghi", Json);
        Assert.Single(cat!.Attivita, a => a.Nome == "Semina");
        Assert.DoesNotContain(cat.Attivita, a => a.Id == x.Id);
    }

    [Fact]
    public async Task Mezzi_crud_con_targa_normalizzata()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();

        var r = await admin.PostAsJsonAsync(Admin(d.AziendaA, "mezzi"), new { nome = "Furgone Ducato", targa = "ab 123 cd", costoKm = 0.45m });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var furgone = await Leggi<MezzoDto>(r);
        Assert.Equal("AB123CD", furgone.Targa);
        Assert.Equal(0.45m, furgone.CostoKm);

        var auto = await Leggi<MezzoDto>(await admin.PostAsJsonAsync(Admin(d.AziendaA, "mezzi"), new { nome = "Auto aziendale" }));
        Assert.Null(auto.CostoKm);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Admin(d.AziendaA, "mezzi"), new { nome = "X", costoKm = 0.1234m })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Admin(d.AziendaA, $"mezzi/{auto.Id}"))).StatusCode);
    }

    // --- 4.4 Cataloghi senza prezzi ---

    [Fact]
    public async Task Cataloghi_per_operatore_senza_alcun_prezzo_e_con_etag()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        await admin.PostAsJsonAsync(Admin(d.AziendaA, "tipi-attivita"), new { nome = "Progettazione", tariffaOraria = 60m });
        await admin.PostAsJsonAsync(Admin(d.AziendaA, "attrezzature"), new { nome = "Terriccio", tipoCosto = "Unitario", costo = 8m, unitaMisuraId = await _f.UnitaIdAsync(d.AziendaA, "sacco") });
        await admin.PostAsJsonAsync(Admin(d.AziendaA, "mezzi"), new { nome = "Furgone", targa = "AB123CD", costoKm = 0.45m });

        var op = d.OperatoreA();
        var r = await op.GetAsync($"/api/v1/aziende/{d.AziendaA}/cataloghi");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = await r.Content.ReadAsStringAsync();

        foreach (var vietato in new[] { "\"costo\"", "\"costoKm\"", "\"tariffaOraria\"", "\"aliquotaIva\"", "\"costoKmPredefinito\"", "0.45" })
            Assert.DoesNotContain(vietato, json, StringComparison.OrdinalIgnoreCase);
        var doc = JsonDocument.Parse(json).RootElement;
        Assert.Equal(["attivita", "attrezzature", "mezzi", "passoMinuti", "colleghi"], doc.EnumerateObject().Select(p => p.Name));
        Assert.Equal(15, doc.GetProperty("passoMinuti").GetInt32());
        var terriccio = doc.GetProperty("attrezzature")[0];
        Assert.Equal(["id", "nome", "tipoCosto", "unitaMisura"], terriccio.EnumerateObject().Select(p => p.Name));
        Assert.Equal("Unitario", terriccio.GetProperty("tipoCosto").GetString());
        Assert.Equal(["id", "nome", "targa"], doc.GetProperty("mezzi")[0].EnumerateObject().Select(p => p.Name));
        Assert.Equal(["id", "nome"], doc.GetProperty("attivita")[0].EnumerateObject().Select(p => p.Name));

        // Revalidazione: stesso ETag → 304; dopo una modifica cambia.
        var etag = r.Headers.ETag!;
        var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/aziende/{d.AziendaA}/cataloghi");
        req.Headers.IfNoneMatch.Add(etag);
        Assert.Equal(HttpStatusCode.NotModified, (await op.SendAsync(req)).StatusCode);

        await admin.PostAsJsonAsync(Admin(d.AziendaA, "mezzi"), new { nome = "Camion con gru" });
        var dopo = await op.GetAsync($"/api/v1/aziende/{d.AziendaA}/cataloghi");
        Assert.NotEqual(etag, dopo.Headers.ETag);
    }

    // --- 4.5 Operatore sull'area amministrativa ---

    [Fact]
    public async Task Operatore_su_tutti_gli_endpoint_admin_403()
    {
        var d = await _f.CreaDueAziendeAsync();
        var op = d.OperatoreA();
        var chiamate = new (HttpMethod Metodo, string Percorso)[]
        {
            (HttpMethod.Get, "dipendenti"), (HttpMethod.Post, "dipendenti"), (HttpMethod.Get, "dipendenti/1"),
            (HttpMethod.Put, "dipendenti/1"), (HttpMethod.Post, "dipendenti/1/disattiva"), (HttpMethod.Post, "dipendenti/1/riattiva"),
            (HttpMethod.Get, "tipi-attivita"), (HttpMethod.Post, "tipi-attivita"), (HttpMethod.Put, "tipi-attivita/1"),
            (HttpMethod.Delete, "tipi-attivita/1"), (HttpMethod.Put, "tipi-attivita/ordine"),
            (HttpMethod.Get, "attrezzature"), (HttpMethod.Post, "attrezzature"), (HttpMethod.Put, "attrezzature/1"),
            (HttpMethod.Delete, "attrezzature/1"), (HttpMethod.Put, "attrezzature/ordine"),
            (HttpMethod.Get, "mezzi"), (HttpMethod.Post, "mezzi"), (HttpMethod.Put, "mezzi/1"), (HttpMethod.Delete, "mezzi/1"),
            (HttpMethod.Get, "unita-misura"), (HttpMethod.Post, "unita-misura"), (HttpMethod.Put, "unita-misura/1"),
            (HttpMethod.Delete, "unita-misura/1"), (HttpMethod.Put, "unita-misura/ordine"),
            (HttpMethod.Get, "impostazioni"), (HttpMethod.Put, "impostazioni"),
        };
        foreach (var (metodo, percorso) in chiamate)
        {
            var r = await op.SendAsync(new HttpRequestMessage(metodo, Admin(d.AziendaA, percorso)) { Content = JsonContent.Create(new { }) });
            Assert.True(r.StatusCode == HttpStatusCode.Forbidden, $"{metodo} {percorso}: {r.StatusCode}");
        }
    }

    // --- 4.6 Dati iniziali ---

    [Fact]
    public async Task Nuova_azienda_da_piattaforma_riceve_i_dati_iniziali()
    {
        var uid = "uid-gestore-dati";
        await _f.SeedAsync(async db =>
        {
            db.Utenti.Add(new Utente { FirebaseUid = uid, Email = "gestore-dati@test.it", GestorePiattaforma = true });
            await db.SaveChangesAsync();
        });
        var email = "anna@giardini.it";
        var r = await _f.Client(uid, "gestore-dati@test.it").PostAsJsonAsync("/api/v1/piattaforma/aziende",
            new NuovaAziendaRequest("Giardini srl", new NuovoAmministratore("Anna", "Verdi", email)));
        var az = await Leggi<AziendaPiattaformaDto>(r);

        var anna = _f.Client("uid-anna", email);
        var attivita = await anna.GetFromJsonAsync<List<TipoAttivitaDto>>(Admin(az.Id, "tipi-attivita"), Json);
        Assert.Equal(DatiInizialiAzienda.Attivita, attivita!.Select(a => a.Nome));
        Assert.All(attivita!, a => Assert.Null(a.TariffaOraria));

        var attrezzature = await anna.GetFromJsonAsync<List<AttrezzaturaDto>>(Admin(az.Id, "attrezzature"), Json);
        Assert.Equal(10, attrezzature!.Count);
        var conferimento = attrezzature.Single(a => a.Nome == "Conferimento verde");
        Assert.Equal(TipoCosto.Unitario, conferimento.TipoCosto);
        Assert.Equal("viaggio", conferimento.UnitaMisura);
        Assert.All(attrezzature.Where(a => a.TipoCosto == TipoCosto.Orario), a => Assert.Equal("h", a.UnitaMisura));
        Assert.Equal("sacco", attrezzature.Single(a => a.Nome == "Terriccio").UnitaMisura);

        // Primo avvio: le unità iniziali nell'ordine previsto, con le ore di sistema.
        var unita = await anna.GetFromJsonAsync<List<UnitaMisuraDto>>(Admin(az.Id, "unita-misura"), Json);
        Assert.Equal(["h", "pz", "sacco", "viaggio", "m³", "kg", "l", "m"], unita!.Select(u => u.Sigla));
        Assert.Equal("h", Assert.Single(unita!, u => u.Sistema).Sigla);
        Assert.All(unita!, u => Assert.True(u.Attivo));
    }

    [Fact]
    public async Task Bootstrap_crea_i_dati_iniziali()
    {
        await using var f = await AppFactory.CreaAsync(pg, "boss@test.it");
        var me = await f.Client("uid-boss", "boss@test.it").MeAsync();
        var az = Assert.Single(me!.Aziende).Id;
        Assert.Equal(10, await f.LeggiAsync(db => db.TipiAttivita.IgnoreQueryFilters().CountAsync(x => x.AziendaId == az)));
        Assert.Equal(10, await f.LeggiAsync(db => db.Attrezzature.IgnoreQueryFilters().CountAsync(x => x.AziendaId == az)));
        Assert.Equal(8, await f.LeggiAsync(db => db.UnitaMisura.IgnoreQueryFilters().CountAsync(x => x.AziendaId == az)));
    }

    // --- 4.8 Isolamento ---

    [Fact]
    public async Task Anagrafiche_di_un_altra_azienda_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        int attivitaB = 0, attrezzaturaB = 0, mezzoB = 0, dipendenteB = 0;
        await _f.SeedAsync(async db =>
        {
            var t = new TipoAttivita { AziendaId = d.AziendaB, Nome = "Di B" };
            var a = new Attrezzatura
            {
                AziendaId = d.AziendaB, Nome = "Di B", TipoCosto = TipoCosto.Orario, Costo = 1,
                UnitaMisuraId = await _f.UnitaIdAsync(d.AziendaB, "h"),
            };
            var m = new Mezzo { AziendaId = d.AziendaB, Nome = "Di B" };
            db.AddRange(t, a, m);
            await db.SaveChangesAsync();
            (attivitaB, attrezzaturaB, mezzoB) = (t.Id, a.Id, m.Id);
            dipendenteB = await db.Dipendenti.IgnoreQueryFilters().Where(x => x.Email == d.EmailOperatoreB).Select(x => x.Id).SingleAsync();
        });
        var admin = d.AdminA();
        var dip = NuovoDipendente("z@test.it");

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Admin(d.AziendaA, $"dipendenti/{dipendenteB}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"dipendenti/{dipendenteB}"), dip)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync(Admin(d.AziendaA, $"dipendenti/{dipendenteB}/disattiva"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"tipi-attivita/{attivitaB}"), new { nome = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync(Admin(d.AziendaA, $"tipi-attivita/{attivitaB}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"attrezzature/{attrezzaturaB}"),
            new { nome = "X", tipoCosto = "Orario", costo = 1m })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync(Admin(d.AziendaA, $"attrezzature/{attrezzaturaB}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"mezzi/{mezzoB}"), new { nome = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync(Admin(d.AziendaA, $"mezzi/{mezzoB}"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(Admin(d.AziendaA, "tipi-attivita/ordine"), new { ids = new[] { attivitaB } })).StatusCode);

        // Gli elenchi e il catalogo di A non mostrano nulla di B.
        Assert.DoesNotContain("Di B", await admin.GetStringAsync(Admin(d.AziendaA, "tipi-attivita")));
        Assert.DoesNotContain("Di B", await d.OperatoreA().GetStringAsync($"/api/v1/aziende/{d.AziendaA}/cataloghi"));
        // E l'amministratore di A non entra nell'area di B.
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Admin(d.AziendaB, "mezzi"))).StatusCode);
        Assert.Equal("Di B", await _f.LeggiAsync(db => db.Mezzi.IgnoreQueryFilters().Where(x => x.Id == mezzoB).Select(x => x.Nome).SingleAsync()));
    }
}
