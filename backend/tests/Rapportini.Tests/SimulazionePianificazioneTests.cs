using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;
using Rapportini.Domain.Pianificazione;
using Rapportini.Infrastructure.Geo;
using static Rapportini.Tests.ScenarioListaLavori;

namespace Rapportini.Tests;

/// <summary>planning-simulation: endpoint di simulazione e conferma. "Oggi" è venerdì 11 dicembre 2026.</summary>
[Collection("pg")]
public class SimulazionePianificazioneTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly DateOnly Oggi = new(2026, 12, 11);
    private static readonly DateOnly Lunedi = new(2026, 12, 14);
    private static readonly DateOnly Martedi = Lunedi.AddDays(1), Mercoledi = Lunedi.AddDays(2),
        Giovedi = Lunedi.AddDays(3), Venerdi = Lunedi.AddDays(4);

    private readonly FakeTimeProvider _orologio = new(new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero));
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg, orologio: _orologio);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private Task<ScenarioListaLavori> PreparaAsync() => ScenarioListaLavori.PreparaAsync(_f);

    private static async Task<SimulazioneDto> Simula(ScenarioListaLavori x, DateOnly? lunedi = null)
    {
        var r = await x.Admin.PostAsJsonAsync(x.A("lavori-pianificati/simulazione"), new SimulazioneRequest(lunedi ?? Lunedi, null));
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return await Leggi<SimulazioneDto>(r);
    }

    private static Task<HttpResponseMessage> Conferma(ScenarioListaLavori x, params PropostaRequest[] proposte)
        => x.Admin.PostAsJsonAsync(x.A("lavori-pianificati/simulazione/conferma"), new ConfermaSimulazioneRequest([.. proposte]));

    private static PropostaRequest Proposta(int voceId, DateOnly data, int dipendenteId, int minuti = 240)
        => new(voceId, data, new TimeOnly(8, 0), dipendenteId, minuti);

    private Task<int> NumeroLavori(int aziendaId)
        => _f.LeggiAsync(db => db.LavoriPianificati.IgnoreQueryFilters().CountAsync(l => l.AziendaId == aziendaId));

    private Task Ferie(int aziendaId, int dipendenteId, params DateOnly[] date) => _f.SeedAsync(async db =>
    {
        db.Assenze.AddRange(date.Select(d => new Assenza
        {
            AziendaId = aziendaId, DipendenteId = dipendenteId, Data = d, Tipo = TipoAssenza.Ferie, GiornataIntera = true,
            CreatoDaId = dipendenteId, ModificatoDaId = dipendenteId,
        }));
        await db.SaveChangesAsync();
    });

    [Fact]
    public async Task Propone_la_settimana_senza_salvare_e_senza_servizio_geografico()
    {
        var x = await PreparaAsync();
        await x.CreaVoce(x.Voce(20, preferito: x.LucaId));
        await x.CreaVoce(x.Voce(3, "Siepe", entroIl: Martedi));
        await x.CreaVoce(x.Voce(8, "Dopo", nonPrimaDel: Lunedi.AddDays(7)));
        var geo = _f.Services.GetRequiredService<FakeServizioGeografico>();
        var chiamate = geo.Chiamate;
        geo.NonDisponibile = true;

        var s = await Simula(x);

        Assert.Equal((Lunedi, Venerdi), (s.Dal, s.Al));
        Assert.Equal(23 * 60, s.Proposte.Sum(p => p.Minuti));
        Assert.Equal(("Dopo", 480, MotivoNonCollocata.InizioDopoLaSettimana),
            s.NonCollocate.Select(n => (n.Descrizione, n.MinutiNonCollocati, n.Motivo)).Single());
        Assert.Equal(23 * 60, s.Occupazione.Giorni.Sum(g => g.MinutiPianificati));
        Assert.Equal(5, s.Occupazione.Giorni.Count);
        var prima = s.Proposte.Where(p => p.Data == Lunedi).OrderBy(p => p.DipendenteId).First();
        Assert.Equal(("Giulia Verdi", new TimeOnly(8, 0)), (prima.ClienteNome, prima.OraInizio));
        Assert.Equal(chiamate, geo.Chiamate);
        Assert.Equal(0, await NumeroLavori(x.AziendaA));

        // Stessi dati, stessa proposta; nessun importo.
        var url = x.A("lavori-pianificati/simulazione");
        var uno = await (await x.Admin.PostAsJsonAsync(url, new SimulazioneRequest(Lunedi, null))).Content.ReadAsStringAsync();
        var due = await (await x.Admin.PostAsJsonAsync(url, new SimulazioneRequest(Lunedi, null))).Content.ReadAsStringAsync();
        Assert.Equal(uno, due);
        foreach (var parola in new[] { "tariffa", "costo", "importo", "prezzo" }) Assert.DoesNotContain(parola, uno.ToLowerInvariant());
    }

    [Fact]
    public async Task Rispetta_capienza_ferie_voci_chiuse_e_weekend()
    {
        var x = await PreparaAsync();
        await x.Pianifica(x.Lavoro(Martedi, null, 180, new TimeOnly(8, 0)));
        await Ferie(x.AziendaA, x.MarcoId, Mercoledi);
        var enorme = await x.CreaVoce(x.Voce(200));
        var chiusa = await x.CreaVoce(x.Voce(4, "Chiusa", entroIl: Martedi));
        await x.Admin.PostAsync(x.A($"lista-lavori/{chiusa.Id}/chiudi"), null);
        var completa = await x.CreaVoce(x.Voce(4, "Completa", entroIl: Martedi));
        await x.Pianifica(x.Lavoro(Lunedi.AddDays(7), completa.Id, 240));

        var s = await Simula(x);

        Assert.All(s.Proposte, p => Assert.Equal(enorme.Id, p.LavoroDaFareId));
        Assert.All(s.Proposte, p => Assert.True(p.Data >= Lunedi && p.Data <= Venerdi));
        Assert.DoesNotContain(s.Proposte, p => p.DipendenteId == x.MarcoId && p.Data == Mercoledi);
        Assert.All(s.Proposte, p => Assert.Contains(p.DipendenteId, new[] { x.LucaId, x.MarcoId }));
        var martedi = s.Proposte.Single(p => p.DipendenteId == x.LucaId && p.Data == Martedi);
        Assert.Equal((300, new TimeOnly(11, 0)), (martedi.Minuti, martedi.OraInizio));
        // 10 giornate-persona da 8 h, meno il lavoro di 3 h e un giorno di ferie.
        Assert.Equal(80 * 60 - 180 - 480, s.Proposte.Sum(p => p.Minuti));
        Assert.Equal(200 * 60 - s.Proposte.Sum(p => p.Minuti), s.NonCollocate.Single().MinutiNonCollocati);
    }

    /// <summary>future-timesheets: un permesso futuro registrato dal dipendente lascia 5 h disponibili nella simulazione.</summary>
    [Fact]
    public async Task Permesso_futuro_registrato_dal_dipendente_riduce_le_ore_disponibili()
    {
        var x = await PreparaAsync();
        await x.CreaVoce(x.Voce(200));
        var r = await x.Luca.PostAsJsonAsync($"/api/v1/aziende/{x.AziendaA}/assenze",
            new { dal = Giovedi.ToString("yyyy-MM-dd"), tipo = "Permesso", giornataIntera = false, minuti = 180 });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());

        var s = await Simula(x);

        var giovedi = s.Occupazione.Giorni.Single(g => g.Data == Giovedi).Dipendenti.Single(d => d.DipendenteId == x.LucaId);
        Assert.Equal(300, giovedi.MinutiCapienza);
        Assert.Equal(300, s.Proposte.Where(p => p.Data == Giovedi && p.DipendenteId == x.LucaId).Sum(p => p.Minuti));
        Assert.Equal(480, s.Proposte.Where(p => p.Data == Mercoledi && p.DipendenteId == x.LucaId).Sum(p => p.Minuti));
    }

    [Fact]
    public async Task La_settimana_in_corso_parte_da_oggi_e_quella_passata_si_rifiuta()
    {
        var x = await PreparaAsync();
        await x.CreaVoce(x.Voce(100));
        var url = x.A("lavori-pianificati/simulazione");

        await Rifiutata(await x.Admin.PostAsJsonAsync(url, new SimulazioneRequest(Martedi, null)), "lunedi");
        await Rifiutata(await x.Admin.PostAsJsonAsync(url, new SimulazioneRequest(Oggi.AddDays(-11), null)), "lunedi");

        _orologio.SetUtcNow(new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero));
        var s = await Simula(x);

        Assert.Equal((Giovedi, Venerdi), (s.Dal, s.Al));
        Assert.Equal([Giovedi, Venerdi], s.Proposte.Select(p => p.Data).Distinct().Order());
    }

    // --- Conferma ---

    [Fact]
    public async Task La_conferma_crea_i_lavori_collegati_visibili_in_agenda()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(24, note: "Cancello verde", preferito: x.LucaId));
        var proposte = (await Simula(x)).Proposte.Select(p
            => new PropostaRequest(p.LavoroDaFareId, p.Data, p.OraInizio, p.DipendenteId, p.Minuti)).ToList();
        proposte.AddRange([Proposta(voce.Id, Giovedi, x.MarcoId, 60), Proposta(voce.Id, Venerdi, x.MarcoId, 60)]);
        // Le proposte aggiunte a mano sforano il residuo: si tolgono due ore dall'ultima del preferito.
        proposte[2] = proposte[2] with { Minuti = proposte[2].Minuti - 120 };

        var r = await Conferma(x, [.. proposte]);

        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        var creati = await Leggi<List<LavoroPianificatoDto>>(r);
        Assert.Equal(5, creati.Count);
        Assert.All(creati, l =>
        {
            Assert.Equal((StatoLavoroPianificato.Pianificato, voce.Id, "Cancello verde"), (l.Stato, l.LavoroDaFareId, l.Note));
            Assert.Equal((x.Villa, new TimeOnly(8, 0)), (l.IndirizzoClienteId, l.OraInizio));
            Assert.Equal((x.Potatura, "Rifacimento prato"), l.Attivita.Select(a => (a.TipoAttivitaId, a.Descrizione)).Single());
            Assert.Single(l.Dipendenti);
        });
        var dopo = await x.LeggiVoce(voce.Id);
        Assert.Equal((24 * 60, StatoLavoroDaFare.Pianificato), (dopo.MinutiPianificati, dopo.Stato));
        var agenda = await x.Luca.GetFromJsonAsync<List<AgendaVoceDto>>(
            $"/api/v1/aziende/{x.AziendaA}/agenda?dal={Lunedi:yyyy-MM-dd}&al={Venerdi:yyyy-MM-dd}", Json);
        Assert.Equal(3, agenda!.Count);
    }

    [Fact]
    public async Task La_conferma_rifiuta_una_lista_cambiata_senza_creare_nulla()
    {
        var x = await PreparaAsync();
        var buona = await x.CreaVoce(x.Voce(8));
        var chiusa = await x.CreaVoce(x.Voce(8, "Chiusa"));
        var ridotta = await x.CreaVoce(x.Voce(8, "Ridotta"));
        await x.Admin.PostAsync(x.A($"lista-lavori/{chiusa.Id}/chiudi"), null);
        await x.Pianifica(x.Lavoro(Lunedi.AddDays(7), ridotta.Id, 360));

        foreach (var proposte in new PropostaRequest[][]
                 {
                     [Proposta(buona.Id, Lunedi, x.LucaId), Proposta(chiusa.Id, Lunedi, x.MarcoId)],
                     [Proposta(buona.Id, Lunedi, x.LucaId), Proposta(ridotta.Id, Lunedi, x.MarcoId)],
                     // Ciascuna entra nel residuo, insieme no.
                     [Proposta(buona.Id, Lunedi, x.LucaId, 300), Proposta(buona.Id, Martedi, x.LucaId, 300)],
                 })
        {
            var r = await Conferma(x, proposte);
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            Assert.Equal(SimulazionePianificazioneEndpoints.ListaCambiata,
                (await Leggi<JsonElement>(r)).GetProperty("title").GetString());
        }
        Assert.Equal(1, await NumeroLavori(x.AziendaA));
    }

    [Fact]
    public async Task La_conferma_rifiuta_le_proposte_manomesse()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(20, nonPrimaDel: Martedi, entroIl: Giovedi));
        var buona = Proposta(voce.Id, Martedi, x.LucaId);
        async Task Prova(PropostaRequest proposta, string campo)
            => await Rifiutata(await Conferma(x, buona, proposta), $"proposte[1].{campo}");

        await Prova(buona with { Data = Lunedi }, "data");
        await Prova(buona with { Data = Venerdi }, "data");
        await Prova(buona with { Data = Oggi.AddDays(-1) }, "data");
        await Prova(buona with { Data = Lunedi.AddDays(5) }, "data");
        await Prova(buona with { Minuti = 100 }, "minuti");
        await Prova(buona with { Minuti = 0 }, "minuti");
        await Prova(buona with { DipendenteId = x.SenzaOreId }, "dipendenteId");
        await Prova(buona with { DipendenteId = x.DisattivatoId }, "dipendenteId");
        await Rifiutata(await Conferma(x), "proposte");
        Assert.Equal(0, await NumeroLavori(x.AziendaA));
    }

    // --- Permessi e isolamento ---

    [Fact]
    public async Task Solo_l_amministratore_e_solo_con_i_dati_della_propria_azienda()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(8, preferito: x.LucaId));
        var voceB = await Creato<LavoroDaFareDto>(x.AdminB, Url(x.AziendaB, "lista-lavori"),
            new LavoroDaFareRequest(x.AttivitaB, "Di B", x.ClienteB, x.IndirizzoB, null, 480, null, null, null));
        await Creato<LavoroPianificatoDto>(x.AdminB, Url(x.AziendaB, "lavori-pianificati"), new LavoroPianificatoRequest(
            Lunedi, null, x.ClienteB, x.IndirizzoB, [x.CollegaBId], null, null, voceB.Id));
        await Ferie(x.AziendaB, x.CollegaBId, Martedi);
        var simulazione = x.A("lavori-pianificati/simulazione");

        var richiesta = new SimulazioneRequest(Lunedi, null);
        var conferma = new ConfermaSimulazioneRequest([Proposta(voce.Id, Lunedi, x.LucaId)]);
        Assert.Equal(HttpStatusCode.Forbidden, (await x.Luca.PostAsJsonAsync(simulazione, richiesta)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await x.Luca.PostAsJsonAsync(simulazione + "/conferma", conferma)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await x.AdminB.PostAsJsonAsync(simulazione, richiesta)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await x.AdminB.PostAsJsonAsync(simulazione + "/conferma", conferma)).StatusCode);

        var s = await Simula(x);
        Assert.Equal((voce.Id, Lunedi, x.LucaId, 480),
            s.Proposte.Select(p => (p.LavoroDaFareId, p.Data, p.DipendenteId, p.Minuti)).Single());
        Assert.Empty(s.NonCollocate);
        Assert.DoesNotContain(s.Occupazione.Giorni.SelectMany(g => g.Dipendenti), d => d.DipendenteId == x.CollegaBId);

        await Rifiutata(await Conferma(x, Proposta(voceB.Id, Lunedi, x.LucaId)), "proposte[0].lavoroDaFareId");
        await Rifiutata(await Conferma(x, Proposta(voce.Id, Lunedi, x.CollegaBId)), "proposte[0].dipendenteId");
        Assert.Equal(0, await NumeroLavori(x.AziendaA));
        Assert.Equal(1, await NumeroLavori(x.AziendaB));
    }

    [Fact]
    public async Task Non_pianifica_su_anagrafiche_disattivate()
    {
        var x = await PreparaAsync();
        var voce = await x.CreaVoce(x.Voce(8));
        await _f.SeedAsync(async db => await db.Clienti.IgnoreQueryFilters().Where(c => c.Id == x.Cliente)
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.Attivo, false)));

        var s = await Simula(x);

        Assert.Empty(s.Proposte);
        Assert.Equal((voce.Id, 480, MotivoNonCollocata.AnagraficaDisattivata),
            s.NonCollocate.Select(n => (n.LavoroDaFareId, n.MinutiNonCollocati, n.Motivo)).Single());
        Assert.Equal(HttpStatusCode.Conflict, (await Conferma(x, Proposta(voce.Id, Lunedi, x.LucaId))).StatusCode);
        Assert.Equal(0, await NumeroLavori(x.AziendaA));
    }

    [Fact]
    public async Task Una_proposta_vuota_nella_conferma_e_rifiutata()
    {
        var x = await PreparaAsync();
        await Rifiutata(await Conferma(x, [null!]), "proposte");
    }
}
