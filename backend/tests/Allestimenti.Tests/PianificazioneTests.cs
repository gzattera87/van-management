using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

/// <summary>Pianificazione, agenda, calendario e promemoria. Oggi è mercoledì 10 marzo 2027.</summary>
[Collection("pg")]
public class PianificazioneTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly DateOnly Oggi = new(2027, 3, 10);
    private static DateOnly Giorno(int n) => new(2027, 3, n);

    private readonly FakeTimeProvider _orologio = new(new DateTimeOffset(2027, 3, 10, 9, 0, 0, TimeSpan.Zero));
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private int _operatore, _ufficio, _operatoreB, _commessa, _fase1, _fase2, _faseB;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg, orologio: _orologio);
        _d = await _f.CreaDueAziendeAsync();
        _operatore = await DipendenteAsync(_d.EmailOperatoreA);
        _ufficio = await DipendenteAsync(_d.EmailUfficioA);
        _operatoreB = await DipendenteAsync(_d.EmailOperatoreB);
        (_commessa, _fase1, _fase2) = await CreaCommessaAsync(_d.AziendaA);
        (_, _faseB, _) = await CreaCommessaAsync(_d.AziendaB);
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    // --- Utilità ---

    private Task<int> DipendenteAsync(string email) => _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
        .Where(x => x.Email == email).Select(x => x.Id).SingleAsync());

    private Task<(int, int, int)> CreaCommessaAsync(int azienda, DateOnly? arrivo = null, DateOnly? consegna = null,
        bool senzaDate = false) => _f.LeggiAsync(async db =>
    {
        var soggetto = new Soggetto { AziendaId = azienda, Cognome = "Rossi" + Guid.NewGuid().ToString("N")[..5], StatoCliente = StatoCliente.Cliente };
        db.Soggetti.Add(soggetto);
        await db.SaveChangesAsync();
        var veicolo = new Veicolo { AziendaId = azienda, Targa = "T" + Guid.NewGuid().ToString("N")[..6], Marca = "Fiat", Modello = "Ducato", ProprietarioId = soggetto.Id };
        db.Veicoli.Add(veicolo);
        await db.SaveChangesAsync();
        var c = new Commessa
        {
            AziendaId = azienda, Anno = 2027, Numero = Random.Shared.Next(1, 100000), Tipo = TipoCommessa.Intervento,
            SoggettoId = soggetto.Id, VeicoloId = veicolo.Id, Titolo = "Camper Rossi",
            ArrivoPrevisto = senzaDate ? null : arrivo ?? Giorno(1),
            ConsegnaPrevista = senzaDate ? null : consegna ?? Giorno(31),
            Fasi =
            [
                new FaseCommessa { Descrizione = "Impianto elettrico", MinutiPrevisti = 480, Ordine = 0 },
                new FaseCommessa { Descrizione = "Montaggio pannelli", MinutiPrevisti = 240, Ordine = 1 },
            ],
        };
        db.Commesse.Add(c);
        await db.SaveChangesAsync();
        return (c.Id, c.Fasi[0].Id, c.Fasi[1].Id);
    });

    private string B(string p) => $"/api/v1/aziende/{_d.AziendaA}/{p}";
    private string P(string p = "") => B("gestione/pianificazione" + p);
    private static async Task<T> Leggi<T>(HttpResponseMessage r)
    {
        var testo = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {testo}");
        return JsonSerializer.Deserialize<T>(testo, Json)!;
    }
    private static async Task<T> Ottieni<T>(HttpClient c, string url) => await Leggi<T>(await c.GetAsync(url));

    private object Lavoro(int? fase = null, int? dipendente = null, DateOnly? data = null, int minuti = 120, uint xmin = 0)
        => new { faseId = fase ?? _fase1, dipendenteId = dipendente ?? _operatore, data = data ?? Giorno(11), minuti, xmin };

    private async Task<LavoroPianificatoDto> PianificaAsync(object? corpo = null)
        => await Leggi<LavoroPianificatoDto>(await _d.UfficioA().PostAsJsonAsync(P(), corpo ?? Lavoro()));

    private async Task<List<FaseDaPianificareDto>> DaPianificareAsync()
        => await Ottieni<List<FaseDaPianificareDto>>(_d.UfficioA(), P("/da-pianificare"));

    private Task SeedAsync<T>(T entita) where T : class => _f.SeedAsync(async db =>
    {
        db.Add(entita);
        await db.SaveChangesAsync();
    });

    private RegistrazioneOre Ore(int fase, int minuti, DateOnly data, int? lavoro = null) => new()
    {
        AziendaId = _d.AziendaA, DipendenteId = _operatore, Data = data, Minuti = minuti, CommessaId = _commessa, FaseId = fase,
        LavoroPianificatoId = lavoro,
    };

    private Task ModificaAsync(Func<Allestimenti.Infrastructure.Persistenza.AllestimentiDbContext, Task> azione)
        => _f.SeedAsync(azione);

    // --- Lavori ---

    [Fact]
    public async Task Assegnazione_spostamento_e_eliminazione()
    {
        var x = await PianificaAsync();
        Assert.Equal(("Impianto elettrico", _operatore, Giorno(11)), (x.Fase, x.DipendenteId, x.Data));

        var spostato = await Leggi<LavoroPianificatoDto>(await _d.UfficioA().PostAsJsonAsync(P($"/{x.Id}/sposta"),
            new { data = Giorno(12), dipendenteId = _ufficio, x.Xmin }));
        Assert.Equal((_ufficio, Giorno(12)), (spostato.DipendenteId, spostato.Data));

        // La vista di prima non è più aggiornata.
        var vecchio = await _d.UfficioA().PostAsJsonAsync(P($"/{x.Id}/sposta"), new { data = Giorno(15), dipendenteId = _ufficio, x.Xmin });
        Assert.Equal(HttpStatusCode.Conflict, vecchio.StatusCode);
        var vecchioPut = await _d.UfficioA().PutAsJsonAsync(P($"/{x.Id}"), Lavoro(xmin: x.Xmin));
        Assert.Equal(HttpStatusCode.Conflict, vecchioPut.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _d.UfficioA().DeleteAsync(P($"/{x.Id}"))).StatusCode);
        Assert.Empty(await Ottieni<List<LavoroPianificatoDto>>(_d.UfficioA(), P("?dal=2027-03-08&al=2027-03-19")));
    }

    [Fact]
    public async Task Fase_fatta_e_commessa_chiusa_non_si_pianificano()
    {
        await ModificaAsync(db => db.FasiCommessa.Where(f => f.Id == _fase1).ExecuteUpdateAsync(u => u.SetProperty(f => f.Stato, StatoFase.Fatta)));
        Assert.Equal(HttpStatusCode.Conflict, (await _d.UfficioA().PostAsJsonAsync(P(), Lavoro())).StatusCode);

        foreach (var stato in new[] { StatoCommessa.Consegnata, StatoCommessa.Annullata })
        {
            await ModificaAsync(db => db.Commesse.IgnoreQueryFilters().Where(c => c.Id == _commessa)
                .ExecuteUpdateAsync(u => u.SetProperty(c => c.Stato, stato)));
            Assert.Equal(HttpStatusCode.Conflict, (await _d.UfficioA().PostAsJsonAsync(P(), Lavoro(fase: _fase2))).StatusCode);
        }
    }

    [Fact]
    public async Task Dipendente_o_durata_non_validi()
    {
        async Task Atteso400(object corpo) => Assert.Equal(HttpStatusCode.BadRequest,
            (await _d.UfficioA().PostAsJsonAsync(P(), corpo)).StatusCode);

        await Atteso400(Lavoro(dipendente: _operatoreB));
        await Atteso400(Lavoro(fase: _faseB));
        await Atteso400(Lavoro(minuti: 7));
        await Atteso400(Lavoro(minuti: 0));
        await ModificaAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == _operatore)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.RegistraOre, false)));
        await Atteso400(Lavoro());
        await ModificaAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == _operatore)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.RegistraOre, true).SetProperty(d => d.Attivo, false)));
        await Atteso400(Lavoro());
    }

    // --- Avanzamento ---

    [Fact]
    public async Task Residuo_con_ore_registrate_fase_fatta_e_lavoro_passato_senza_ore()
    {
        // 8 ore previste: 3 registrate, 2 pianificate per domani: restano 3.
        await SeedAsync(Ore(_fase1, 180, Giorno(9)));
        await PianificaAsync(Lavoro(minuti: 120));
        // Un lavoro di ieri senza ore non conta: è ancora da fare.
        await PianificaAsync(Lavoro(data: Giorno(9), minuti: 60));
        var fase = (await DaPianificareAsync()).Single(f => f.FaseId == _fase1);
        Assert.Equal((180, 120, 180), (fase.Registrati, fase.Pianificati, fase.Residui));

        // Un lavoro di oggi con le ore collegate conta una volta sola, tra le registrate.
        var diOggi = await PianificaAsync(Lavoro(data: Oggi, minuti: 60));
        await SeedAsync(Ore(_fase1, 60, Oggi, diOggi.Id));
        fase = (await DaPianificareAsync()).Single(f => f.FaseId == _fase1);
        Assert.Equal((240, 120, 120), (fase.Registrati, fase.Pianificati, fase.Residui));

        await ModificaAsync(db => db.FasiCommessa.Where(f => f.Id == _fase1).ExecuteUpdateAsync(u => u.SetProperty(f => f.Stato, StatoFase.Fatta)));
        Assert.DoesNotContain(await DaPianificareAsync(), f => f.FaseId == _fase1);
    }

    [Fact]
    public async Task La_scadenza_superata_viene_prima_e_si_segnala()
    {
        var (_, scaduta, _) = await CreaCommessaAsync(_d.AziendaA, consegna: Giorno(5));
        var elenco = await DaPianificareAsync();
        Assert.Equal(scaduta, elenco[0].FaseId);
        Assert.True(elenco[0].Scaduta);
    }

    // --- Occupazione e posti ---

    [Fact]
    public async Task Occupazione_con_assenze_part_time_e_senza_il_tipo()
    {
        await SeedAsync(new Assenza { AziendaId = _d.AziendaA, DipendenteId = _operatore, Data = Giorno(11), Tipo = TipoAssenza.Malattia, Minuti = 180 });
        await SeedAsync(new Assenza { AziendaId = _d.AziendaA, DipendenteId = _operatore, Data = Giorno(12), Tipo = TipoAssenza.Ferie, GiornataIntera = true });
        await ModificaAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == _ufficio)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.OreGiornata, 4m)));
        await PianificaAsync(Lavoro(minuti: 600));

        var r = await _d.UfficioA().GetAsync(P("/occupazione?dal=2027-03-11&al=2027-03-13"));
        var testo = await r.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Malattia", testo);
        Assert.DoesNotContain("tipo", testo);
        var o = await Leggi<OccupazioneDto>(r);
        OccupazionePersonaDto Di(int giorno, int chi) => o.Giorni.Single(g => g.Data == Giorno(giorno)).Persone.Single(p => p.DipendenteId == chi);
        // 8 ore meno 3 di permesso; le 10 assegnate vanno oltre ma sono salvate.
        Assert.Equal((300, 600, 180), (Di(11, _operatore).Capienza, Di(11, _operatore).Pianificati, Di(11, _operatore).Assenza));
        Assert.Equal(0, Di(12, _operatore).Capienza);
        Assert.Equal(240, Di(11, _ufficio).Capienza);
        Assert.Equal(0, Di(13, _ufficio).Capienza); // sabato
        Assert.DoesNotContain(o.Persone, p => p.Id == _operatoreB);
    }

    [Fact]
    public async Task Posti_con_date_previste_reali_e_mancanti()
    {
        var url = P("/posti?dal=2027-03-17&al=2027-03-22");
        Assert.Null((await Ottieni<PostiDto>(_d.UfficioA(), url)).Posti);

        await ModificaAsync(db => db.Aziende.Where(a => a.Id == _d.AziendaA)
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.PostiOfficina, (short?)3)));
        await ModificaAsync(db => db.Commesse.IgnoreQueryFilters().Where(c => c.Id == _commessa)
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.ConsegnaPrevista, Giorno(20))));
        await CreaCommessaAsync(_d.AziendaA, consegna: Giorno(20));
        await CreaCommessaAsync(_d.AziendaA, consegna: Giorno(20));
        // Arrivo previsto il 18: dal 18 al 20 sono 4 su 3.
        await CreaCommessaAsync(_d.AziendaA, arrivo: Giorno(18), consegna: Giorno(25));
        var (senza, _, _) = await CreaCommessaAsync(_d.AziendaA, senzaDate: true);

        var p = await Ottieni<PostiDto>(_d.UfficioA(), url);
        Assert.Equal([3, 4, 4, 4, 1, 1], p.Giorni.Select(g => g.Occupati));
        Assert.Equal([18, 19, 20], p.Giorni.Where(g => g.Superato).Select(g => g.Data.Day));
        var mancante = Assert.Single(p.DaCompletare);
        Assert.Equal((senza, true, true), (mancante.CommessaId, mancante.MancaArrivo, mancante.MancaConsegna));

        // Le date reali vincono sulle previste.
        await ModificaAsync(db => db.Commesse.IgnoreQueryFilters().Where(c => c.Id == _commessa)
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.ConsegnatoIl, Giorno(17)).SetProperty(c => c.ArrivatoIl, Giorno(1))));
        p = await Ottieni<PostiDto>(_d.UfficioA(), url);
        Assert.Equal([3, 3, 3, 3, 1, 1], p.Giorni.Select(g => g.Occupati));
    }

    // --- Vincoli ---

    private Task<HttpResponseMessage> VincoliAsync(int fase, object corpo)
        => _d.UfficioA().PutAsJsonAsync(B($"gestione/commesse/{_commessa}/fasi/{fase}/vincoli"), corpo);

    [Fact]
    public async Task Vincoli_delle_fasi()
    {
        var x = await Leggi<CommessaDto>(await VincoliAsync(_fase2, new { dopoFaseId = _fase1, dipendentePreferitoId = _operatore }));
        Assert.Equal(_fase1, x.Fasi.Single(f => f.Id == _fase2).DopoFaseId);

        Assert.Equal(HttpStatusCode.BadRequest, (await VincoliAsync(_fase1, new { dopoFaseId = _fase2 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await VincoliAsync(_fase1, new { dopoFaseId = _fase1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await VincoliAsync(_fase1, new { dopoFaseId = _faseB })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await VincoliAsync(_fase1, new { dipendentePreferitoId = _operatoreB })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await VincoliAsync(_fase1, new { nonPrimaDel = Giorno(20), entroIl = Giorno(19) })).StatusCode);
    }

    // --- Simulazione ---

    private async Task<SimulazioneDto> SimulaAsync()
        => await Leggi<SimulazioneDto>(await _d.UfficioA().PostAsJsonAsync(P("/simula"), new { lunedi = Giorno(15) }));

    private Task<HttpResponseMessage> ConfermaAsync(IEnumerable<PropostaDto> proposte) => _d.UfficioA().PostAsJsonAsync(
        P("/conferma"), new { proposte = proposte.Select(p => new { p.FaseId, p.DipendenteId, p.Data, p.Minuti }) });

    [Fact]
    public async Task Proposta_e_conferma()
    {
        await VincoliAsync(_fase2, new { dopoFaseId = _fase1 });
        var s = await SimulaAsync();
        Assert.Equal((Giorno(15), Giorno(19)), (s.Dal, s.Al));
        Assert.Equal(720, s.Proposte.Sum(p => p.Minuti));
        Assert.True(s.Proposte.Single(p => p.FaseId == _fase2).Data > s.Proposte.Single(p => p.FaseId == _fase1).Data);
        // La proposta non salva niente.
        Assert.Empty(await Ottieni<List<LavoroPianificatoDto>>(_d.UfficioA(), P("?dal=2027-03-15&al=2027-03-19")));

        Assert.Equal(HttpStatusCode.OK, (await ConfermaAsync(s.Proposte)).StatusCode);
        Assert.Equal(2, (await Ottieni<List<LavoroPianificatoDto>>(_d.UfficioA(), P("?dal=2027-03-15&al=2027-03-19"))).Count);
        // Rifarlo consumerebbe un residuo che non c'è più.
        Assert.Equal(HttpStatusCode.Conflict, (await ConfermaAsync(s.Proposte)).StatusCode);
    }

    [Fact]
    public async Task Conferma_dopo_che_una_fase_e_stata_completata_non_crea_niente()
    {
        var s = await SimulaAsync();
        await ModificaAsync(db => db.FasiCommessa.Where(f => f.Id == _fase2).ExecuteUpdateAsync(u => u.SetProperty(f => f.Stato, StatoFase.Fatta)));
        Assert.Equal(HttpStatusCode.Conflict, (await ConfermaAsync(s.Proposte)).StatusCode);
        Assert.Equal(0, await _f.LeggiAsync(db => db.LavoriPianificati.IgnoreQueryFilters().CountAsync()));
    }

    // --- Permessi e isolamento ---

    [Fact]
    public async Task Isolamento_e_permessi()
    {
        var x = await PianificaAsync();
        foreach (var url in new[] { "", "/da-pianificare", "/occupazione?dal=2027-03-11&al=2027-03-11", "/posti?dal=2027-03-11&al=2027-03-11", $"/{x.Id}" })
            Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().GetAsync(P(url))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().PostAsJsonAsync(P("/simula"), new { lunedi = Giorno(15) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().GetAsync(P($"/{x.Id}"))).StatusCode);

        var altra = $"/api/v1/aziende/{_d.AziendaB}/gestione/pianificazione";
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().DeleteAsync($"{altra}/{x.Id}")).StatusCode);
        var conferma = await _d.UfficioA().PostAsJsonAsync(P("/conferma"),
            new { proposte = new[] { new { faseId = _faseB, dipendenteId = _operatore, data = Giorno(15), minuti = 60 } } });
        Assert.Equal(HttpStatusCode.BadRequest, conferma.StatusCode);
    }

    // --- Agenda e ore ---

    [Fact]
    public async Task Agenda_propria_senza_importi_e_ore_collegate()
    {
        var mio = await PianificaAsync(Lavoro(data: Oggi, minuti: 240));
        await PianificaAsync(Lavoro(dipendente: _ufficio, data: Oggi));

        var r = await _d.OperatoreA().GetAsync(B($"agenda?dipendenteId={_ufficio}"));
        var testo = (await r.Content.ReadAsStringAsync()).ToLowerInvariant();
        foreach (var vietata in new[] { "costo", "prezzo", "ricavo", "importo", "tariffa" }) Assert.DoesNotContain(vietata, testo);
        var voce = Assert.Single(await Leggi<List<AgendaVoceDto>>(r));
        Assert.Equal((mio.Id, _fase1, 240, 0), (voce.LavoroId, voce.FaseId, voce.Minuti, voce.Registrati));

        var ore = await _d.OperatoreA().PostAsJsonAsync(B("ore"),
            new { data = Oggi, commessaId = _commessa, faseId = _fase1, minuti = 240, lavoroPianificatoId = mio.Id });
        Assert.Equal(HttpStatusCode.Created, ore.StatusCode);
        voce = Assert.Single(await Ottieni<List<AgendaVoceDto>>(_d.OperatoreA(), B("agenda")));
        Assert.Equal(240, voce.Registrati);

        // Un collegamento non più valido non blocca le ore.
        var altre = await _d.OperatoreA().PostAsJsonAsync(B("ore"),
            new { data = Oggi, commessaId = _commessa, faseId = _fase2, minuti = 60, lavoroPianificatoId = mio.Id });
        Assert.Equal(HttpStatusCode.Created, altre.StatusCode);
        Assert.Equal(240, Assert.Single(await Ottieni<List<AgendaVoceDto>>(_d.OperatoreA(), B("agenda"))).Registrati);
    }

    // --- Calendario ---

    private async Task<LinkCalendarioDto> LinkAsync() => await Ottieni<LinkCalendarioDto>(_d.OperatoreA(), B("calendario"));
    private Task<HttpResponseMessage> FeedAsync(LinkCalendarioDto link) => _f.CreateClient().GetAsync(new Uri(link.Url).PathAndQuery);

    [Fact]
    public async Task Feed_spostamento_rigenerazione_e_disattivazione()
    {
        var x = await PianificaAsync();
        var link = await LinkAsync();
        Assert.Equal(link, await LinkAsync());
        var feed = await (await FeedAsync(link)).Content.ReadAsStringAsync();
        Assert.Contains($"UID:lavoro-{x.Id}@allestimenti", feed);
        Assert.Contains("DTSTART;VALUE=DATE:20270311", feed);
        Assert.Contains("Impianto elettrico", feed);

        await _d.UfficioA().PostAsJsonAsync(P($"/{x.Id}/sposta"), new { data = Giorno(12), dipendenteId = _operatore, x.Xmin });
        feed = await (await FeedAsync(link)).Content.ReadAsStringAsync();
        Assert.Equal(2, feed.Split($"UID:lavoro-{x.Id}@").Length);
        Assert.Contains("DTSTART;VALUE=DATE:20270312", feed);
        Assert.Contains("SEQUENCE:1", feed);

        var nuovo = await Leggi<LinkCalendarioDto>(await _d.OperatoreA().PostAsync(B("calendario/rigenera"), null));
        Assert.Equal(HttpStatusCode.NotFound, (await FeedAsync(link)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await FeedAsync(nuovo)).StatusCode);

        await ModificaAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == _operatore)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.Attivo, false)));
        Assert.Equal(HttpStatusCode.NotFound, (await FeedAsync(nuovo)).StatusCode);
    }

    // --- Promemoria ---

    [Fact]
    public async Task Promemoria_senza_token_valido()
    {
        var anonimo = _f.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostAsync("/internal/promemoria/esegui", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostAsync("/internal/promemoria/chiusura-mese", null)).StatusCode);
        // Un token dell'app (Firebase) non basta: emittente diverso.
        anonimo.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AppFactory.Token("uid", _d.EmailAdminA));
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostAsync("/internal/promemoria/esegui", null)).StatusCode);
    }
}
