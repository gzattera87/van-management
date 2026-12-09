using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Geo;

namespace Rapportini.Tests;

[Collection("pg")]
public class ClientiTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private FakeServizioGeografico Fake => _f.Services.GetRequiredService<FakeServizioGeografico>();
    private static string Admin(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/admin/{percorso}";
    private static string Op(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private static object Indirizzo(string via = "Via Roma 12", string? etichetta = null, string comune = "Monza",
        bool? predefinito = null, string? noteAccesso = null)
        => new { etichetta, via, cap = "20900", comune, provincia = "mb", noteAccesso, predefinito };

    private static object Cliente(string nome = "Giulia Verdi", string? partitaIva = null, string? codiceFiscale = null,
        params object[] indirizzi)
        => new { tipo = "Privato", nome, partitaIva, codiceFiscale, indirizzi = indirizzi.Length > 0 ? indirizzi : [Indirizzo()] };

    private static async Task<SedeDto> ImpostaSede(HttpClient admin, int azienda, string via = "Via Sede 1")
    {
        var r = await admin.PutAsJsonAsync(Admin(azienda, "impostazioni/sede"),
            new { via, cap = "20100", comune = "Milano", provincia = "MI" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return await Leggi<SedeDto>(r);
    }

    private static async Task<ClienteDto> CreaCliente(HttpClient admin, int azienda, object cliente)
    {
        var r = await admin.PostAsJsonAsync(Admin(azienda, "clienti"), cliente);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await Leggi<ClienteDto>(r);
    }

    private static Task<HttpResponseMessage> Ricalcola(HttpClient admin, int azienda, int blocco)
        => admin.PostAsync(Admin(azienda, $"distanze/ricalcola?blocco={blocco}"), null);

    // --- 4.1 Anagrafica ---

    [Fact]
    public async Task Nuovo_cliente_privato_attivo_con_trasferta_e_indirizzo_predefinito()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = await CreaCliente(d.AdminA(), d.AziendaA, Cliente(partitaIva: "12345678903", codiceFiscale: "rssmra85t10a562s"));

        Assert.True(c.Attivo);
        Assert.True(c.AddebitaTrasferta);
        Assert.False(c.DaVerificare);
        Assert.Equal("RSSMRA85T10A562S", c.CodiceFiscale);
        var i = Assert.Single(c.Indirizzi);
        Assert.True(i.Predefinito);
        Assert.Equal("MB", i.Provincia);
        Assert.Equal("Via Roma 12, 20900 Monza (MB)", i.IndirizzoCompleto);
    }

    [Theory]
    [InlineData("1234567890")]   // 10 cifre
    [InlineData("12345678901")]  // controllo errato
    [InlineData("1234567890A")]
    public async Task Partita_iva_non_valida_400(string piva)
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().PostAsJsonAsync(Admin(d.AziendaA, "clienti"), Cliente(partitaIva: piva));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True((await Leggi<JsonElement>(r)).GetProperty("errors").TryGetProperty("partitaIva", out _));
    }

    [Fact]
    public async Task Codice_fiscale_non_valido_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().PostAsJsonAsync(Admin(d.AziendaA, "clienti"), Cliente(codiceFiscale: "RSSMRA85T10A562X"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True((await Leggi<JsonElement>(r)).GetProperty("errors").TryGetProperty("codiceFiscale", out _));
    }

    [Fact]
    public async Task Cliente_senza_indirizzi_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().PostAsJsonAsync(Admin(d.AziendaA, "clienti"),
            new { tipo = "Azienda", nome = "Bar Sport", indirizzi = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Eliminazione_di_un_cliente_non_usato_lo_cancella()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var c = await CreaCliente(admin, d.AziendaA, Cliente());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Admin(d.AziendaA, $"clienti/{c.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Admin(d.AziendaA, $"clienti/{c.Id}"))).StatusCode);
    }

    // --- 6.1 Calcolo della distanza al salvataggio ---

    [Fact]
    public async Task Indirizzo_trovato_calcolata_non_trovato_e_servizio_giu()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var sede = await ImpostaSede(admin, d.AziendaA);
        Assert.NotNull(sede.Latitudine);

        var c = await CreaCliente(admin, d.AziendaA, Cliente(indirizzi:
        [
            Indirizzo("Via Roma 12"),
            Indirizzo("Via Inesistente 1", "Rustico"),
            Indirizzo("Via Timeout 3", "Box"),
        ]));

        var trovato = c.Indirizzi.Single(i => i.Via == "Via Roma 12");
        Assert.Equal(StatoDistanza.Calcolata, trovato.StatoDistanza);
        Assert.NotNull(trovato.Latitudine);
        Assert.NotNull(trovato.Longitudine);
        Assert.True(trovato.DistanzaKm > 0);
        Assert.Equal(trovato.DistanzaKm, Math.Round(trovato.DistanzaKm!.Value, 1));

        var nonTrovato = c.Indirizzi.Single(i => i.Etichetta == "Rustico");
        Assert.Equal(StatoDistanza.NonTrovato, nonTrovato.StatoDistanza);
        Assert.Null(nonTrovato.DistanzaKm);

        var giu = c.Indirizzi.Single(i => i.Etichetta == "Box");
        Assert.Equal(StatoDistanza.DaCalcolare, giu.StatoDistanza);
        Assert.Null(giu.DistanzaKm);
    }

    [Fact]
    public async Task Sede_non_impostata_indirizzo_geocodificato_e_da_calcolare()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = await CreaCliente(d.AdminA(), d.AziendaA, Cliente());
        var i = Assert.Single(c.Indirizzi);
        Assert.NotNull(i.Latitudine);
        Assert.Equal(StatoDistanza.DaCalcolare, i.StatoDistanza);

        // Ricalcolo senza sede → 409 (non può progredire).
        Assert.Equal(HttpStatusCode.Conflict, (await Ricalcola(d.AdminA(), d.AziendaA, 20)).StatusCode);
    }

    [Fact]
    public async Task Sede_non_trovata_salvata_senza_coordinate()
    {
        var d = await _f.CreaDueAziendeAsync();
        var sede = await ImpostaSede(d.AdminA(), d.AziendaA, "Via Inesistente 9");
        Assert.Equal("Via Inesistente 9", sede.Via);
        Assert.Null(sede.Latitudine);
        Assert.Equal(0, sede.DaRicalcolare);
    }

    // --- 6.2 Nessuna chiamata se l'indirizzo non cambia ---

    [Fact]
    public async Task Modifica_delle_sole_note_non_chiama_il_servizio()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        await ImpostaSede(admin, d.AziendaA);
        var c = await CreaCliente(admin, d.AziendaA, Cliente());
        var i = c.Indirizzi[0];

        var prima = Fake.Chiamate;
        var r = await admin.PutAsJsonAsync(Admin(d.AziendaA, $"indirizzi/{i.Id}"),
            Indirizzo(" via roma 12 ", noteAccesso: "Cancello verde, chiavi dal portiere"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var dopo = await Leggi<IndirizzoDto>(r);
        Assert.Equal(prima, Fake.Chiamate);
        Assert.Equal("Cancello verde, chiavi dal portiere", dopo.NoteAccesso);
        Assert.Equal(i.DistanzaKm, dopo.DistanzaKm);
        Assert.Equal(StatoDistanza.Calcolata, dopo.StatoDistanza);

        // Cambiando il comune invece si geocodifica di nuovo.
        r = await admin.PutAsJsonAsync(Admin(d.AziendaA, $"indirizzi/{i.Id}"), Indirizzo(comune: "Lissone"));
        Assert.True(Fake.Chiamate > prima);
        Assert.NotEqual(i.Latitudine, (await Leggi<IndirizzoDto>(r)).Latitudine);
    }

    // --- 4.3 / 6.3 Distanza manuale e ricalcolo a blocchi ---

    [Fact]
    public async Task Distanza_manuale_e_ritorno_al_calcolo_automatico()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        await ImpostaSede(admin, d.AziendaA);
        var i = (await CreaCliente(admin, d.AziendaA, Cliente())).Indirizzi[0];

        var r = await admin.PutAsJsonAsync(Admin(d.AziendaA, $"indirizzi/{i.Id}/distanza"), new { distanzaKm = 14.5m });
        var manuale = await Leggi<IndirizzoDto>(r);
        Assert.Equal(StatoDistanza.Manuale, manuale.StatoDistanza);
        Assert.Equal(14.5m, manuale.DistanzaKm);

        // Ricalcolo singolo: la distanza manuale resta.
        r = await admin.PostAsync(Admin(d.AziendaA, $"indirizzi/{i.Id}/ricalcola"), null);
        Assert.Equal(14.5m, (await Leggi<IndirizzoDto>(r)).DistanzaKm);

        r = await admin.PutAsJsonAsync(Admin(d.AziendaA, $"indirizzi/{i.Id}/distanza"), new { distanzaKm = (decimal?)null });
        var auto = await Leggi<IndirizzoDto>(r);
        Assert.Equal(StatoDistanza.Calcolata, auto.StatoDistanza);
        Assert.Equal(i.DistanzaKm, auto.DistanzaKm);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"indirizzi/{i.Id}/distanza"),
            new { distanzaKm = -1m })).StatusCode);
    }

    [Fact]
    public async Task Ricalcolo_a_blocchi_salta_le_manuali_e_termina()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        await ImpostaSede(admin, d.AziendaA);
        var c = await CreaCliente(admin, d.AziendaA, Cliente(indirizzi:
            [.. Enumerable.Range(1, 5).Select(n => Indirizzo($"Via dei Mille {n}", $"Sede {n}"))]));
        var manuale = c.Indirizzi[0];
        await admin.PutAsJsonAsync(Admin(d.AziendaA, $"indirizzi/{manuale.Id}/distanza"), new { distanzaKm = 3.2m });

        var sede = await ImpostaSede(admin, d.AziendaA, "Corso Buenos Aires 50");
        Assert.Equal(4, sede.DaRicalcolare);

        var giri = 0;
        RicalcoloDto esito;
        do
        {
            var r = await Ricalcola(admin, d.AziendaA, 2);
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            esito = await Leggi<RicalcoloDto>(r);
            Assert.True(++giri <= 3);
        } while (esito.Rimanenti > 0);
        Assert.Equal(0, esito.Rimanenti);

        var dopo = await (await admin.GetAsync(Admin(d.AziendaA, $"clienti/{c.Id}"))).Content.ReadFromJsonAsync<ClienteDto>(Json);
        var m = dopo!.Indirizzi.Single(i => i.Id == manuale.Id);
        Assert.Equal(StatoDistanza.Manuale, m.StatoDistanza);
        Assert.Equal(3.2m, m.DistanzaKm);
        foreach (var i in dopo.Indirizzi.Where(i => i.Id != manuale.Id))
        {
            Assert.Equal(StatoDistanza.Calcolata, i.StatoDistanza);
            Assert.NotEqual(c.Indirizzi.Single(x => x.Id == i.Id).DistanzaKm, i.DistanzaKm);
        }
    }

    [Fact]
    public async Task Ricalcolo_con_servizio_giu_503_e_si_ferma()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        await ImpostaSede(admin, d.AziendaA);
        await CreaCliente(admin, d.AziendaA, Cliente(indirizzi: Indirizzo("Via Timeout 1")));
        Assert.Equal((HttpStatusCode)503, (await Ricalcola(admin, d.AziendaA, 20)).StatusCode);
    }

    // --- 4.2 / 6.4 Predefinito e ultimo indirizzo ---

    [Fact]
    public async Task Un_solo_predefinito_e_ultimo_indirizzo_attivo_409()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var c = await CreaCliente(admin, d.AziendaA, Cliente());
        var villa = c.Indirizzi[0];

        // Secondo indirizzo: il predefinito resta il primo.
        var r = await admin.PostAsJsonAsync(Admin(d.AziendaA, $"clienti/{c.Id}/indirizzi"), Indirizzo("Via Lungomare 3", "Casa al mare"));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var mare = await Leggi<IndirizzoDto>(r);
        Assert.False(mare.Predefinito);

        // Cambio del predefinito.
        r = await admin.PutAsJsonAsync(Admin(d.AziendaA, $"indirizzi/{mare.Id}"), Indirizzo("Via Lungomare 3", "Casa al mare", predefinito: true));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var dopo = (await admin.GetFromJsonAsync<ClienteDto>(Admin(d.AziendaA, $"clienti/{c.Id}"), Json))!;
        Assert.Equal(mare.Id, Assert.Single(dopo.Indirizzi, i => i.Predefinito).Id);

        // Eliminando il predefinito il ruolo passa all'altro; l'ultimo attivo non si elimina.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Admin(d.AziendaA, $"indirizzi/{mare.Id}"))).StatusCode);
        dopo = (await admin.GetFromJsonAsync<ClienteDto>(Admin(d.AziendaA, $"clienti/{c.Id}"), Json))!;
        Assert.Equal(villa.Id, Assert.Single(dopo.Indirizzi, i => i.Predefinito).Id);

        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync(Admin(d.AziendaA, $"indirizzi/{villa.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"indirizzi/{villa.Id}"),
            new { via = "Via Roma 12", cap = "20900", comune = "Monza", provincia = "MB", attivo = false })).StatusCode);
    }

    // --- 6.5 Visibilità per ruolo ---

    [Fact]
    public async Task Dto_operatore_senza_dati_fiscali_ne_distanze_e_admin_vietato()
    {
        var d = await _f.CreaDueAziendeAsync();
        await ImpostaSede(d.AdminA(), d.AziendaA);
        var c = await CreaCliente(d.AdminA(), d.AziendaA, Cliente(partitaIva: "12345678903"));
        var op = d.OperatoreA();

        var r = await op.GetAsync(Op(d.AziendaA, "clienti"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var testo = await r.Content.ReadAsStringAsync();
        foreach (var vietato in new[] { "partitaIva", "codiceFiscale", "distanzaKm", "addebitaTrasferta", "statoDistanza" })
            Assert.DoesNotContain(vietato, testo);
        var cliente = JsonDocument.Parse(testo).RootElement[0];
        Assert.Equal(c.Id, cliente.GetProperty("id").GetInt32());
        var ind = cliente.GetProperty("indirizzi")[0];
        foreach (var campo in new[] { "id", "etichetta", "indirizzoCompleto", "latitudine", "longitudine", "noteAccesso", "predefinito" })
            Assert.True(ind.TryGetProperty(campo, out _), campo);

        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync(Admin(d.AziendaA, "clienti"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PostAsync(Admin(d.AziendaA, $"indirizzi/{c.Indirizzi[0].Id}/ricalcola"), null)).StatusCode);
    }

    [Fact]
    public async Task Elenco_operatore_con_etag_e_solo_attivi()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var attivo = await CreaCliente(admin, d.AziendaA, Cliente("Attivo"));
        var spento = await CreaCliente(admin, d.AziendaA, Cliente("Spento"));
        await admin.PutAsJsonAsync(Admin(d.AziendaA, $"clienti/{spento.Id}"), new { tipo = "Privato", nome = "Spento", attivo = false });

        var op = d.OperatoreA();
        var r = await op.GetAsync(Op(d.AziendaA, "clienti"));
        var elenco = await Leggi<List<ClienteOperatoreDto>>(r);
        Assert.Equal(attivo.Id, Assert.Single(elenco).Id);

        var etag = r.Headers.ETag!;
        var req = new HttpRequestMessage(HttpMethod.Get, Op(d.AziendaA, "clienti"));
        req.Headers.IfNoneMatch.Add(etag);
        Assert.Equal(HttpStatusCode.NotModified, (await op.SendAsync(req)).StatusCode);
    }

    // --- 4.5 / 4.6 / 6.6 Suggerimenti, conferma, unione ---

    [Fact]
    public async Task Suggerimento_operatore_da_verificare_poi_confermato()
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.OperatoreA().PostAsJsonAsync(Op(d.AziendaA, "clienti"),
            new { nome = "Bar Centrale", indirizzo = Indirizzo("Piazza Duomo 1") });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var nuovo = await Leggi<ClienteOperatoreDto>(r);
        Assert.True(Assert.Single(nuovo.Indirizzi).Predefinito);

        var admin = d.AdminA();
        var daVerificare = (await admin.GetFromJsonAsync<List<ClienteDto>>(Admin(d.AziendaA, "clienti?daVerificare=true"), Json))!;
        Assert.Equal(nuovo.Id, Assert.Single(daVerificare).Id);

        r = await admin.PostAsync(Admin(d.AziendaA, $"clienti/{nuovo.Id}/conferma"), null);
        Assert.False((await Leggi<ClienteDto>(r)).DaVerificare);
        Assert.Empty((await admin.GetFromJsonAsync<List<ClienteDto>>(Admin(d.AziendaA, "clienti?daVerificare=true"), Json))!);

        // Un indirizzo suggerito dall'operatore rimette il cliente da verificare.
        r = await d.OperatoreA().PostAsJsonAsync(Op(d.AziendaA, $"clienti/{nuovo.Id}/indirizzi"), Indirizzo("Via Dante 4", "Magazzino"));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.True((await admin.GetFromJsonAsync<ClienteDto>(Admin(d.AziendaA, $"clienti/{nuovo.Id}"), Json))!.DaVerificare);
    }

    [Fact]
    public async Task Unione_sposta_gli_indirizzi_ed_elimina_il_suggerito()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var esistente = await CreaCliente(admin, d.AziendaA, Cliente("Giulia Verdi"));
        var r = await d.OperatoreA().PostAsJsonAsync(Op(d.AziendaA, "clienti"),
            new { nome = "Sig.ra Verdi", indirizzo = Indirizzo("Via Lungomare 3", "Casa al mare") });
        var suggerito = await Leggi<ClienteOperatoreDto>(r);

        r = await admin.PostAsync(Admin(d.AziendaA, $"clienti/{suggerito.Id}/unisci-a/{esistente.Id}"), null);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var unito = await Leggi<ClienteDto>(r);
        Assert.Equal(2, unito.Indirizzi.Count);
        Assert.Equal(esistente.Indirizzi[0].Id, Assert.Single(unito.Indirizzi, i => i.Predefinito).Id);
        Assert.Contains(unito.Indirizzi, i => i.Id == suggerito.Indirizzi[0].Id);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Admin(d.AziendaA, $"clienti/{suggerito.Id}"))).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsync(Admin(d.AziendaA, $"clienti/{esistente.Id}/unisci-a/{esistente.Id}"), null)).StatusCode);
    }

    // --- 6.7 Ricerca ---

    [Fact]
    public async Task Ricerca_senza_accenti_e_maiuscole_su_nome_comune_ed_etichetta()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var nicolo = await CreaCliente(admin, d.AziendaA, Cliente("Nicolò VERDI"));
        var cantu = await CreaCliente(admin, d.AziendaA, Cliente("Condominio Le Rose", indirizzi: Indirizzo("Via Milano 2", comune: "Cantù")));
        var etichetta = await CreaCliente(admin, d.AziendaA, Cliente("Mario Rossi", indirizzi: Indirizzo("Via Po 1", "Villa Verdì")));
        await CreaCliente(admin, d.AziendaA, Cliente("Altro"));

        async Task<List<int>> Cerca(string q) =>
            (await admin.GetFromJsonAsync<List<ClienteDto>>(Admin(d.AziendaA, $"clienti?q={Uri.EscapeDataString(q)}"), Json))!
                .Select(c => c.Id).Order().ToList();

        Assert.Equal(new[] { nicolo.Id, etichetta.Id }.Order(), await Cerca("verdi"));
        Assert.Equal([nicolo.Id], await Cerca("NICOLO"));
        Assert.Equal([cantu.Id], await Cerca("cantu"));
        Assert.Empty(await Cerca("50%"));
    }

    // --- 6.8 Isolamento tra aziende ---

    [Fact]
    public async Task Clienti_e_indirizzi_di_un_altra_azienda_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        var b = await CreaCliente(d.AdminB(), d.AziendaB, Cliente("Cliente di B"));
        var a = await CreaCliente(d.AdminA(), d.AziendaA, Cliente("Cliente di A"));
        var indB = b.Indirizzi[0].Id;
        var admin = d.AdminA();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Admin(d.AziendaA, $"clienti/{b.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"clienti/{b.Id}"),
            new { tipo = "Privato", nome = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync(Admin(d.AziendaA, $"clienti/{b.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync(Admin(d.AziendaA, $"clienti/{b.Id}/indirizzi"), Indirizzo())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await d.OperatoreA().PostAsJsonAsync(Op(d.AziendaA, $"clienti/{b.Id}/indirizzi"), Indirizzo())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"indirizzi/{indB}"), Indirizzo())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync(Admin(d.AziendaA, $"indirizzi/{indB}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"indirizzi/{indB}/distanza"), new { distanzaKm = 1m })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync(Admin(d.AziendaA, $"indirizzi/{indB}/ricalcola"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync(Admin(d.AziendaA, $"clienti/{a.Id}/unisci-a/{b.Id}"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync(Admin(d.AziendaA, $"clienti/{b.Id}/unisci-a/{a.Id}"), null)).StatusCode);

        var elencoOp = (await d.OperatoreA().GetFromJsonAsync<List<ClienteOperatoreDto>>(Op(d.AziendaA, "clienti"), Json))!;
        Assert.Equal(a.Id, Assert.Single(elencoOp).Id);
        Assert.Equal(a.Id, Assert.Single((await admin.GetFromJsonAsync<List<ClienteDto>>(Admin(d.AziendaA, "clienti"), Json))!).Id);
    }

    [Fact]
    public async Task Cambio_sede_ricalcola_solo_la_propria_azienda()
    {
        var d = await _f.CreaDueAziendeAsync();
        await ImpostaSede(d.AdminA(), d.AziendaA);
        await ImpostaSede(d.AdminB(), d.AziendaB);
        var a = await CreaCliente(d.AdminA(), d.AziendaA, Cliente("Di A"));
        await CreaCliente(d.AdminB(), d.AziendaB, Cliente("Di B"));

        var sedeB = await ImpostaSede(d.AdminB(), d.AziendaB, "Via Nuova 7");
        Assert.Equal(1, sedeB.DaRicalcolare);

        var esitoA = await Leggi<RicalcoloDto>(await Ricalcola(d.AdminA(), d.AziendaA, 20));
        Assert.Equal(new RicalcoloDto(0, 0), esitoA);
        var esitoB = await Leggi<RicalcoloDto>(await Ricalcola(d.AdminB(), d.AziendaB, 20));
        Assert.Equal(new RicalcoloDto(1, 0), esitoB);

        var indA = await _f.LeggiAsync(db => db.IndirizziClienti.IgnoreQueryFilters().SingleAsync(i => i.ClienteId == a.Id));
        Assert.Equal(a.Indirizzi[0].DistanzaKm, indA.DistanzaKm);
        Assert.Equal(a.Indirizzi[0].DistanzaCalcolataIl, indA.DistanzaCalcolataIl);
    }
}
