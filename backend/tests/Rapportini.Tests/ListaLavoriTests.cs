using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using static Rapportini.Tests.ScenarioListaLavori;

namespace Rapportini.Tests;

/// <summary>planning-simulation: lista lavori, avanzamento e collegamento ai lavori pianificati.</summary>
[Collection("pg")]
public class ListaLavoriTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly DateOnly Oggi =
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome")).DateTime);
    private static readonly DateOnly Domani = Oggi.AddDays(1);

    private Task<ScenarioListaLavori> PreparaAsync() => ScenarioListaLavori.PreparaAsync(_f);

    private static Task<List<LavoroDaFareDto>> Elenco(ScenarioListaLavori x, string query = "")
        => x.Admin.GetFromJsonAsync<List<LavoroDaFareDto>>(x.A("lista-lavori" + query), Json)!;

    // --- Avanzamento ---

    [Fact]
    public async Task Avanzamento_dai_lavori_collegati()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(20));

        await x.Pianifica(x.Lavoro(Domani, voce.Id, 480));
        var inParte = await x.LeggiVoce(voce.Id);
        Assert.Equal((480, 720, 0, StatoLavoroDaFare.InParte), (inParte.MinutiPianificati, inParte.MinutiResidui, inParte.MinutiOltre, inParte.Stato));

        // Lavoro di squadra: 4 h × 2 persone.
        var squadra = await x.Pianifica(x.Lavoro(Domani, voce.Id, 240, dipendenti: [x.LucaId, x.MarcoId]));
        Assert.Equal(960, (await x.LeggiVoce(voce.Id)).MinutiPianificati);

        var grande = await x.Pianifica(x.Lavoro(Domani, voce.Id, 480));
        var oltre = await x.LeggiVoce(voce.Id);
        Assert.Equal((1440, 0, 240, StatoLavoroDaFare.Pianificato), (oltre.MinutiPianificati, oltre.MinutiResidui, oltre.MinutiOltre, oltre.Stato));
        Assert.False(oltre.Stima);

        // Annullare restituisce le ore.
        Assert.True((await x.Admin.PostAsync(x.A($"lavori-pianificati/{grande.Id}/annulla"), null)).IsSuccessStatusCode);
        Assert.Equal(960, (await x.LeggiVoce(voce.Id)).MinutiPianificati);

        // Senza durate: nessuna ora, ma il segno di stima.
        await x.Pianifica(x.Lavoro(Domani, voce.Id, null));
        var stima = await x.LeggiVoce(voce.Id);
        Assert.Equal((960, true), (stima.MinutiPianificati, stima.Stima));

        // Eliminare un lavoro restituisce le ore.
        Assert.Equal(HttpStatusCode.NoContent, (await x.Admin.DeleteAsync(x.A($"lavori-pianificati/{squadra.Id}"))).StatusCode);
        Assert.Equal(480, (await x.LeggiVoce(voce.Id)).MinutiPianificati);
    }

    // --- Creazione, modifica, elenco ---

    [Fact]
    public async Task Voce_completa_e_voce_minima()
    {
        var x = await PreparaAsync();

        var completa = await x.CreaVoce(x.Voce(20, preferito: x.LucaId, nonPrimaDel: Domani, entroIl: Domani.AddDays(9), note: " Cancello "));
        var minima = await x.CreaVoce(x.Voce(3, "Siepe"));

        Assert.Equal((StatoLavoroDaFare.DaPianificare, 0, 1200, false), (completa.Stato, completa.MinutiPianificati, completa.MinutiResidui, completa.Scaduta));
        Assert.Equal("Cancello", completa.Note);
        Assert.StartsWith("Luca", completa.DipendentePreferitoNome);
        Assert.Equal(("Giulia Verdi", "Potatura siepi", "Villa"), (completa.ClienteNome, completa.TipoAttivitaNome, completa.IndirizzoEtichetta));
        Assert.Null(minima.DipendentePreferitoId);
        Assert.Null(minima.NonPrimaDel);
        Assert.Null(minima.EntroIl);
    }

    [Fact]
    public async Task Rifiuta_le_voci_non_valide()
    {
        var x = await PreparaAsync();
        var buona = x.Voce();
        async Task Prova(LavoroDaFareRequest req, string campo)
            => await Rifiutata(await x.Admin.PostAsJsonAsync(x.A("lista-lavori"), req), campo);

        await Prova(buona with { StimaMinuti = 0 }, "stimaMinuti");
        await Prova(buona with { StimaMinuti = 100 }, "stimaMinuti");
        await Prova(buona with { Descrizione = "  " }, "descrizione");
        await Prova(buona with { NonPrimaDel = Domani, EntroIl = Oggi }, "entroIl");
        await Prova(buona with { IndirizzoClienteId = x.CondominioInd }, "indirizzoClienteId");
        await Prova(buona with { DipendentePreferitoId = x.DisattivatoId }, "dipendentePreferitoId");
        await Prova(buona with { DipendentePreferitoId = x.SenzaOreId }, "dipendentePreferitoId");
        // Riferimenti di un'altra azienda.
        await Prova(buona with { ClienteId = x.ClienteB, IndirizzoClienteId = x.IndirizzoB }, "clienteId");
        await Prova(buona with { IndirizzoClienteId = x.IndirizzoB }, "indirizzoClienteId");
        await Prova(buona with { TipoAttivitaId = x.AttivitaB }, "tipoAttivitaId");
        await Prova(buona with { DipendentePreferitoId = x.CollegaBId }, "dipendentePreferitoId");
    }

    [Fact]
    public async Task Ordina_per_scadenza_segnala_le_scadute_e_filtra()
    {
        var x = await PreparaAsync();
        var senza = await x.CreaVoce(x.Voce(1, "Senza scadenza"));
        var tardi = await x.CreaVoce(x.Voce(1, "Tardi", entroIl: Oggi.AddDays(12)));
        var presto = await x.CreaVoce(x.Voce(1, "Presto", preferito: x.MarcoId, entroIl: Oggi.AddDays(7)));
        var scaduta = await x.CreaVoce(x.Voce(1, "Scaduta", entroIl: Oggi.AddDays(-1))
            with { ClienteId = x.Condominio, IndirizzoClienteId = x.CondominioInd });

        var aperte = await Elenco(x);
        Assert.Equal([scaduta.Id, presto.Id, tardi.Id, senza.Id], aperte.Select(v => v.Id));
        Assert.Equal([true, false, false, false], aperte.Select(v => v.Scaduta));
        Assert.Equal([scaduta.Id], (await Elenco(x, $"?clienteId={x.Condominio}")).Select(v => v.Id));
        Assert.Equal([presto.Id], (await Elenco(x, $"?dipendenteId={x.MarcoId}")).Select(v => v.Id));

        // Chiusura con ore residue e riapertura.
        var chiusa = await Leggi<LavoroDaFareDto>(await x.Admin.PostAsync(x.A($"lista-lavori/{scaduta.Id}/chiudi"), null));
        Assert.Equal((StatoLavoroDaFare.Chiuso, 60, false), (chiusa.Stato, chiusa.MinutiResidui, chiusa.Scaduta));
        Assert.Equal(3, (await Elenco(x)).Count);
        Assert.Equal([scaduta.Id], (await Elenco(x, "?stato=chiuse")).Select(v => v.Id));
        Assert.Equal(4, (await Elenco(x, "?stato=tutte")).Count);
        await Rifiutata(await x.Admin.GetAsync(x.A("lista-lavori?stato=boh")), "stato");

        var riaperta = await Leggi<LavoroDaFareDto>(await x.Admin.PostAsync(x.A($"lista-lavori/{scaduta.Id}/riapri"), null));
        Assert.Equal((StatoLavoroDaFare.DaPianificare, true), (riaperta.Stato, riaperta.Scaduta));
    }

    [Fact]
    public async Task Stima_aumentata_ed_eliminazione()
    {
        var x = await PreparaAsync();
        var usata = await x.CreaVoce(x.Voce(8));
        var libera = await x.CreaVoce(x.Voce(1, "Libera"));
        var lavoro = await x.Pianifica(x.Lavoro(Domani, usata.Id, 480));
        Assert.Equal(StatoLavoroDaFare.Pianificato, (await x.LeggiVoce(usata.Id)).Stato);

        var r = await x.Admin.PutAsJsonAsync(x.A($"lista-lavori/{usata.Id}"), x.Voce(16));
        var aumentata = await Leggi<LavoroDaFareDto>(r);
        Assert.Equal((StatoLavoroDaFare.InParte, 480), (aumentata.Stato, aumentata.MinutiResidui));

        // Usata, anche solo da un lavoro annullato: non si elimina.
        await x.Admin.PostAsync(x.A($"lavori-pianificati/{lavoro.Id}/annulla"), null);
        var conflitto = await x.Admin.DeleteAsync(x.A($"lista-lavori/{usata.Id}"));
        Assert.Equal(HttpStatusCode.Conflict, conflitto.StatusCode);
        Assert.Equal(ListaLavoriEndpoints.VoceUsata, (await Leggi<JsonElement>(conflitto)).GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await x.Admin.DeleteAsync(x.A($"lista-lavori/{libera.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await x.Admin.GetAsync(x.A($"lista-lavori/{libera.Id}"))).StatusCode);
    }

    // --- Permessi e isolamento ---

    [Fact]
    public async Task Solo_l_amministratore_della_propria_azienda_e_senza_importi()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(preferito: x.LucaId));
        var voceB = await Creato<LavoroDaFareDto>(x.AdminB, Url(x.AziendaB, "lista-lavori"),
            new LavoroDaFareRequest(x.AttivitaB, "Di B", x.ClienteB, x.IndirizzoB, null, 60, null, null, null));

        Assert.Equal(HttpStatusCode.Forbidden, (await x.Luca.GetAsync(x.A("lista-lavori"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await x.Luca.PostAsJsonAsync(x.A("lista-lavori"), x.Voce())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await x.AdminB.GetAsync(x.A("lista-lavori"))).StatusCode);

        var altrui = x.A($"lista-lavori/{voceB.Id}");
        foreach (var r in new[]
                 {
                     await x.Admin.GetAsync(altrui), await x.Admin.PutAsJsonAsync(altrui, x.Voce()),
                     await x.Admin.PostAsync(altrui + "/chiudi", null), await x.Admin.PostAsync(altrui + "/riapri", null),
                     await x.Admin.DeleteAsync(altrui),
                 })
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);

        Assert.Equal([voce.Id], (await Elenco(x)).Select(v => v.Id));
        var json = (await x.Admin.GetStringAsync(x.A("lista-lavori"))).ToLowerInvariant();
        foreach (var parola in new[] { "tariffa", "costo", "importo", "prezzo" }) Assert.DoesNotContain(parola, json);
    }

    // --- Anagrafiche ---

    [Fact]
    public async Task Anagrafiche_usate_solo_dalla_lista_si_disattivano()
    {
        var x = await PreparaAsync();
        // Un secondo indirizzo: l'unico di un cliente attivo non si può togliere.
        var r = await x.Admin.PostAsJsonAsync(x.A($"clienti/{x.Cliente}/indirizzi"),
            new { via = "Via Verdi 1", cap = "20900", comune = "Monza", provincia = "MB" });
        var secondo = (await Leggi<JsonElement>(r)).GetProperty("id").GetInt32();
        var voce = await x.CreaVoce(x.Voce() with { IndirizzoClienteId = secondo });

        foreach (var percorso in new[] { $"indirizzi/{secondo}", $"clienti/{x.Cliente}", $"tipi-attivita/{x.Potatura}" })
        {
            var d = await x.Admin.DeleteAsync(x.A(percorso));
            Assert.Equal(HttpStatusCode.OK, d.StatusCode);
            Assert.True((await Leggi<JsonElement>(d)).GetProperty("disattivato").GetBoolean());
        }
        // La voce resta leggibile e modificabile con i riferimenti disattivati che usava già.
        var put = await x.Admin.PutAsJsonAsync(x.A($"lista-lavori/{voce.Id}"), x.Voce(8) with { IndirizzoClienteId = secondo });
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unendo_due_clienti_le_voci_seguono_l_indirizzo()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce());
        await x.Pianifica(x.Lavoro(Domani, voce.Id));

        var r = await x.Admin.PostAsync(x.A($"clienti/{x.Cliente}/unisci-a/{x.Condominio}"), null);

        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var spostata = await x.LeggiVoce(voce.Id);
        Assert.Equal((x.Condominio, x.Villa, 240), (spostata.ClienteId, spostata.IndirizzoClienteId, spostata.MinutiPianificati));
    }

    // --- Collegamento dal lavoro pianificato ---

    [Fact]
    public async Task Collega_il_lavoro_alla_voce_e_lo_scollega()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(20));

        var lavoro = await x.Pianifica(x.Lavoro(Domani, voce.Id, 240));
        Assert.Equal((voce.Id, "Rifacimento prato"), (lavoro.LavoroDaFareId, lavoro.LavoroDaFareDescrizione));
        Assert.Equal(960, (await x.LeggiVoce(voce.Id)).MinutiResidui);

        var r = await x.Admin.PutAsJsonAsync(x.A($"lavori-pianificati/{lavoro.Id}"), x.Lavoro(Domani, null, 240));
        Assert.Null((await Leggi<LavoroPianificatoDto>(r)).LavoroDaFareId);
        Assert.Equal(1200, (await x.LeggiVoce(voce.Id)).MinutiResidui);
    }

    [Fact]
    public async Task Rifiuta_voci_non_collegabili()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce());
        var altroCliente = await x.CreaVoce(x.Voce() with { ClienteId = x.Condominio, IndirizzoClienteId = x.CondominioInd });
        var voceB = await Creato<LavoroDaFareDto>(x.AdminB, Url(x.AziendaB, "lista-lavori"),
            new LavoroDaFareRequest(x.AttivitaB, "Di B", x.ClienteB, x.IndirizzoB, null, 60, null, null, null));
        var collegato = await x.Pianifica(x.Lavoro(Domani, voce.Id));
        var libero = await x.Pianifica(x.Lavoro(Domani, null));
        await x.Admin.PostAsync(x.A($"lista-lavori/{voce.Id}/chiudi"), null);

        async Task Prova(int voceId)
            => await Rifiutata(await x.Admin.PostAsJsonAsync(x.A("lavori-pianificati"), x.Lavoro(Domani, voceId)), "lavoroDaFareId");
        await Prova(altroCliente.Id);
        await Prova(voce.Id);
        await Prova(voceB.Id);
        await Rifiutata(await x.Admin.PutAsJsonAsync(x.A($"lavori-pianificati/{libero.Id}"), x.Lavoro(Domani, voce.Id)), "lavoroDaFareId");

        // Il lavoro già collegato alla voce chiusa si può spostare senza staccarlo.
        var spostato = await x.Admin.PutAsJsonAsync(x.A($"lavori-pianificati/{collegato.Id}"), x.Lavoro(Domani.AddDays(1), voce.Id));
        Assert.Equal(voce.Id, (await Leggi<LavoroPianificatoDto>(spostato)).LavoroDaFareId);
    }

    [Fact]
    public async Task La_duplica_copia_il_collegamento_solo_se_la_voce_e_aperta()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce());
        var lavoro = await x.Pianifica(x.Lavoro(Domani, voce.Id));
        var url = x.A($"lavori-pianificati/{lavoro.Id}/duplica");

        var copia = await Creato<LavoroPianificatoDto>(x.Admin, url, new DuplicaLavoroRequest(Domani.AddDays(1)));
        Assert.Equal(voce.Id, copia.LavoroDaFareId);

        await x.Admin.PostAsync(x.A($"lista-lavori/{voce.Id}/chiudi"), null);
        var dopo = await Creato<LavoroPianificatoDto>(x.Admin, url, new DuplicaLavoroRequest(Domani.AddDays(2)));
        Assert.Null(dopo.LavoroDaFareId);
    }

    [Fact]
    public async Task Una_richiesta_senza_il_campo_resta_valida()
    {
        var x = await PreparaAsync();

        var lavoro = await Creato<LavoroPianificatoDto>(x.Admin, x.A("lavori-pianificati"), new
        {
            data = Domani.ToString("yyyy-MM-dd"),
            clienteId = x.Cliente,
            indirizzoClienteId = x.Villa,
            dipendentiIds = new[] { x.LucaId },
        });

        Assert.Null(lavoro.LavoroDaFareId);
        Assert.Null(await _f.LeggiAsync(db => db.LavoriPianificati.IgnoreQueryFilters()
            .Where(l => l.Id == lavoro.Id).Select(l => l.LavoroDaFareId).SingleAsync()));
    }

    [Fact]
    public async Task Il_cliente_di_una_voce_con_lavori_collegati_non_si_cambia()
    {
        var x = await ScenarioListaLavori.PreparaAsync(_f);
        var voce = await x.CreaVoce(x.Voce());
        var url = x.A($"lista-lavori/{voce.Id}");
        var altroCliente = x.Voce() with { ClienteId = x.Condominio, IndirizzoClienteId = x.CondominioInd };

        // Senza lavori il cliente si cambia; con un lavoro collegato no, il resto sì.
        Assert.True((await x.Admin.PutAsJsonAsync(url, altroCliente, ScenarioListaLavori.Json)).IsSuccessStatusCode);
        Assert.True((await x.Admin.PutAsJsonAsync(url, x.Voce(), ScenarioListaLavori.Json)).IsSuccessStatusCode);
        await x.Pianifica(x.Lavoro(new DateOnly(2030, 1, 7), voce.Id));

        await ScenarioListaLavori.Rifiutata(await x.Admin.PutAsJsonAsync(url, altroCliente, ScenarioListaLavori.Json), "clienteId");
        Assert.Equal(x.Cliente, (await x.LeggiVoce(voce.Id)).ClienteId);
        Assert.True((await x.Admin.PutAsJsonAsync(url, x.Voce(24), ScenarioListaLavori.Json)).IsSuccessStatusCode);
    }
}
