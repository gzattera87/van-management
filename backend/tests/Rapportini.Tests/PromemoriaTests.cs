using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

/// <summary>add-promemoria: dispositivi, preferenze, promemoria giornaliero e di chiusura, notifica di proposta, OIDC.</summary>
[Collection("pg")]
public class PromemoriaTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    // Le aziende nascono il 1° ottobre 2025, poi l'orologio avanza (FakeTimeProvider non torna indietro).
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2025, 10, 1, 8, 0, 0, TimeSpan.Zero));
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg, orologio: _clock);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly DateOnly Lun3 = new(2025, 11, 3);

    /// <summary>Ora di Roma (novembre/dicembre: UTC+1) del giorno indicato.</summary>
    private void Alle(DateOnly giorno, int ora, int minuti = 0)
        => _clock.SetUtcNow(new DateTimeOffset(giorno.Year, giorno.Month, giorno.Day, ora, minuti, 0, TimeSpan.FromHours(1)).ToUniversalTime());

    private static string Admin(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/admin/{percorso}";
    private static string Op(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private sealed record Persona(int Id, string Email, HttpClient Client, string Token);

    private sealed record Scenario(DueAziende D, HttpClient AdminA, Persona Luca, Persona Marco, Persona Ahmed, Persona Sara,
        int Tosatura, int Cliente, int Villa);

    /// <summary>Un dipendente in più nell'azienda, già collegato al suo account e con un dispositivo registrato.</summary>
    private async Task<Persona> PersonaAsync(int aziendaId, string nome, RuoloDipendente ruolo = RuoloDipendente.Operatore,
        string? email = null)
    {
        email ??= $"{nome.ToLowerInvariant()}-{Guid.NewGuid():N}@test.it";
        var dip = AppFactory.NuovoDipendente(aziendaId, email, ruolo);
        dip.Nome = nome;
        await _f.SeedAsync(async db => { db.Dipendenti.Add(dip); await db.SaveChangesAsync(); });
        var c = _f.Client("uid-" + email, email);
        var token = $"tok-{nome}-{Guid.NewGuid():N}";
        await RegistraDispositivo(c, token);
        return new Persona(dip.Id, email, c, token);
    }

    private static async Task RegistraDispositivo(HttpClient c, string token)
    {
        var r = await c.PostAsJsonAsync("/api/v1/dispositivi", new { tokenFcm = token });
        Assert.True(r.StatusCode == HttpStatusCode.NoContent, await r.Content.ReadAsStringAsync());
    }

    private async Task<Scenario> PreparaAsync()
    {
        var d = await _f.CreaDueAziendeAsync();
        // L'amministratore di A non registra ore: non riceve il promemoria giornaliero.
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == d.AziendaA && x.Email == d.EmailAdminA)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RegistraOre, false)));
        var luca = await PersonaAsync(d.AziendaA, "Luca");
        var marco = await PersonaAsync(d.AziendaA, "Marco");
        var ahmed = await PersonaAsync(d.AziendaA, "Ahmed");
        var sara = await PersonaAsync(d.AziendaA, "Sara");
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == d.AziendaA)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CostoOrario, 32.00m)));

        var admin = d.AdminA();
        var r = await admin.PostAsJsonAsync(Admin(d.AziendaA, "tipi-attivita"), new { nome = "Tosatura prato" });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        var tosatura = (await Leggi<JsonElement>(r)).GetProperty("id").GetInt32();
        r = await admin.PostAsJsonAsync(Admin(d.AziendaA, "clienti"), new
        {
            tipo = "Privato", nome = "Giulia Verdi",
            indirizzi = new object[] { new { etichetta = "Villa", via = "Via Roma 12", cap = "20900", comune = "Monza", provincia = "MB", predefinito = true } },
        });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        var cliente = await Leggi<ClienteDto>(r);
        return new Scenario(d, admin, luca, marco, ahmed, sara, tosatura, cliente.Id, cliente.Indirizzi[0].Id);
    }

    private static async Task<InterventoDto> Registra(Scenario s, Persona p, DateOnly data, int minuti, params int[] colleghi)
    {
        var r = await p.Client.PostAsJsonAsync(Op(s.D.AziendaA, "interventi"), new
        {
            data = data.ToString("yyyy-MM-dd"), clienteId = s.Cliente, indirizzoClienteId = s.Villa, mezzoId = (int?)null,
            attivita = new object[] { new { tipoAttivitaId = s.Tosatura, minuti } }, colleghiIds = colleghi,
        });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<InterventoDto>(r);
    }

    private async Task<EsecuzionePromemoriaDto> Esegui(string azione = "esegui")
    {
        var r = await _f.ClientScheduler().PostAsync($"/internal/promemoria/{azione}", null);
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        return await Leggi<EsecuzionePromemoriaDto>(r);
    }

    // --- 4.1 Selezione dei destinatari ---

    [Fact]
    public async Task Promemoria_solo_a_chi_non_ha_registrato_nulla_e_al_massimo_uno_al_giorno()
    {
        var s = await PreparaAsync();
        Alle(Lun3, 10);
        await Registra(s, s.Luca, Lun3, 120);
        var r = await s.Sara.Client.PostAsJsonAsync(Op(s.D.AziendaA, "assenze"), new { dal = "2025-11-03", tipo = "Ferie", giornataIntera = true });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        Assert.Equal(new PreferenzeDto(true), await s.Ahmed.Client.GetFromJsonAsync<PreferenzeDto>(Op(s.D.AziendaA, "preferenze"), Json));
        r = await s.Ahmed.Client.PutAsJsonAsync(Op(s.D.AziendaA, "preferenze"), new { promemoriaAttivi = false });
        Assert.Equal(new PreferenzeDto(false), await Leggi<PreferenzeDto>(r));

        // Prima dell'orario (18:30): niente.
        Alle(Lun3, 18, 15);
        Assert.Equal(0, (await Esegui()).Notifiche);
        Assert.Empty(_f.Fcm.Inviati);

        // Dopo l'orario: solo Marco (Luca ha un intervento, Sara un'assenza, Ahmed li ha disattivati,
        // l'amministratore non registra ore).
        Alle(Lun3, 18, 45);
        Assert.Equal(new EsecuzionePromemoriaDto(1, 1), await Esegui());
        var m = Assert.Single(_f.Fcm.Inviati);
        Assert.Equal((s.Marco.Token, TestiNotifiche.Titolo, TestiNotifiche.PromemoriaGiornaliero, $"/oggi/nuovo?azienda={s.D.AziendaA}"),
            (m.Token, m.Titolo, m.Testo, m.Link));

        // Il job si ripete (ogni 15 minuti, o due volte per un ritardo): nessun secondo promemoria oggi.
        Alle(Lun3, 19, 0);
        Assert.Equal(0, (await Esegui()).Notifiche);
        Assert.Single(_f.Fcm.Inviati);
        Assert.Equal(Lun3, await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.Id == s.Marco.Id)
            .Select(x => x.UltimoPromemoriaIl).FirstAsync()));

        // Il giorno dopo: tutti quelli senza registrazioni (Luca e Sara compresi), Ahmed ancora escluso.
        _f.Fcm.Svuota();
        Alle(Lun3.AddDays(1), 18, 30);
        Assert.Equal(3, (await Esegui()).Notifiche);
        Assert.Equal(new[] { s.Luca.Token, s.Marco.Token, s.Sara.Token }.Order(), _f.Fcm.Inviati.Select(x => x.Token).Order());

        // Riattivati: Ahmed torna a riceverli.
        await s.Ahmed.Client.PutAsJsonAsync(Op(s.D.AziendaA, "preferenze"), new { promemoriaAttivi = true });
        _f.Fcm.Svuota();
        Alle(Lun3.AddDays(2), 19, 0);
        await Esegui();
        Assert.Contains(_f.Fcm.Inviati, x => x.Token == s.Ahmed.Token);
    }

    [Theory]
    [InlineData(2025, 11, 1)]  // sabato (e Ognissanti)
    [InlineData(2025, 11, 2)]  // domenica
    [InlineData(2025, 12, 8)]  // lunedì, Immacolata
    [InlineData(2025, 12, 25)] // giovedì, Natale
    public async Task Nessun_promemoria_nei_giorni_non_lavorativi(int anno, int mese, int giorno)
    {
        await PreparaAsync();
        Alle(new DateOnly(anno, mese, giorno), 20);
        Assert.Equal(0, (await Esegui()).Notifiche);
        Assert.Empty(_f.Fcm.Inviati);
    }

    [Fact]
    public async Task Dipendente_disattivato_o_senza_account_non_riceve_il_promemoria()
    {
        var s = await PreparaAsync();
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.Id == s.Sara.Id)
            .ExecuteUpdateAsync(x => x.SetProperty(d => d.Attivo, false)));
        // Mai entrato nell'app: nessun utente collegato, nessun dispositivo.
        await _f.SeedAsync(async db =>
        {
            db.Dipendenti.Add(AppFactory.NuovoDipendente(s.D.AziendaA, $"nuovo-{Guid.NewGuid():N}@test.it"));
            await db.SaveChangesAsync();
        });
        Alle(Lun3, 18, 30);
        await Esegui();
        Assert.DoesNotContain(_f.Fcm.Inviati, x => x.Token == s.Sara.Token);
        Assert.Equal(new[] { s.Luca.Token, s.Marco.Token, s.Ahmed.Token }.Order(), _f.Fcm.Inviati.Select(x => x.Token).Order());
    }

    // --- 4.2 Endpoint interni protetti ---

    [Theory]
    [InlineData("esegui")]
    [InlineData("chiusura-mese")]
    public async Task Endpoint_interni_solo_con_il_token_OIDC_del_service_account(string azione)
    {
        var d = await _f.CreaDueAziendeAsync();
        var url = $"/internal/promemoria/{azione}";

        Assert.Equal(HttpStatusCode.Unauthorized, (await _f.CreateClient().PostAsync(url, null)).StatusCode);
        // Token Firebase valido per /api: issuer diverso.
        Assert.Equal(HttpStatusCode.Unauthorized, (await d.AdminA().PostAsync(url, null)).StatusCode);
        // Token OIDC di Google ma per un altro servizio (audience).
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _f.ClientScheduler(AppFactory.TokenScheduler(audience: "https://altro-servizio.a.run.app")).PostAsync(url, null)).StatusCode);
        // Firmato bene ma da un altro service account, o con email non verificata.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _f.ClientScheduler(AppFactory.TokenScheduler(email: "intruso@altro.iam.gserviceaccount.com")).PostAsync(url, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _f.ClientScheduler(AppFactory.TokenScheduler(verificata: false)).PostAsync(url, null)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _f.ClientScheduler().PostAsync(url, null)).StatusCode);
        // Il token di Cloud Scheduler non apre l'API degli utenti.
        var c = _f.ClientScheduler();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/v1/me")).StatusCode);
    }

    // --- 4.3 Token non più registrato ---

    [Fact]
    public async Task Token_non_registrato_viene_eliminato_gli_altri_restano()
    {
        var s = await PreparaAsync();
        var vecchio = "tok-vecchio-telefono-" + Guid.NewGuid().ToString("N");
        await RegistraDispositivo(s.Marco.Client, vecchio);
        _f.Fcm.NonRegistrati.Add(vecchio);

        Alle(Lun3, 18, 30);
        var esito = await Esegui();
        Assert.Contains(_f.Fcm.Inviati, x => x.Token == s.Marco.Token);
        Assert.DoesNotContain(_f.Fcm.Inviati, x => x.Token == vecchio);
        Assert.Equal(esito.Inviati, _f.Fcm.Inviati.Count);

        var tokenMarco = await _f.LeggiAsync(db => db.DispositiviNotifiche.Where(x => x.Utente!.Email == s.Marco.Email)
            .Select(x => x.TokenFcm).ToListAsync());
        Assert.Equal([s.Marco.Token], tokenMarco);
    }

    // --- 4.4 Più aziende ---

    [Fact]
    public async Task Piu_aziende_con_orari_e_fusi_diversi_un_promemoria_per_azienda()
    {
        var d = await _f.CreaDueAziendeAsync();
        // A: 18:30 a Roma (predefinito). B: 18:00 a New York.
        var impB = (await d.AdminB().GetFromJsonAsync<ImpostazioniDto>(Admin(d.AziendaB, "impostazioni"), Json))!;
        Assert.Equal((new TimeOnly(18, 30), "Europe/Rome"), (impB.OrarioPromemoria, impB.FusoOrario));
        var r = await d.AdminB().PutAsJsonAsync(Admin(d.AziendaB, "impostazioni"), impB with { OrarioPromemoria = new TimeOnly(18, 0), FusoOrario = "America/New_York" });
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        var aggiornate = await Leggi<ImpostazioniDto>(r);
        Assert.Equal((new TimeOnly(18, 0), "America/New_York"), (aggiornate.OrarioPromemoria, aggiornate.FusoOrario));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await d.AdminB().PutAsJsonAsync(Admin(d.AziendaB, "impostazioni"), impB with { FusoOrario = "Europe/Atlantide" })).StatusCode);
        // L'operatore non cambia l'orario dell'azienda.
        Assert.Equal(HttpStatusCode.Forbidden, (await d.OperatoreB().PutAsJsonAsync(Admin(d.AziendaB, "impostazioni"), impB)).StatusCode);

        // Un consulente dipendente di entrambe, con un solo telefono; in B ha disattivato nulla.
        var email = $"consulente-{Guid.NewGuid():N}@test.it";
        await _f.SeedAsync(async db =>
        {
            db.Dipendenti.AddRange(AppFactory.NuovoDipendente(d.AziendaA, email), AppFactory.NuovoDipendente(d.AziendaB, email));
            await db.SaveChangesAsync();
        });
        var consulente = _f.Client("uid-" + email, email);
        const string token = "tok-consulente";
        await RegistraDispositivo(consulente, token);
        var (nomeA, nomeB) = await _f.LeggiAsync(async db => (
            await db.Aziende.Where(a => a.Id == d.AziendaA).Select(a => a.RagioneSociale).FirstAsync(),
            await db.Aziende.Where(a => a.Id == d.AziendaB).Select(a => a.RagioneSociale).FirstAsync()));

        // 18:45 a Roma = 12:45 a New York: solo A.
        Alle(Lun3, 18, 45);
        await Esegui();
        var primo = Assert.Single(_f.Fcm.A(token));
        Assert.Equal((nomeA, $"{TestiNotifiche.PromemoriaGiornaliero} ({nomeA})", $"/oggi/nuovo?azienda={d.AziendaA}"),
            (primo.Titolo, primo.Testo, primo.Link));

        // 00:30 a Roma (martedì) = 18:30 a New York (lunedì): B; A non ripete e martedì non è ancora l'ora.
        Alle(Lun3.AddDays(1), 0, 30);
        await Esegui();
        Assert.Equal(2, _f.Fcm.A(token).Count);
        var secondo = _f.Fcm.A(token)[1];
        Assert.Equal((nomeB, $"{TestiNotifiche.PromemoriaGiornaliero} ({nomeB})", $"/oggi/nuovo?azienda={d.AziendaB}"),
            (secondo.Titolo, secondo.Testo, secondo.Link));

        // Disattivati solo in B: in A martedì arriva, in B no.
        Assert.Equal(HttpStatusCode.OK, (await consulente.PutAsJsonAsync(Op(d.AziendaB, "preferenze"), new { promemoriaAttivi = false })).StatusCode);
        Assert.True(await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().AnyAsync(x => x.AziendaId == d.AziendaA && x.Email == email && x.PromemoriaAttivi)));
        _f.Fcm.Svuota();
        Alle(Lun3.AddDays(1), 18, 30); // martedì: A sì, a New York sono le 12:30
        await Esegui();
        Assert.Equal([d.AziendaA], _f.Fcm.A(token).Select(x => int.Parse(x.Link.Split('=')[1])));
        Alle(Lun3.AddDays(2), 1, 0); // mercoledì 01:00 a Roma = martedì 19:00 a New York: B disattivato
        await Esegui();
        Assert.Single(_f.Fcm.A(token));
    }

    // --- 1.6 Proposta di squadra ---

    [Fact]
    public async Task Proposta_di_squadra_notifica_subito_il_destinatario()
    {
        var s = await PreparaAsync();
        Alle(Lun3, 17);
        var i = await Registra(s, s.Luca, Lun3, 210, s.Marco.Id);
        var m = Assert.Single(_f.Fcm.Inviati);
        Assert.Equal((s.Marco.Token, "Luca ti ha indicato da Giulia Verdi (3 h 30): conferma", $"/oggi?azienda={s.D.AziendaA}&data=2025-11-03"),
            (m.Token, m.Testo, m.Link));

        // Modifica senza nuovi colleghi: nessuna nuova notifica; aggiungendo Ahmed, solo lui.
        var r = await s.Luca.Client.PutAsJsonAsync(Op(s.D.AziendaA, $"interventi/{i.Id}"), new
        {
            data = "2025-11-03", clienteId = s.Cliente, indirizzoClienteId = s.Villa, mezzoId = (int?)null,
            attivita = new object[] { new { tipoAttivitaId = s.Tosatura, minuti = 45 } }, colleghiIds = new[] { s.Marco.Id, s.Ahmed.Id },
        });
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        Assert.Equal(2, _f.Fcm.Inviati.Count);
        Assert.Equal((s.Ahmed.Token, "Luca ti ha indicato da Giulia Verdi (45 min): conferma"), (_f.Fcm.Inviati[1].Token, _f.Fcm.Inviati[1].Testo));
    }

    [Theory]
    [InlineData(210, "3 h 30")]
    [InlineData(180, "3 h")]
    [InlineData(45, "45 min")]
    [InlineData(65, "1 h 05")]
    public void Durata_nel_testo(int minuti, string atteso) => Assert.Equal(atteso, TestiNotifiche.Durata(minuti));

    // --- 1.7 Chiusura del mese ---

    [Fact]
    public async Task Chiusura_del_mese_agli_amministratori_delle_aziende_con_il_mese_aperto()
    {
        var d = await _f.CreaDueAziendeAsync();
        var adminA = d.AdminA();
        await RegistraDispositivo(adminA, "tok-admin-a");
        await RegistraDispositivo(d.AdminB(), "tok-admin-b");
        await RegistraDispositivo(d.OperatoreA(), "tok-op-a");
        // B ha chiuso novembre.
        await _f.SeedAsync(async db =>
        {
            db.PeriodiMensili.Add(new PeriodoMensile { AziendaId = d.AziendaB, Anno = 2025, Mese = 11, Stato = StatoPeriodo.Chiuso });
            await db.SaveChangesAsync();
        });
        // Un'azienda nata a dicembre non riceve il promemoria per novembre.
        Alle(new DateOnly(2025, 12, 1), 10);
        var c = await _f.CreaDueAziendeAsync();
        await RegistraDispositivo(c.AdminA(), "tok-admin-nuova");

        Alle(new DateOnly(2025, 12, 3), 9);
        Assert.Equal(1, (await Esegui("chiusura-mese")).Notifiche);
        var m = Assert.Single(_f.Fcm.Inviati);
        Assert.Equal(("tok-admin-a", "Novembre non è ancora chiuso", $"/mese?azienda={d.AziendaA}"), (m.Token, m.Testo, m.Link));

        // In verifica non basta: va chiuso.
        _f.Fcm.Svuota();
        Assert.Equal(HttpStatusCode.OK, (await adminA.PostAsJsonAsync(Admin(d.AziendaA, "periodi/2025/11/avvia-verifica"), new { })).StatusCode);
        Assert.Equal(1, (await Esegui("chiusura-mese")).Notifiche);
    }

    // --- 1.2 Dispositivi ---

    [Fact]
    public async Task Dispositivi_upsert_per_utente_ed_eliminazione_solo_del_proprio()
    {
        var d = await _f.CreaDueAziendeAsync();
        var a = d.OperatoreA();
        var b = d.OperatoreB();
        const string token = "tok-telefono-condiviso:APA91b_x-1";

        await RegistraDispositivo(a, token);
        await RegistraDispositivo(a, token); // ripetuto: nessun doppione
        Assert.Equal(1, await _f.LeggiAsync(db => db.DispositiviNotifiche.CountAsync(x => x.TokenFcm == token)));

        // Stesso telefono, altro account: il token passa a B.
        await RegistraDispositivo(b, token);
        Assert.Equal(d.EmailOperatoreB, await _f.LeggiAsync(db => db.DispositiviNotifiche.Where(x => x.TokenFcm == token)
            .Select(x => x.Utente!.Email).FirstAsync()));

        // A non può eliminare il token di B (204 senza effetto); B sì.
        Assert.Equal(HttpStatusCode.NoContent, (await a.DeleteAsync($"/api/v1/dispositivi/{Uri.EscapeDataString(token)}")).StatusCode);
        Assert.Equal(1, await _f.LeggiAsync(db => db.DispositiviNotifiche.CountAsync(x => x.TokenFcm == token)));
        Assert.Equal(HttpStatusCode.NoContent, (await b.DeleteAsync($"/api/v1/dispositivi/{Uri.EscapeDataString(token)}")).StatusCode);
        Assert.Equal(0, await _f.LeggiAsync(db => db.DispositiviNotifiche.CountAsync(x => x.TokenFcm == token)));

        // Validazione e autenticazione.
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync("/api/v1/dispositivi", new { tokenFcm = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync("/api/v1/dispositivi", new { tokenFcm = "con spazi" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _f.CreateClient().PostAsJsonAsync("/api/v1/dispositivi", new { tokenFcm = "x" })).StatusCode);
        // Le preferenze sono per azienda: in un'azienda non propria 404.
        Assert.Equal(HttpStatusCode.NotFound, (await a.GetAsync(Op(d.AziendaB, "preferenze"))).StatusCode);
    }
}
