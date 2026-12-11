using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;
using static Rapportini.Tests.ScenarioListaLavori;

namespace Rapportini.Tests;

/// <summary>register-activity: le ore registrate dai lavori collegati chiudono le voci della lista lavori. "Oggi" è venerdì 11 dicembre 2026.</summary>
[Collection("pg")]
public class ChiusuraLavoriTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly DateOnly Oggi = new(2026, 12, 11);
    private static readonly DateOnly Lunedi = new(2026, 12, 14);

    private readonly FakeTimeProvider _orologio = new(new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero));
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg, orologio: _orologio);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private Task<ScenarioListaLavori> PreparaAsync() => ScenarioListaLavori.PreparaAsync(_f);

    private static Task<List<LavoroDaFareDto>> Elenco(ScenarioListaLavori x, string query = "")
        => x.Admin.GetFromJsonAsync<List<LavoroDaFareDto>>(x.A("lista-lavori" + query), Json)!;

    private static async Task ImpostaModalita(ScenarioListaLavori x, ModalitaChiusuraLavori modalita, HttpClient? admin = null, int? azienda = null)
    {
        var url = Url(azienda ?? x.AziendaA, "impostazioni");
        var c = admin ?? x.Admin;
        var imp = (await c.GetFromJsonAsync<ImpostazioniDto>(url, Json))!;
        var r = await c.PutAsJsonAsync(url, imp with { ModalitaChiusuraLavori = modalita }, Json);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
    }

    /// <summary>L'assegnato registra con "Registra" l'intervento del lavoro, di <paramref name="ore"/> ore.</summary>
    private static async Task<int> Registra(ScenarioListaLavori x, HttpClient chi, int dipendenteId, int? lavoroId, int ore)
    {
        var corpo = new Dictionary<string, object?>
        {
            ["dipendenteId"] = chi == x.Luca ? null : dipendenteId,
            ["data"] = Oggi.ToString("yyyy-MM-dd"),
            ["clienteId"] = x.Cliente,
            ["indirizzoClienteId"] = x.Villa,
            ["attivita"] = new object[] { new { tipoAttivitaId = x.Potatura, minuti = ore * 60 } },
            ["lavoroPianificatoId"] = lavoroId,
            ["chiaveClient"] = Guid.NewGuid(),
        };
        var r = await chi.PostAsJsonAsync($"/api/v1/aziende/{x.AziendaA}/interventi", corpo);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return (await Leggi<JsonElement>(r)).GetProperty("id").GetInt32();
    }

    private static async Task<LavoroDaFareDto> Azione(ScenarioListaLavori x, int voce, string azione)
    {
        var r = await x.Admin.PostAsync(x.A($"lista-lavori/{voce}/{azione}"), null);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return await Leggi<LavoroDaFareDto>(r);
    }

    // --- Impostazioni ---

    [Fact]
    public async Task Modalita_predefinita_totale_passaggio_a_parziale_e_campo_facoltativo()
    {
        var x = await PreparaAsync();
        var url = Url(x.AziendaA, "impostazioni");
        var imp = (await x.Admin.GetFromJsonAsync<ImpostazioniDto>(url, Json))!;
        Assert.Equal(ModalitaChiusuraLavori.Totale, imp.ModalitaChiusuraLavori);

        await ImpostaModalita(x, ModalitaChiusuraLavori.Parziale);
        Assert.Equal(ModalitaChiusuraLavori.Parziale, (await x.Admin.GetFromJsonAsync<ImpostazioniDto>(url, Json))!.ModalitaChiusuraLavori);

        // Un client che non conosce il campo non lo cambia.
        var vecchio = await x.Admin.PutAsJsonAsync(url, imp with { ModalitaChiusuraLavori = null, CostoKmPredefinito = 0.5m }, Json);
        Assert.Equal(HttpStatusCode.OK, vecchio.StatusCode);
        Assert.Equal(ModalitaChiusuraLavori.Parziale, (await Leggi<ImpostazioniDto>(vecchio)).ModalitaChiusuraLavori);

        // Indipendente tra le aziende.
        Assert.Equal(ModalitaChiusuraLavori.Totale,
            (await x.AdminB.GetFromJsonAsync<ImpostazioniDto>(Url(x.AziendaB, "impostazioni"), Json))!.ModalitaChiusuraLavori);
    }

    [Fact]
    public async Task Modalita_non_ammessa_operatore_e_utente_di_altra_azienda()
    {
        var x = await PreparaAsync();
        var url = Url(x.AziendaA, "impostazioni");
        var imp = (await x.Admin.GetFromJsonAsync<ImpostazioniDto>(url, Json))!;

        var non = await x.Admin.PutAsJsonAsync(url, imp with { ModalitaChiusuraLavori = (ModalitaChiusuraLavori)3 }, Json);
        await Rifiutata(non, "modalitaChiusuraLavori");
        var testo = await x.Admin.PutAsync(url, JsonContent.Create(new { imp.RagioneSociale, imp.CostoKmPredefinito, imp.AliquotaIva,
            imp.ArrotondamentoMinuti, imp.ContaAndataRitorno, imp.OreGiornata, modalitaChiusuraLavori = "Mista" }));
        Assert.Equal(HttpStatusCode.BadRequest, testo.StatusCode);
        Assert.Equal(ModalitaChiusuraLavori.Totale, (await x.Admin.GetFromJsonAsync<ImpostazioniDto>(url, Json))!.ModalitaChiusuraLavori);

        var operatore = await x.Luca.PutAsJsonAsync(url, imp with { ModalitaChiusuraLavori = ModalitaChiusuraLavori.Parziale }, Json);
        Assert.Equal(HttpStatusCode.Forbidden, operatore.StatusCode);
        var altra = await x.AdminB.PutAsJsonAsync(url, imp with { ModalitaChiusuraLavori = ModalitaChiusuraLavori.Parziale }, Json);
        Assert.Equal(HttpStatusCode.NotFound, altra.StatusCode);
        Assert.Equal(ModalitaChiusuraLavori.Totale, (await x.Admin.GetFromJsonAsync<ImpostazioniDto>(url, Json))!.ModalitaChiusuraLavori);

        var cataloghi = await x.Luca.GetStringAsync($"/api/v1/aziende/{x.AziendaA}/cataloghi");
        Assert.DoesNotContain("modalita", cataloghi, StringComparison.OrdinalIgnoreCase);
    }

    // --- Ore registrate ---

    [Fact]
    public async Task Ore_registrate_dai_lavori_collegati_di_squadra_e_non_dagli_altri_interventi()
    {
        var x = await PreparaAsync();
        await ImpostaModalita(x, ModalitaChiusuraLavori.Parziale);
        var voce = await x.CreaVoce(x.Voce(20));
        var lavoro = await x.Pianifica(x.Lavoro(Oggi, voce.Id, 240, dipendenti: [x.LucaId, x.MarcoId]));

        // Un intervento dello stesso cliente non collegato al lavoro non conta.
        await Registra(x, x.Luca, x.LucaId, null, 2);
        Assert.Equal((0, 480), ((await x.LeggiVoce(voce.Id)).MinutiRegistrati, (await x.LeggiVoce(voce.Id)).MinutiPianificati));

        // Luca svolge 5 h su 4 previste: le sue 4 h previste escono dal pianificato, restano quelle di Marco.
        var intervento = await Registra(x, x.Luca, x.LucaId, lavoro.Id, 5);
        var v = await x.LeggiVoce(voce.Id);
        Assert.Equal((300, 240, 660, StatoLavoroDaFare.Parziale), (v.MinutiRegistrati, v.MinutiPianificati, v.MinutiResidui, v.Stato));

        // Marco conferma la sua parte con 3 h: la voce ha 8 h registrate.
        var emailMarco = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == x.MarcoId).Select(d => d.Email).FirstAsync());
        var marco = _f.Client("uid-" + emailMarco, emailMarco);
        await Registra(x, marco, x.MarcoId, lavoro.Id, 3);
        v = await x.LeggiVoce(voce.Id);
        Assert.Equal((480, 0, 720), (v.MinutiRegistrati, v.MinutiPianificati, v.MinutiResidui));

        // Correzione della durata: 5 h diventano 4 h.
        var corretto = await x.Luca.PutAsJsonAsync($"/api/v1/aziende/{x.AziendaA}/interventi/{intervento}", new Dictionary<string, object?>
        {
            ["data"] = Oggi.ToString("yyyy-MM-dd"), ["clienteId"] = x.Cliente, ["indirizzoClienteId"] = x.Villa,
            ["attivita"] = new object[] { new { tipoAttivitaId = x.Potatura, minuti = 240 } }, ["lavoroPianificatoId"] = lavoro.Id,
        });
        Assert.True(corretto.IsSuccessStatusCode, await corretto.Content.ReadAsStringAsync());
        Assert.Equal(420, (await x.LeggiVoce(voce.Id)).MinutiRegistrati);

        // Eliminato: non conta più (e l'assegnazione torna da svolgere).
        var eliminato = await x.Luca.DeleteAsync($"/api/v1/aziende/{x.AziendaA}/interventi/{intervento}");
        Assert.True(eliminato.IsSuccessStatusCode, await eliminato.Content.ReadAsStringAsync());
        v = await x.LeggiVoce(voce.Id);
        Assert.Equal((180, 240), (v.MinutiRegistrati, v.MinutiPianificati));
    }

    // --- Modalità totale ---

    [Fact]
    public async Task Totale_un_ora_chiude_la_voce_e_l_eliminazione_dell_intervento_la_riapre()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(20));
        var lavoro = await x.Pianifica(x.Lavoro(Oggi, voce.Id, 240));
        var altra = await x.CreaVoce(x.Voce(5, "Siepe"));

        var intervento = await Registra(x, x.Luca, x.LucaId, lavoro.Id, 1);

        var v = await x.LeggiVoce(voce.Id);
        Assert.Equal((StatoLavoroDaFare.Chiuso, true, 60, 0), (v.Stato, v.ChiusuraAutomatica, v.MinutiRegistrati, v.MinutiPianificati));
        Assert.Equal([altra.Id], (await Elenco(x)).Select(e => e.Id));
        Assert.Equal([voce.Id], (await Elenco(x, "?stato=chiuse")).Select(e => e.Id));
        Assert.Empty(await Elenco(x, "?stato=parziali"));

        // Un nuovo lavoro non si collega a una voce chiusa dalle ore; il lavoro già collegato si può ancora modificare.
        await Rifiutata(await x.Admin.PostAsJsonAsync(x.A("lavori-pianificati"), x.Lavoro(Oggi.AddDays(3), voce.Id, 120), Json), "lavoroDaFareId");
        var modifica = await x.Admin.PutAsJsonAsync(x.A($"lavori-pianificati/{lavoro.Id}"), x.Lavoro(Oggi, voce.Id, 300), Json);
        Assert.True(modifica.StatusCode != HttpStatusCode.BadRequest, await modifica.Content.ReadAsStringAsync());

        // Intervento eliminato: la voce torna allo stato calcolato.
        var eliminato = await x.Luca.DeleteAsync($"/api/v1/aziende/{x.AziendaA}/interventi/{intervento}");
        Assert.True(eliminato.IsSuccessStatusCode, await eliminato.Content.ReadAsStringAsync());
        v = await x.LeggiVoce(voce.Id);
        Assert.Equal((StatoLavoroDaFare.InParte, false, 0), (v.Stato, v.ChiusuraAutomatica, v.MinutiRegistrati));
    }

    [Fact]
    public async Task Riapri_in_totale_tiene_aperta_la_voce_finche_non_si_chiude_a_mano()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(20));
        var primo = await x.Pianifica(x.Lavoro(Oggi, voce.Id, 360));
        var secondo = await x.Pianifica(x.Lavoro(Oggi.AddDays(3), voce.Id, 240));
        await Registra(x, x.Luca, x.LucaId, primo.Id, 6);
        Assert.Equal(StatoLavoroDaFare.Chiuso, (await x.LeggiVoce(voce.Id)).Stato);

        var riaperta = await Azione(x, voce.Id, "riapri");
        Assert.Equal((StatoLavoroDaFare.InParte, true, false, 360, 240, 600), (riaperta.Stato, riaperta.Riaperta, riaperta.ChiusuraAutomatica,
            riaperta.MinutiRegistrati, riaperta.MinutiPianificati, riaperta.MinutiResidui));

        // Un altro intervento collegato non la richiude.
        await Registra(x, x.Luca, x.LucaId, secondo.Id, 4);
        var dopo = await x.LeggiVoce(voce.Id);
        Assert.Equal((false, true, 600), (dopo.Stato == StatoLavoroDaFare.Chiuso, dopo.Riaperta, dopo.MinutiRegistrati));

        // Chiusa a mano azzera Riaperta; riaprirla ancora la riporta aperta e la tiene aperta.
        var chiusa = await Azione(x, voce.Id, "chiudi");
        Assert.Equal((StatoLavoroDaFare.Chiuso, false, false), (chiusa.Stato, chiusa.Riaperta, chiusa.ChiusuraAutomatica));
        var ancora = await Azione(x, voce.Id, "riapri");
        Assert.Equal((false, true), (ancora.Stato == StatoLavoroDaFare.Chiuso, ancora.Riaperta));
    }

    [Fact]
    public async Task Riapri_una_voce_chiusa_a_mano_senza_ore_non_la_rende_immune()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(20));
        var lavoro = await x.Pianifica(x.Lavoro(Oggi, voce.Id, 240));
        Assert.Equal(StatoLavoroDaFare.Chiuso, (await Azione(x, voce.Id, "chiudi")).Stato);

        var riaperta = await Azione(x, voce.Id, "riapri");
        Assert.Equal((false, StatoLavoroDaFare.InParte), (riaperta.Riaperta, riaperta.Stato));

        // Una registrazione successiva la chiude dalle ore, perché non era stata riaperta "contro" le ore.
        await Registra(x, x.Luca, x.LucaId, lavoro.Id, 1);
        Assert.Equal((StatoLavoroDaFare.Chiuso, true), ((await x.LeggiVoce(voce.Id)).Stato, (await x.LeggiVoce(voce.Id)).ChiusuraAutomatica));
    }

    // --- Modalità parziale ---

    [Fact]
    public async Task Parziale_resta_aperta_fino_alla_stima_e_si_chiude_a_mano()
    {
        var x = await PreparaAsync();
        await ImpostaModalita(x, ModalitaChiusuraLavori.Parziale);
        var voce = await x.CreaVoce(x.Voce(10));
        var primo = await x.Pianifica(x.Lavoro(Oggi, voce.Id, 360));
        await Registra(x, x.Luca, x.LucaId, primo.Id, 6);

        var v = await x.LeggiVoce(voce.Id);
        Assert.Equal((StatoLavoroDaFare.Parziale, 360, 240, false), (v.Stato, v.MinutiRegistrati, v.MinutiResidui, v.ChiusuraAutomatica));
        Assert.Equal([voce.Id], (await Elenco(x)).Select(e => e.Id));
        Assert.Equal([voce.Id], (await Elenco(x, "?stato=parziali")).Select(e => e.Id));
        Assert.Empty(await Elenco(x, "?stato=chiuse"));

        // Chiusura a mano di una voce Parziale: Chiusa, fuori da aperte e parziali, e riapribile.
        Assert.Equal((StatoLavoroDaFare.Chiuso, false), ((await Azione(x, voce.Id, "chiudi")) is var c ? (c.Stato, c.ChiusuraAutomatica) : default));
        Assert.Empty(await Elenco(x, "?stato=parziali"));
        var riaperta = await Azione(x, voce.Id, "riapri");
        Assert.Equal((StatoLavoroDaFare.Parziale, false), (riaperta.Stato, riaperta.Riaperta));

        // Le ore arrivano alla stima: Chiusa dalle ore registrate (con le ore oltre la stima che non contano come residuo).
        var secondo = await x.Pianifica(x.Lavoro(Oggi.AddDays(3), voce.Id, 360));
        await Registra(x, x.Luca, x.LucaId, secondo.Id, 6);
        v = await x.LeggiVoce(voce.Id);
        Assert.Equal((StatoLavoroDaFare.Chiuso, true, 0, 120), (v.Stato, v.ChiusuraAutomatica, v.MinutiResidui, v.MinutiOltre));
        Assert.Equal([voce.Id], (await Elenco(x, "?stato=chiuse")).Select(e => e.Id));
    }

    [Fact]
    public async Task Stima_aumentata_su_una_voce_chiusa_dalle_ore_la_riporta_parziale()
    {
        var x = await PreparaAsync();
        await ImpostaModalita(x, ModalitaChiusuraLavori.Parziale);
        var voce = await x.CreaVoce(x.Voce(10));
        var lavoro = await x.Pianifica(x.Lavoro(Oggi, voce.Id, 600));
        await Registra(x, x.Luca, x.LucaId, lavoro.Id, 10);
        Assert.Equal(StatoLavoroDaFare.Chiuso, (await x.LeggiVoce(voce.Id)).Stato);

        var r = await x.Admin.PutAsJsonAsync(x.A($"lista-lavori/{voce.Id}"), x.Voce(14), Json);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var v = await Leggi<LavoroDaFareDto>(r);
        Assert.Equal((StatoLavoroDaFare.Parziale, 240), (v.Stato, v.MinutiResidui));
    }

    [Fact]
    public async Task Il_cambio_di_modalita_vale_subito_per_le_voci_esistenti()
    {
        var x = await PreparaAsync();
        await ImpostaModalita(x, ModalitaChiusuraLavori.Parziale);
        var voce = await x.CreaVoce(x.Voce(20));
        var amano = await x.CreaVoce(x.Voce(10, "Siepe"));
        var lavoro = await x.Pianifica(x.Lavoro(Oggi, voce.Id, 360));
        await Registra(x, x.Luca, x.LucaId, lavoro.Id, 6);
        await Azione(x, amano.Id, "chiudi");
        Assert.Equal(StatoLavoroDaFare.Parziale, (await x.LeggiVoce(voce.Id)).Stato);

        await ImpostaModalita(x, ModalitaChiusuraLavori.Totale);
        var v = await x.LeggiVoce(voce.Id);
        Assert.Equal((StatoLavoroDaFare.Chiuso, true), (v.Stato, v.ChiusuraAutomatica));
        Assert.Equal(StatoLavoroDaFare.Chiuso, (await x.LeggiVoce(amano.Id)).Stato);

        await ImpostaModalita(x, ModalitaChiusuraLavori.Parziale);
        v = await x.LeggiVoce(voce.Id);
        Assert.Equal((StatoLavoroDaFare.Parziale, 840, false), (v.Stato, v.MinutiResidui, v.ChiusuraAutomatica));
        Assert.Equal(StatoLavoroDaFare.Chiuso, (await x.LeggiVoce(amano.Id)).Stato);

        // Nessun importo nella risposta della lista.
        var json = await x.Admin.GetStringAsync(x.A("lista-lavori?stato=tutte"));
        Assert.DoesNotMatch("(?i)tariff|costo|importo|prezzo", json);
    }

    // --- Permessi ---

    [Fact]
    public async Task Chiudi_e_riapri_solo_amministratore_e_della_propria_azienda()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(20));
        foreach (var azione in new[] { "chiudi", "riapri" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await x.Luca.PostAsync(x.A($"lista-lavori/{voce.Id}/{azione}"), null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await x.AdminB.PostAsync(Url(x.AziendaB, $"lista-lavori/{voce.Id}/{azione}"), null)).StatusCode);
        }
        Assert.Equal(StatoLavoroDaFare.DaPianificare, (await x.LeggiVoce(voce.Id)).Stato);
    }

    // --- Simulazione ---

    [Fact]
    public async Task La_simulazione_esclude_le_voci_chiuse_dalle_ore_e_propone_il_residuo_delle_parziali()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(20, preferito: x.LucaId));
        var lavoro = await x.Pianifica(x.Lavoro(Oggi, voce.Id, 360));
        await Registra(x, x.Luca, x.LucaId, lavoro.Id, 6);

        async Task<SimulazioneDto> Simula()
        {
            var r = await x.Admin.PostAsJsonAsync(x.A("lavori-pianificati/simulazione"), new SimulazioneRequest(Lunedi, null));
            Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
            return await Leggi<SimulazioneDto>(r);
        }

        // Totale: chiusa dalle ore, nessuna proposta.
        var totale = await Simula();
        Assert.DoesNotContain(totale.Proposte, p => p.LavoroDaFareId == voce.Id);
        Assert.DoesNotContain(totale.NonCollocate, n => n.LavoroDaFareId == voce.Id);

        // Parziale: restano 14 h.
        await ImpostaModalita(x, ModalitaChiusuraLavori.Parziale);
        var parziale = await Simula();
        Assert.Equal(840, parziale.Proposte.Where(p => p.LavoroDaFareId == voce.Id).Sum(p => p.Minuti)
                          + parziale.NonCollocate.Where(n => n.LavoroDaFareId == voce.Id).Sum(n => n.MinutiNonCollocati));
    }

    [Fact]
    public async Task La_conferma_dopo_una_registrazione_che_chiude_la_voce_risponde_409_senza_creare_lavori()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(20));
        var collegato = await x.Pianifica(x.Lavoro(Oggi, voce.Id, 60));
        var prima = await _f.LeggiAsync(db => db.LavoriPianificati.IgnoreQueryFilters().CountAsync(l => l.AziendaId == x.AziendaA));

        // Proposta valida con la voce ancora aperta... poi Luca registra e in Totale la voce si chiude.
        await Registra(x, x.Luca, x.LucaId, collegato.Id, 1);
        var r = await x.Admin.PostAsJsonAsync(x.A("lavori-pianificati/simulazione/conferma"),
            new ConfermaSimulazioneRequest([new PropostaRequest(voce.Id, Lunedi, new TimeOnly(8, 0), x.LucaId, 60)]));

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(prima, await _f.LeggiAsync(db => db.LavoriPianificati.IgnoreQueryFilters().CountAsync(l => l.AziendaId == x.AziendaA)));
    }
}
