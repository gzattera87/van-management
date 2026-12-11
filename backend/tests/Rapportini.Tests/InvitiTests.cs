using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

public class InvitiUnitTests
{
    [Fact]
    public void Codice_di_32_caratteri_sicuri_per_url_e_sempre_diverso()
    {
        var codici = Enumerable.Range(0, 1000).Select(_ => GeneratoreCodici.Nuovo(24)).ToList();

        Assert.All(codici, c => Assert.Matches("^[A-Za-z0-9_-]{32}$", c));
        Assert.Equal(codici.Count, codici.Distinct().Count());
    }

    private static LinkApp Link(params (string Chiave, string Valore)[] valori) => new(new ConfigurationBuilder()
        .AddInMemoryCollection(valori.ToDictionary(v => v.Chiave, v => (string?)v.Valore)).Build());

    [Fact]
    public void Link_con_Origin_ammessa()
        => Assert.Equal("http://localhost:8100/invito/abc",
            Link(("Notifiche:UrlApp", "https://app.example.it")).Invito("http://localhost:8100", "abc"));

    [Fact]
    public void Link_con_Origin_estranea_usa_l_indirizzo_configurato()
        => Assert.Equal("https://app.example.it/invito/abc",
            Link(("Notifiche:UrlApp", "https://app.example.it/")).Invito("https://truffa.example.com", "abc"));

    [Fact]
    public void Link_senza_indirizzo_configurato_usa_il_sito_Firebase()
        => Assert.Equal("https://progetto.web.app/invito/abc",
            Link(("Firebase:ProjectId", "progetto"), ("Notifiche:UrlApp", "")).Invito(null, "abc"));
}

