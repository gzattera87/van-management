using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

/// <summary>add-inserimento-rapido: suggerimenti, ultima visita, copia giornata, lavoro di squadra.</summary>
[Collection("pg")]
public class InserimentoRapidoTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string Admin(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/admin/{percorso}";
    private static string Op(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private static readonly DateOnly Oggi =
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome")).DateTime);
    private static readonly DateOnly Ieri = Oggi.AddDays(-1);

    /// <summary>
    /// Azienda A con Luca (operatore), i colleghi Marco e Ahmed, un dipendente che non registra ore e uno disattivato;
    /// attività, attrezzature, furgone e due clienti. L'azienda B ha le sue anagrafiche e un collega proprio.
    /// </summary>
    private sealed record Scenario(DueAziende D, int AziendaA, int AziendaB, HttpClient Admin, HttpClient Luca, int LucaId,
        HttpClient Marco, int MarcoId, HttpClient Ahmed, int AhmedId, int SenzaOreId, int DisattivatoId, int CollegaBId,
        int Tosatura, int Potatura, int Progettazione, int Decespugliatore, int Terriccio, int Furgone,
        int Cliente, int Villa, int Condominio, int CondominioInd, string EmailLuca);

    private async Task<Scenario> PreparaAsync()
    {
        var d = await _f.CreaDueAziendeAsync();
        var s = Guid.NewGuid().ToString("N")[..8];
        string marco = $"marco-{s}@test.it", ahmed = $"ahmed-{s}@test.it";
        await _f.SeedAsync(async db =>
        {
            Dipendente Nuovo(int azienda, string email, string nome, bool registraOre = true, bool attivo = true)
            {
                var x = AppFactory.NuovoDipendente(azienda, email, attivo: attivo);
                x.Nome = nome; x.RegistraOre = registraOre; x.CostoOrario = registraOre ? 30m : null;
                return x;
            }
            db.Dipendenti.AddRange(
                Nuovo(d.AziendaA, marco, "Marco"), Nuovo(d.AziendaA, ahmed, "Ahmed"),
                Nuovo(d.AziendaA, $"ufficio-{s}@test.it", "Paola", registraOre: false),
                Nuovo(d.AziendaA, $"ex-{s}@test.it", "Ex", attivo: false),
                Nuovo(d.AziendaB, $"collega-b-{s}@test.it", "Bruno"));
            await db.SaveChangesAsync();
            await db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.CostoOrario, 32.00m));
        });
        var ids = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB).ToDictionaryAsync(x => x.Email, x => x.Id));

        var admin = d.AdminA();
        async Task<int> Crea(string percorso, object corpo)
        {
            var r = await admin.PostAsJsonAsync(Admin(d.AziendaA, percorso), corpo);
            Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
            return (await Leggi<JsonElement>(r)).GetProperty("id").GetInt32();
        }
        var tosatura = await Crea("tipi-attivita", new { nome = "Tosatura prato" });
        var potatura = await Crea("tipi-attivita", new { nome = "Potatura siepi" });
        var progettazione = await Crea("tipi-attivita", new { nome = "Progettazione", tariffaOraria = 60m });
        var decespugliatore = await Crea("attrezzature", new { nome = "Decespugliatore", tipoCosto = "Orario", costo = 5.00m });
        var terriccio = await Crea("attrezzature", new { nome = "Terriccio", tipoCosto = "Unitario", costo = 8.00m, unitaMisuraId = await _f.UnitaIdAsync(d.AziendaA, "sacco") });
        var furgone = await Crea("mezzi", new { nome = "Furgone Ducato", costoKm = 0.45m });

        var r = await admin.PostAsJsonAsync(Admin(d.AziendaA, "clienti"), new
        {
            tipo = "Privato", nome = "Giulia Verdi",
            indirizzi = new object[] { new { etichetta = "Villa", via = "Via Roma 12", cap = "20900", comune = "Monza", provincia = "MB", predefinito = true } },
        });
        var cliente = await Leggi<ClienteDto>(r);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"indirizzi/{cliente.Indirizzi[0].Id}/distanza"), new { distanzaKm = 12.4m })).StatusCode);
        r = await admin.PostAsJsonAsync(Admin(d.AziendaA, "clienti"), new
        {
            tipo = "Condominio", nome = "Condominio Le Rose",
            indirizzi = new object[] { new { via = "Via Milano 2", cap = "20900", comune = "Monza", provincia = "MB" } },
        });
        var condominio = await Leggi<ClienteDto>(r);

        return new Scenario(d, d.AziendaA, d.AziendaB, admin, d.OperatoreA(), ids[d.EmailOperatoreA],
            _f.Client("uid-" + marco, marco), ids[marco], _f.Client("uid-" + ahmed, ahmed), ids[ahmed],
            ids[$"ufficio-{s}@test.it"], ids[$"ex-{s}@test.it"], ids[$"collega-b-{s}@test.it"],
            tosatura, potatura, progettazione, decespugliatore, terriccio, furgone,
            cliente.Id, cliente.Indirizzi[0].Id, condominio.Id, condominio.Indirizzi[0].Id, d.EmailOperatoreA);
    }

    private static Dictionary<string, object?> Corpo(Scenario x, DateOnly data, int? cliente = null, int? indirizzo = null,
        int? mezzo = -1, object[]? attivita = null, object[]? attrezzature = null, int[]? colleghi = null, string? note = "Cancello verde")
        => new()
        {
            ["data"] = data.ToString("yyyy-MM-dd"),
            ["clienteId"] = cliente ?? x.Cliente,
            ["indirizzoClienteId"] = indirizzo ?? x.Villa,
            ["mezzoId"] = mezzo == -1 ? x.Furgone : mezzo,
            ["note"] = note,
            ["attivita"] = attivita ?? [new { tipoAttivitaId = x.Tosatura, minuti = 180 }],
            ["attrezzature"] = attrezzature ?? [new { attrezzaturaId = x.Decespugliatore, quantita = 1m }],
            ["colleghiIds"] = colleghi,
        };

    private static async Task<InterventoDto> Registra(HttpClient c, int azienda, object corpo)
    {
        var r = await c.PostAsJsonAsync(Op(azienda, "interventi"), corpo);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<InterventoDto>(r);
    }

    private static Task<List<PropostaDto>> Proposte(HttpClient c, int azienda, DateOnly? data = null)
        => c.GetFromJsonAsync<List<PropostaDto>>(Op(azienda, data is { } d ? $"proposte?data={d:yyyy-MM-dd}" : "proposte"), Json)!;

    private static async Task<JsonElement> Errori(HttpResponseMessage r)
    {
        Assert.True(r.StatusCode == HttpStatusCode.BadRequest, await r.Content.ReadAsStringAsync());
        return (await Leggi<JsonElement>(r)).GetProperty("errors");
    }

    // --- 3.1 Suggerimenti ---

    [Fact]
    public async Task Suggerimenti_recenti_distinti_e_ordinati_frequenti_sugli_ultimi_60_giorni()
    {
        var x = await PreparaAsync();
        // Fuori dalla finestra di 60 giorni: Progettazione tre volte e il terriccio non devono contare.
        for (var n = 0; n < 3; n++)
            await Registra(x.Luca, x.AziendaA, Corpo(x, Oggi.AddDays(-70 - n), attivita: [new { tipoAttivitaId = x.Progettazione, minuti = 60 }],
                attrezzature: [new { attrezzaturaId = x.Terriccio, quantita = 1m }]));
        await Registra(x.Luca, x.AziendaA, Corpo(x, Oggi.AddDays(-4)));
        await Registra(x.Luca, x.AziendaA, Corpo(x, Oggi.AddDays(-3), cliente: x.Condominio, indirizzo: x.CondominioInd, mezzo: null,
            attivita: [new { tipoAttivitaId = x.Potatura, minuti = 60 }, new { tipoAttivitaId = x.Tosatura, minuti = 60 }]));
        await Registra(x.Luca, x.AziendaA, Corpo(x, Oggi.AddDays(-2)));
        // L'ultimo intervento è senza mezzo: si propone comunque l'ultimo mezzo usato.
        await Registra(x.Luca, x.AziendaA, Corpo(x, Ieri, mezzo: null, attrezzature: []));
        // Interventi di un collega: non contano per Luca.
        await Registra(x.Marco, x.AziendaA, Corpo(x, Ieri, attivita: [new { tipoAttivitaId = x.Progettazione, minuti = 60 }]));

        var s = (await x.Luca.GetFromJsonAsync<SuggerimentiDto>(Op(x.AziendaA, "interventi/suggerimenti"), Json))!;
        Assert.Equal([(x.Villa, Ieri), (x.CondominioInd, Oggi.AddDays(-3))],
            s.IndirizziRecenti.Select(r => (r.IndirizzoClienteId, r.Data)));
        Assert.Equal(x.Cliente, s.IndirizziRecenti[0].ClienteId);
        Assert.Equal([x.Tosatura, x.Potatura], s.AttivitaFrequenti);
        Assert.Equal([x.Decespugliatore], s.AttrezzatureFrequenti);
        Assert.Equal(x.Furgone, s.UltimoMezzoId);

        // Nuovo dipendente senza storico: nessun suggerimento, nessun mezzo.
        var vuoti = (await x.Ahmed.GetFromJsonAsync<SuggerimentiDto>(Op(x.AziendaA, "interventi/suggerimenti"), Json))!;
        Assert.Empty(vuoti.IndirizziRecenti);
        Assert.Empty(vuoti.AttivitaFrequenti);
        Assert.Empty(vuoti.AttrezzatureFrequenti);
        Assert.Null(vuoti.UltimoMezzoId);
    }

    [Fact]
    public async Task Suggerimenti_ignorano_le_anagrafiche_disattivate()
    {
        var x = await PreparaAsync();
        await Registra(x.Luca, x.AziendaA, Corpo(x, Ieri, attrezzature: [new { attrezzaturaId = x.Terriccio, quantita = 2m }]));
        // In uso: la DELETE le disattiva.
        Assert.True((await x.Admin.DeleteAsync(Admin(x.AziendaA, $"attrezzature/{x.Terriccio}"))).IsSuccessStatusCode);
        Assert.True((await x.Admin.DeleteAsync(Admin(x.AziendaA, $"mezzi/{x.Furgone}"))).IsSuccessStatusCode);

        var s = (await x.Luca.GetFromJsonAsync<SuggerimentiDto>(Op(x.AziendaA, "interventi/suggerimenti"), Json))!;
        Assert.Empty(s.AttrezzatureFrequenti);
        Assert.Null(s.UltimoMezzoId);
        Assert.Equal([x.Tosatura], s.AttivitaFrequenti);
    }

    [Fact]
    public async Task Ultima_visita_del_dipendente_nell_indirizzo_o_204()
    {
        var x = await PreparaAsync();
        await Registra(x.Luca, x.AziendaA, Corpo(x, Oggi.AddDays(-9), attivita: [new { tipoAttivitaId = x.Potatura, minuti = 60 }]));
        var ultima = await Registra(x.Luca, x.AziendaA, Corpo(x, Oggi.AddDays(-7),
            attivita: [new { tipoAttivitaId = x.Tosatura, minuti = 180 }], attrezzature: [new { attrezzaturaId = x.Decespugliatore, quantita = 1m }]));
        // Un collega è passato dopo: non conta.
        await Registra(x.Marco, x.AziendaA, Corpo(x, Ieri));

        var v = (await x.Luca.GetFromJsonAsync<InterventoDto>(Op(x.AziendaA, $"interventi/ultima-visita?indirizzoClienteId={x.Villa}"), Json))!;
        Assert.Equal(ultima.Id, v.Id);
        Assert.Equal(x.Furgone, v.MezzoId);
        Assert.Equal(180, v.Attivita.Single().Minuti);

        var r = await x.Luca.GetAsync(Op(x.AziendaA, $"interventi/ultima-visita?indirizzoClienteId={x.CondominioInd}"));
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
    }

    // --- 3.2 Copia giornata ---

    [Fact]
    public async Task Copia_giornata_copia_solo_i_propri_interventi_senza_note()
    {
        var x = await PreparaAsync();
        var giorno = Oggi.AddDays(-3);
        await Registra(x.Luca, x.AziendaA, Corpo(x, giorno, colleghi: [x.MarcoId]));
        await Registra(x.Luca, x.AziendaA, Corpo(x, giorno, cliente: x.Condominio, indirizzo: x.CondominioInd, mezzo: null,
            attivita: [new { tipoAttivitaId = x.Potatura, minuti = 90, descrizione = "lauro" }],
            attrezzature: [new { attrezzaturaId = x.Terriccio, quantita = 3m }]));
        // Interventi di un altro dipendente nella stessa giornata: non si copiano.
        await Registra(x.Marco, x.AziendaA, Corpo(x, giorno));

        // Il corpo con un dipendente diverso non conta: si copia sempre chi chiede.
        var r = await x.Luca.PostAsJsonAsync(Op(x.AziendaA, "interventi/copia-giornata"),
            new { daData = giorno.ToString("yyyy-MM-dd"), aData = Oggi.ToString("yyyy-MM-dd"), dipendenteId = x.MarcoId });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        Assert.Equal(2, (await Leggi<CopiaGiornataDto>(r)).Creati);

        var oggi = (await x.Luca.GetFromJsonAsync<List<InterventoDto>>(Op(x.AziendaA, $"interventi?dal={Oggi:yyyy-MM-dd}"), Json))!;
        Assert.Equal(2, oggi.Count);
        Assert.All(oggi, i => Assert.Null(i.Note));
        Assert.All(oggi, i => Assert.Empty(i.ColleghiIds));
        Assert.Equal(270, oggi.Sum(i => i.MinutiTotali));
        Assert.Equal(x.Furgone, oggi[0].MezzoId);
        Assert.Null(oggi[1].MezzoId);
        Assert.Equal("lauro", oggi[1].Attivita.Single().Descrizione);
        Assert.Equal(3m, oggi[1].Attrezzature.Single().Quantita);
        Assert.Empty((await x.Marco.GetFromJsonAsync<List<InterventoDto>>(Op(x.AziendaA, $"interventi?dal={Oggi:yyyy-MM-dd}"), Json))!);

        // Importi ricalcolati dal server come per un nuovo intervento.
        var adm = (await x.Admin.GetFromJsonAsync<PaginaInterventiDto>(Admin(x.AziendaA, $"interventi?anno={Oggi.Year}&mese={Oggi.Month}&dipendenteId={x.LucaId}"), Json))!;
        var copia = adm.Elementi.Single(i => i.Data == Oggi && i.MezzoId != null);
        Assert.Equal(11.16m, copia.ImportoTrasferta);
    }

    [Fact]
    public async Task Copia_giornata_annullata_se_un_anagrafica_e_disattivata()
    {
        var x = await PreparaAsync();
        var giorno = Oggi.AddDays(-3);
        await Registra(x.Luca, x.AziendaA, Corpo(x, giorno));
        await Registra(x.Luca, x.AziendaA, Corpo(x, giorno, attrezzature: [new { attrezzaturaId = x.Terriccio, quantita = 1m }]));
        Assert.True((await x.Admin.DeleteAsync(Admin(x.AziendaA, $"attrezzature/{x.Terriccio}"))).IsSuccessStatusCode);

        var r = await x.Luca.PostAsJsonAsync(Op(x.AziendaA, "interventi/copia-giornata"),
            new { daData = giorno.ToString("yyyy-MM-dd"), aData = Oggi.ToString("yyyy-MM-dd") });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("disattivata", await r.Content.ReadAsStringAsync());
        Assert.Empty((await x.Luca.GetFromJsonAsync<List<InterventoDto>>(Op(x.AziendaA, $"interventi?dal={Oggi:yyyy-MM-dd}"), Json))!);
    }

    [Fact]
    public async Task Copia_giornata_rifiutata_verso_un_mese_non_modificabile_futuro_o_senza_interventi()
    {
        var x = await PreparaAsync();
        var lun3 = new DateOnly(2025, 11, 3);
        await Registra(x.Luca, x.AziendaA, Corpo(x, lun3));
        Assert.Equal(HttpStatusCode.OK, (await x.Admin.PostAsJsonAsync(Admin(x.AziendaA, "periodi/2025/11/avvia-verifica"), new { })).StatusCode);

        var r = await x.Luca.PostAsJsonAsync(Op(x.AziendaA, "interventi/copia-giornata"), new { daData = "2025-11-03", aData = "2025-11-12" });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(1, await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().CountAsync(i => i.DipendenteId == x.LucaId)));

        r = await x.Luca.PostAsJsonAsync(Op(x.AziendaA, "interventi/copia-giornata"),
            new { daData = "2025-11-03", aData = Oggi.AddDays(1).ToString("yyyy-MM-dd") });
        Assert.True((await Errori(r)).TryGetProperty("aData", out _));
        r = await x.Luca.PostAsJsonAsync(Op(x.AziendaA, "interventi/copia-giornata"),
            new { daData = Ieri.ToString("yyyy-MM-dd"), aData = Oggi.ToString("yyyy-MM-dd") });
        Assert.True((await Errori(r)).TryGetProperty("daData", out _));
        r = await x.Luca.PostAsJsonAsync(Op(x.AziendaA, "interventi/copia-giornata"),
            new { daData = Ieri.ToString("yyyy-MM-dd"), aData = Ieri.ToString("yyyy-MM-dd") });
        Assert.True((await Errori(r)).TryGetProperty("aData", out _));
    }

    // --- 3.3 Proposte ---

    [Fact]
    public async Task Squadra_proposte_creazione_conferma_senza_mezzo_conferma_modificata_e_ignora()
    {
        var x = await PreparaAsync();
        var origine = await Registra(x.Luca, x.AziendaA, Corpo(x, Ieri, colleghi: [x.MarcoId, x.AhmedId]));
        Assert.Equal([x.MarcoId, x.AhmedId], origine.ColleghiIds);

        var perMarco = Assert.Single(await Proposte(x.Marco, x.AziendaA, Ieri));
        Assert.Equal("Nome Cognome", perMarco.Mittente);
        Assert.Equal("Giulia Verdi", perMarco.ClienteNome);
        Assert.Equal(180, perMarco.MinutiTotali);
        Assert.True(perMarco.Confermabile);
        Assert.Empty(await Proposte(x.Marco, x.AziendaA, Oggi));
        Assert.Empty(await Proposte(x.Luca, x.AziendaA));

        // Conferma con un tocco: stesse attività e durate, nessun mezzo né attrezzatura, quindi nessuna trasferta.
        var r = await x.Marco.PostAsync(Op(x.AziendaA, $"proposte/{perMarco.Id}/conferma"), null);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        var diMarco = await Leggi<InterventoDto>(r);
        Assert.Null(diMarco.MezzoId);
        Assert.Empty(diMarco.Attrezzature);
        Assert.Equal(180, diMarco.MinutiTotali);
        Assert.Null(diMarco.Note);
        var adm = (await x.Admin.GetFromJsonAsync<InterventoAdminDto>(Admin(x.AziendaA, $"interventi/{diMarco.Id}"), Json))!;
        Assert.Equal(x.MarcoId, adm.DipendenteId);
        Assert.Equal(x.MarcoId, adm.CreatoDaId);
        Assert.Equal(0m, adm.ImportoTrasferta);
        Assert.Equal(96.00m, adm.ImportoTotale);
        Assert.Empty(await Proposte(x.Marco, x.AziendaA));
        Assert.Equal(HttpStatusCode.Conflict, (await x.Marco.PostAsync(Op(x.AziendaA, $"proposte/{perMarco.Id}/conferma"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await x.Marco.PostAsync(Op(x.AziendaA, $"proposte/{perMarco.Id}/ignora"), null)).StatusCode);
        var stato = await _f.LeggiAsync(db => db.ProposteInterventi.IgnoreQueryFilters().SingleAsync(p => p.Id == perMarco.Id));
        Assert.Equal(StatoProposta.Confermata, stato.Stato);
        Assert.Equal(diMarco.Id, stato.InterventoCreatoId);

        // Ahmed è arrivato dopo: riduce la durata a 2 h prima di confermare.
        var perAhmed = Assert.Single(await Proposte(x.Ahmed, x.AziendaA));
        r = await x.Ahmed.PostAsJsonAsync(Op(x.AziendaA, $"proposte/{perAhmed.Id}/conferma"),
            new { attivita = new[] { new { tipoAttivitaId = x.Tosatura, minuti = 120 } } });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        Assert.Equal(120, (await Leggi<InterventoDto>(r)).MinutiTotali);

        // Ignora: la proposta non compare più.
        var altro = await Registra(x.Luca, x.AziendaA, Corpo(x, Oggi, colleghi: [x.MarcoId]));
        var nuova = Assert.Single(await Proposte(x.Marco, x.AziendaA, Oggi));
        Assert.Equal(HttpStatusCode.NoContent, (await x.Marco.PostAsync(Op(x.AziendaA, $"proposte/{nuova.Id}/ignora"), null)).StatusCode);
        Assert.Empty(await Proposte(x.Marco, x.AziendaA));
        Assert.Equal([x.MarcoId], altro.ColleghiIds);
    }

    [Fact]
    public async Task Proposta_di_un_altro_destinatario_404_e_righe_modificate_validate()
    {
        var x = await PreparaAsync();
        await Registra(x.Luca, x.AziendaA, Corpo(x, Ieri, colleghi: [x.MarcoId]));
        var p = Assert.Single(await Proposte(x.Marco, x.AziendaA));

        Assert.Equal(HttpStatusCode.NotFound, (await x.Ahmed.PostAsync(Op(x.AziendaA, $"proposte/{p.Id}/conferma"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await x.Ahmed.PostAsync(Op(x.AziendaA, $"proposte/{p.Id}/ignora"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await x.Luca.PostAsync(Op(x.AziendaA, $"proposte/{p.Id}/conferma"), null)).StatusCode);

        var r = await x.Marco.PostAsJsonAsync(Op(x.AziendaA, $"proposte/{p.Id}/conferma"),
            new { attivita = new[] { new { tipoAttivitaId = x.Tosatura, minuti = 0 } } });
        await Errori(r);
        r = await x.Marco.PostAsJsonAsync(Op(x.AziendaA, $"proposte/{p.Id}/conferma"), new { attivita = Array.Empty<object>() });
        await Errori(r);
        Assert.Single(await Proposte(x.Marco, x.AziendaA));
    }

    [Fact]
    public async Task Modifica_dell_intervento_aggiunge_e_toglie_le_proposte_in_attesa()
    {
        var x = await PreparaAsync();
        var i = await Registra(x.Luca, x.AziendaA, Corpo(x, Ieri, colleghi: [x.MarcoId, x.AhmedId]));
        var perMarco = Assert.Single(await Proposte(x.Marco, x.AziendaA));
        Assert.Equal(HttpStatusCode.Created, (await x.Marco.PostAsync(Op(x.AziendaA, $"proposte/{perMarco.Id}/conferma"), null)).StatusCode);

        // Senza colleghiIds le proposte restano come sono.
        var r = await x.Luca.PutAsJsonAsync(Op(x.AziendaA, $"interventi/{i.Id}"), Corpo(x, Ieri, colleghi: null));
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        Assert.Equal([x.MarcoId, x.AhmedId], (await Leggi<InterventoDto>(r)).ColleghiIds);

        // Tolti entrambi: quella di Ahmed (in attesa) sparisce, quella di Marco (confermata) resta.
        r = await x.Luca.PutAsJsonAsync(Op(x.AziendaA, $"interventi/{i.Id}"), Corpo(x, Ieri, colleghi: []));
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        Assert.Equal([x.MarcoId], (await Leggi<InterventoDto>(r)).ColleghiIds);
        Assert.Empty(await Proposte(x.Ahmed, x.AziendaA));

        // Aggiunto di nuovo: nuova proposta in attesa.
        r = await x.Luca.PutAsJsonAsync(Op(x.AziendaA, $"interventi/{i.Id}"), Corpo(x, Ieri, colleghi: [x.MarcoId, x.AhmedId]));
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        Assert.Single(await Proposte(x.Ahmed, x.AziendaA));
    }

    // --- 3.4 Eliminazione dell'origine ---

    [Fact]
    public async Task Eliminazione_dell_origine_annulla_le_proposte_e_lascia_gli_interventi_confermati()
    {
        var x = await PreparaAsync();
        var i = await Registra(x.Luca, x.AziendaA, Corpo(x, Ieri, colleghi: [x.MarcoId, x.AhmedId]));
        var perAhmed = Assert.Single(await Proposte(x.Ahmed, x.AziendaA));
        var r = await x.Ahmed.PostAsync(Op(x.AziendaA, $"proposte/{perAhmed.Id}/conferma"), null);
        var diAhmed = await Leggi<InterventoDto>(r);

        Assert.Equal(HttpStatusCode.NoContent, (await x.Luca.DeleteAsync(Op(x.AziendaA, $"interventi/{i.Id}"))).StatusCode);
        Assert.Empty(await Proposte(x.Marco, x.AziendaA));
        Assert.Equal(0, await _f.LeggiAsync(db => db.ProposteInterventi.IgnoreQueryFilters().CountAsync(p => p.InterventoOrigineId == i.Id)));
        Assert.Equal(HttpStatusCode.OK, (await x.Ahmed.GetAsync(Op(x.AziendaA, $"interventi/{diAhmed.Id}"))).StatusCode);

        // L'intervento confermato eliminato a sua volta non lascia riferimenti pendenti.
        var j = await Registra(x.Luca, x.AziendaA, Corpo(x, Ieri.AddDays(-1), colleghi: [x.AhmedId]));
        var p = Assert.Single(await Proposte(x.Ahmed, x.AziendaA));
        var creato = await Leggi<InterventoDto>(await x.Ahmed.PostAsync(Op(x.AziendaA, $"proposte/{p.Id}/conferma"), null));
        Assert.Equal(HttpStatusCode.NoContent, (await x.Ahmed.DeleteAsync(Op(x.AziendaA, $"interventi/{creato.Id}"))).StatusCode);
        var dopo = await _f.LeggiAsync(db => db.ProposteInterventi.IgnoreQueryFilters().SingleAsync(q => q.InterventoOrigineId == j.Id));
        Assert.Null(dopo.InterventoCreatoId);
    }

    // --- 3.5 Colleghi non validi ---

    [Fact]
    public async Task Collega_senza_ore_disattivato_se_stesso_o_inesistente_400()
    {
        var x = await PreparaAsync();
        foreach (var id in new[] { x.SenzaOreId, x.DisattivatoId, x.LucaId, 999999 })
        {
            var r = await x.Luca.PostAsJsonAsync(Op(x.AziendaA, "interventi"), Corpo(x, Ieri, colleghi: [id]));
            Assert.True((await Errori(r)).TryGetProperty("colleghiIds", out _));
        }
        Assert.Equal(0, await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().CountAsync(i => i.DipendenteId == x.LucaId)));
    }

    // --- 1.8 / 1.9 Stato del mese e anomalia ---

    [Fact]
    public async Task Proposta_non_confermabile_in_un_mese_non_modificabile_e_anomalia_ignorabile()
    {
        var x = await PreparaAsync();
        var lun3 = new DateOnly(2025, 11, 3);
        var origine = await Registra(x.Luca, x.AziendaA, Corpo(x, lun3, colleghi: [x.MarcoId]));
        Assert.Equal(HttpStatusCode.OK, (await x.Admin.PostAsJsonAsync(Admin(x.AziendaA, "periodi/2025/11/avvia-verifica"), new { })).StatusCode);

        var p = Assert.Single(await Proposte(x.Marco, x.AziendaA));
        Assert.False(p.Confermabile);
        Assert.Equal(HttpStatusCode.Conflict, (await x.Marco.PostAsync(Op(x.AziendaA, $"proposte/{p.Id}/conferma"), null)).StatusCode);

        var periodo = (await x.Admin.GetFromJsonAsync<PeriodoDto>(Admin(x.AziendaA, "periodi/2025/11"), Json))!;
        var anomalia = Assert.Single(periodo.Anomalie, a => a.Tipo == TipoAnomalia.PropostaInAttesa);
        Assert.Equal($"PropostaInAttesa:{p.Id}", anomalia.Chiave);
        Assert.False(anomalia.Bloccante);
        Assert.Equal(x.MarcoId, anomalia.DipendenteId);
        Assert.Equal([origine.Id], anomalia.InterventiIds);
        Assert.Contains("Marco", anomalia.Descrizione);

        var r = await x.Admin.PostAsync(Admin(x.AziendaA, $"periodi/2025/11/anomalie/{anomalia.Chiave}/ignora"), null);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        periodo = (await x.Admin.GetFromJsonAsync<PeriodoDto>(Admin(x.AziendaA, "periodi/2025/11"), Json))!;
        Assert.DoesNotContain(periodo.Anomalie, a => a.Tipo == TipoAnomalia.PropostaInAttesa);
    }

    // --- 3.8 Isolamento ---

    [Fact]
    public async Task Proposte_colleghi_e_suggerimenti_limitati_all_azienda_corrente()
    {
        var x = await PreparaAsync();
        // Collega di un'altra azienda: 400.
        var r = await x.Luca.PostAsJsonAsync(Op(x.AziendaA, "interventi"), Corpo(x, Ieri, colleghi: [x.CollegaBId]));
        Assert.True((await Errori(r)).TryGetProperty("colleghiIds", out _));

        // Cataloghi: solo colleghi dell'azienda corrente, attivi e con ore, escluso sé stesso; solo id, nome e cognome.
        var adminId = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(d => d.Email == x.D.EmailAdminA).Select(d => d.Id).FirstAsync());
        var cat = await x.Luca.GetFromJsonAsync<JsonElement>(Op(x.AziendaA, "cataloghi"), Json);
        var colleghi = cat.GetProperty("colleghi").EnumerateArray().ToList();
        Assert.Equal(new[] { adminId, x.MarcoId, x.AhmedId }.Order(), colleghi.Select(c => c.GetProperty("id").GetInt32()).Order());
        Assert.All(colleghi, c => Assert.Equal(["id", "nome", "cognome"], c.EnumerateObject().Select(p => p.Name)));

        // Luca è anche dipendente dell'azienda B: lì non vede proposte né suggerimenti dell'azienda A.
        await _f.SeedAsync(async db =>
        {
            db.Dipendenti.Add(AppFactory.NuovoDipendente(x.AziendaB, x.EmailLuca));
            await db.SaveChangesAsync();
        });
        await Registra(x.Marco, x.AziendaA, Corpo(x, Ieri, colleghi: [x.LucaId]));
        await Registra(x.Luca, x.AziendaA, Corpo(x, Ieri, colleghi: [x.MarcoId]));
        Assert.Single(await Proposte(x.Luca, x.AziendaA));
        Assert.Empty(await Proposte(x.Luca, x.AziendaB));
        var sB = (await x.Luca.GetFromJsonAsync<SuggerimentiDto>(Op(x.AziendaB, "interventi/suggerimenti"), Json))!;
        Assert.Empty(sB.IndirizziRecenti);
        Assert.Empty(sB.AttivitaFrequenti);
        Assert.Null(sB.UltimoMezzoId);

        // Un id di proposta dell'azienda A chiamato dall'azienda B: 404.
        var p = Assert.Single(await Proposte(x.Luca, x.AziendaA));
        Assert.Equal(HttpStatusCode.NotFound, (await x.Luca.PostAsync(Op(x.AziendaB, $"proposte/{p.Id}/conferma"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await x.Luca.PostAsync(Op(x.AziendaB, $"proposte/{p.Id}/ignora"), null)).StatusCode);
    }
}