/// <summary>add-invitation-link-qr-code: generazione, revoca, anteprima e accettazione degli inviti.</summary>
[Collection("pg")]
public class InvitiTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly FakeTimeProvider _orologio = new(new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero));
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _admin = null!;
    private int _lucaId;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg, orologio: _orologio);
        _d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(async db =>
        {
            var luca = AppFactory.NuovoDipendente(_d.AziendaA, "luca.bianchi@test.it");
            luca.Nome = "Luca"; luca.Cognome = "Bianchi"; luca.CostoOrario = 32.00m;
            db.Dipendenti.Add(luca);
            await db.SaveChangesAsync();
            _lucaId = luca.Id;
        });
        _admin = _d.AdminA();
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;
    private string Dipendenti(string percorso) => $"/api/v1/aziende/{_d.AziendaA}/admin/dipendenti/{percorso}";
    private string UrlInvito(int? id = null) => Dipendenti($"{id ?? _lucaId}/invito");
    private static string Codice(InvitoDto invito) => invito.Link[(invito.Link.LastIndexOf('/') + 1)..];
    private HttpClient Persona(string uid = "uid-luca", string email = "luca.b.92@test.it") => _f.Client(uid, email);

    private async Task<string> GeneraAsync()
    {
        var r = await _admin.PostAsync(UrlInvito(), null);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return Codice(await Leggi<InvitoDto>(r));
    }

    private Task<Dipendente> LucaAsync() => _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().AsNoTracking()
        .SingleAsync(d => d.Id == _lucaId));

    private async Task<HttpStatusCode> Anteprima(string codice)
        => (await Persona("uid-curioso", "curioso@test.it").GetAsync($"/api/v1/inviti/{codice}")).StatusCode;

    // --- Schema ---

    [Fact]
    public async Task La_migration_impone_codice_unico_un_solo_invito_aperto_e_coerenza_dell_uso()
    {
        async Task<PostgresException> Rifiutato(InvitoDipendente invito)
        {
            var e = await Assert.ThrowsAsync<DbUpdateException>(() => _f.SeedAsync(db =>
            {
                db.InvitiDipendenti.Add(invito);
                return db.SaveChangesAsync();
            }));
            return Assert.IsType<PostgresException>(e.InnerException);
        }
        InvitoDipendente Nuovo(string codice, int dipendenteId) => new()
        {
            AziendaId = _d.AziendaA, DipendenteId = dipendenteId, CreatoDaId = _lucaId, Codice = codice,
            ScadeIl = _orologio.GetUtcNow().AddDays(7),
        };
        await _f.SeedAsync(db =>
        {
            db.InvitiDipendenti.Add(Nuovo("primo", _lucaId));
            return db.SaveChangesAsync();
        });
        var altro = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(d => d.Email == _d.EmailOperatoreA).Select(d => d.Id).SingleAsync());

        Assert.Equal("IX_InvitiDipendenti_Codice", (await Rifiutato(Nuovo("primo", altro))).ConstraintName);
        Assert.Equal("UX_InvitiDipendenti_Aperto", (await Rifiutato(Nuovo("secondo", _lucaId))).ConstraintName);
        var incoerente = Nuovo("terzo", altro);
        incoerente.UsatoIl = _orologio.GetUtcNow();
        Assert.Equal("CK_InvitoDipendente_Uso", (await Rifiutato(incoerente)).ConstraintName);
    }

    // --- Amministratore ---

    [Fact]
    public async Task Primo_invito_valido_sette_giorni_e_riletto_senza_rigenerarlo()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.GetAsync(UrlInvito())).StatusCode);

        var r = await _admin.PostAsync(UrlInvito(), null);

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var invito = await Leggi<InvitoDto>(r);
        Assert.Equal(_orologio.GetUtcNow().AddDays(7), invito.ScadeIl);
        Assert.Equal(_orologio.GetUtcNow(), invito.CreatoIl);
        Assert.Equal("Nome Cognome", invito.CreatoDaNome);
        Assert.Matches("^https://test-project\\.web\\.app/invito/[A-Za-z0-9_-]{32}$", invito.Link);
        Assert.Equal(invito, await _admin.GetFromJsonAsync<InvitoDto>(UrlInvito(), Json));
    }

    [Fact]
    public async Task Un_nuovo_invito_sostituisce_il_precedente()
    {
        var primo = await GeneraAsync();
        var secondo = await GeneraAsync();

        Assert.Equal(HttpStatusCode.Gone, await Anteprima(primo));
        Assert.Equal(HttpStatusCode.OK, await Anteprima(secondo));
    }

    [Fact]
    public async Task Niente_invito_per_un_dipendente_collegato_o_disattivato()
    {
        var collegato = await Persona("uid-x", "luca.bianchi@test.it").GetAsync("/api/v1/me");
        Assert.Equal(HttpStatusCode.OK, collegato.StatusCode);
        var r = await _admin.PostAsync(UrlInvito(), null);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Contains("ha già un account collegato", (await Leggi<JsonElement>(r)).GetProperty("title").GetString());

        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == _lucaId)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.UtenteId, (int?)null).SetProperty(d => d.Attivo, false)));
        r = await _admin.PostAsync(UrlInvito(), null);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("Il dipendente è disattivato", (await Leggi<JsonElement>(r)).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Revoca_esplicita_poi_non_ci_sono_inviti_attivi()
    {
        var codice = await GeneraAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(UrlInvito())).StatusCode);
        Assert.Equal(HttpStatusCode.Gone, await Anteprima(codice));
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.GetAsync(UrlInvito())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.DeleteAsync(UrlInvito())).StatusCode);
    }

    [Fact]
    public async Task La_disattivazione_revoca_l_invito_anche_dopo_la_riattivazione()
    {
        var codice = await GeneraAsync();

        await _admin.PostAsync(Dipendenti($"{_lucaId}/disattiva"), null);
        Assert.Equal(HttpStatusCode.Gone, await Anteprima(codice));
        await _admin.PostAsync(Dipendenti($"{_lucaId}/riattiva"), null);
        Assert.Equal(HttpStatusCode.Gone, await Anteprima(codice));
    }

    [Fact]
    public async Task Il_cambio_email_revoca_l_invito()
    {
        var codice = await GeneraAsync();

        var r = await _admin.PutAsJsonAsync(Dipendenti($"{_lucaId}"), new
        {
            nome = "Luca", cognome = "Bianchi", email = "nuova@test.it", ruolo = "Operatore", registraOre = true,
            costoOrario = 32,
        });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(HttpStatusCode.Gone, await Anteprima(codice));
    }

    [Fact]
    public async Task Solo_l_amministratore_dell_azienda_gestisce_gli_inviti()
    {
        var operatore = _d.OperatoreA();
        foreach (var metodo in new[] { HttpMethod.Get, HttpMethod.Post, HttpMethod.Delete })
        {
            var r = await operatore.SendAsync(new HttpRequestMessage(metodo, UrlInvito()));
            Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
            r = await _d.AdminB().SendAsync(new HttpRequestMessage(metodo, UrlInvito()));
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        }
        var dipendenteB = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(d => d.Email == _d.EmailOperatoreB).Select(d => d.Id).SingleAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync(UrlInvito(dipendenteB))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.PostAsync(UrlInvito(dipendenteB), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.DeleteAsync(UrlInvito(dipendenteB))).StatusCode);
    }

    // --- Anteprima ---

    [Fact]
    public async Task L_anteprima_non_mostra_tariffe_ne_email()
    {
        var codice = await GeneraAsync();

        var json = await Leggi<JsonElement>(await Persona().GetAsync($"/api/v1/inviti/{codice}"));

        Assert.Equal(["aziendaId", "ragioneSociale", "nomeDipendente", "invitanteNome", "scadeIl", "giaCollegato"],
            json.EnumerateObject().Select(p => p.Name));
        Assert.Equal(_d.AziendaA, json.GetProperty("aziendaId").GetInt32());
        Assert.StartsWith("Azienda A", json.GetProperty("ragioneSociale").GetString());
        Assert.Equal("Luca Bianchi", json.GetProperty("nomeDipendente").GetString());
        Assert.Equal("Nome Cognome", json.GetProperty("invitanteNome").GetString());
        Assert.False(json.GetProperty("giaCollegato").GetBoolean());
    }

    [Fact]
    public async Task Chi_e_gia_collegato_per_email_vede_l_anteprima_con_giaCollegato()
    {
        var codice = await GeneraAsync();

        var anteprima = await Persona("uid-luca", "luca.bianchi@test.it")
            .GetFromJsonAsync<AnteprimaInvitoDto>($"/api/v1/inviti/{codice}", Json);

        Assert.True(anteprima!.GiaCollegato);
        Assert.Equal(HttpStatusCode.Gone, await Anteprima(codice)); // per chiunque altro non è più valido
    }

    [Fact]
    public async Task Scaduto_o_inesistente_danno_lo_stesso_410()
    {
        var codice = await GeneraAsync();
        _orologio.Advance(TimeSpan.FromDays(7));

        var scaduto = await Persona().GetAsync($"/api/v1/inviti/{codice}");
        var inesistente = await Persona().GetAsync("/api/v1/inviti/non-esiste");
        var accetta = await Persona().PostAsync($"/api/v1/inviti/{codice}/accetta", null);

        foreach (var r in new[] { scaduto, inesistente, accetta })
        {
            Assert.Equal(HttpStatusCode.Gone, r.StatusCode);
            Assert.Equal("Invito non più valido", (await Leggi<JsonElement>(r)).GetProperty("title").GetString());
        }
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.GetAsync(UrlInvito())).StatusCode);
    }

    [Fact]
    public async Task L_undicesimo_tentativo_in_un_minuto_riceve_429()
    {
        var client = Persona();
        for (var i = 0; i < InvitiEndpoints.TentativiAlMinuto; i++)
            Assert.Equal(HttpStatusCode.Gone, (await client.GetAsync($"/api/v1/inviti/x{i}")).StatusCode);

        var r = await client.GetAsync("/api/v1/inviti/x");

        Assert.Equal(HttpStatusCode.TooManyRequests, r.StatusCode);
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType?.MediaType);
        // Il limite è per utente.
        Assert.Equal(HttpStatusCode.Gone, (await Persona("uid-altro", "altro@test.it").GetAsync("/api/v1/inviti/x")).StatusCode);
    }

    // --- Accettazione ---

    [Fact]
    public async Task Accettando_con_un_altra_email_il_dipendente_e_collegato_con_ruolo_e_tariffa_invariati()
    {
        var codice = await GeneraAsync();
        var luca = Persona();

        var r = await luca.PostAsync($"/api/v1/inviti/{codice}/accetta", null);

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(_d.AziendaA, (await Leggi<InvitoAccettatoDto>(r)).AziendaId);
        var d = await LucaAsync();
        Assert.NotNull(d.UtenteId);
        Assert.Equal("luca.b.92@test.it", d.Email);
        Assert.Equal(RuoloDipendente.Operatore, d.Ruolo);
        Assert.Equal(32.00m, d.CostoOrario);
        var invito = await _f.LeggiAsync(db => db.InvitiDipendenti.IgnoreQueryFilters().SingleAsync());
        Assert.Equal(d.UtenteId, invito.UsatoDaUtenteId);
        Assert.Equal(HttpStatusCode.Gone, await Anteprima(codice));
        // Revocare un invito già usato: non ce ne sono di attivi.
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.DeleteAsync(UrlInvito())).StatusCode);

        // Accesso immediato e collegamento stabile ai login successivi.
        Assert.Equal(HttpStatusCode.OK, (await luca.GetAsync($"/api/v1/aziende/{_d.AziendaA}/cataloghi")).StatusCode);
        var me = await Persona().MeAsync();
        Assert.Equal(_d.AziendaA, Assert.Single(me!.Aziende).Id);
        Assert.Equal(d.UtenteId, (await LucaAsync()).UtenteId);
    }

    [Fact]
    public async Task Chi_e_gia_dipendente_dell_azienda_riceve_409_e_l_invito_resta_valido()
    {
        var codice = await GeneraAsync();

        var r = await _d.OperatoreA().PostAsync($"/api/v1/inviti/{codice}/accetta", null);

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("Il tuo account è già collegato a un altro dipendente di questa azienda",
            (await Leggi<JsonElement>(r)).GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.OK, await Anteprima(codice));
    }

    [Fact]
    public async Task Email_gia_di_un_altro_dipendente_da_409_e_l_invito_resta_valido()
    {
        var codice = await GeneraAsync();
        // L'altro dipendente con quella email è già collegato a un diverso account.
        await _d.OperatoreA().GetAsync("/api/v1/me");

        var r = await Persona("uid-doppione", _d.EmailOperatoreA).PostAsync($"/api/v1/inviti/{codice}/accetta", null);

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("Email già usata da un altro dipendente dell'azienda",
            (await Leggi<JsonElement>(r)).GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.OK, await Anteprima(codice));
        Assert.Null((await LucaAsync()).UtenteId);
    }

    [Fact]
    public async Task Dipendente_disattivato_dopo_la_generazione_da_410()
    {
        var codice = await GeneraAsync();
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == _lucaId)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.Attivo, false)));

        var r = await Persona().PostAsync($"/api/v1/inviti/{codice}/accetta", null);

        Assert.Equal(HttpStatusCode.Gone, r.StatusCode);
    }

    [Fact]
    public async Task Di_due_accettazioni_contemporanee_ne_riesce_una_sola()
    {
        var codice = await GeneraAsync();
        var primo = Persona("uid-1", "uno@test.it");
        var secondo = Persona("uid-2", "due@test.it");
        await primo.GetAsync("/api/v1/me");
        await secondo.GetAsync("/api/v1/me");

        var esiti = await Task.WhenAll(
            primo.PostAsync($"/api/v1/inviti/{codice}/accetta", null),
            secondo.PostAsync($"/api/v1/inviti/{codice}/accetta", null));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Gone], esiti.Select(r => r.StatusCode).Order());
        var vincitore = esiti[0].IsSuccessStatusCode ? "uno@test.it" : "due@test.it";
        Assert.Equal(vincitore, (await LucaAsync()).Email);
    }
}
