using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

[Collection("pg")]
public class AutenticazioneTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    [Fact]
    public async Task Senza_token_401_con_problem_details()
    {
        var r = await _f.CreateClient().GetAsync("/api/v1/me");
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Health_e_pubblico()
    {
        var r = await _f.CreateClient().GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    [Fact]
    public async Task Token_con_audience_diversa_401()
    {
        var c = _f.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            AppFactory.Token("u1", "a@test.it", audience: "altro-progetto"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Token_scaduto_401()
    {
        var c = _f.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            AppFactory.Token("u1", "a@test.it", scadenza: DateTime.UtcNow.AddMinutes(-30)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Email_non_verificata_403()
    {
        var r = await _f.Client("u-nv", "nv@test.it", verificata: false).GetAsync("/api/v1/me");
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Contains("email-non-verificata", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Primo_accesso_crea_utente_e_collega_dipendenti_in_piu_aziende()
    {
        var email = "Mario.Rossi@Test.it";
        int a = 0, b = 0;
        await _f.SeedAsync(async db =>
        {
            var x = new Azienda { RagioneSociale = "Verde Brianza" };
            var y = new Azienda { RagioneSociale = "Giardini Rossi" };
            db.Aziende.AddRange(x, y);
            await db.SaveChangesAsync();
            (a, b) = (x.Id, y.Id);
            db.Dipendenti.Add(AppFactory.NuovoDipendente(a, email));
            db.Dipendenti.Add(AppFactory.NuovoDipendente(b, email.ToUpperInvariant(), RuoloDipendente.Amministratore));
            await db.SaveChangesAsync();
        });

        var me = await _f.Client("uid-mario", email, name: "Mario Rossi").MeAsync();

        Assert.NotNull(me);
        Assert.Equal(2, me!.Aziende.Count);
        Assert.Contains(me.Aziende, x => x.Id == a && x.Ruolo == "Operatore");
        Assert.Contains(me.Aziende, x => x.Id == b && x.Ruolo == "Amministratore");
        Assert.Equal("Mario Rossi", me.NomeVisualizzato);
        Assert.False(me.GestorePiattaforma);
        Assert.Equal(1, await _f.LeggiAsync(db => db.Utenti.CountAsync(u => u.FirebaseUid == "uid-mario")));
    }

    [Fact]
    public async Task Me_non_espone_uid_firebase()
    {
        var json = await (await _f.Client("uid-segreto-123", "x@test.it").GetAsync("/api/v1/me")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("uid-segreto-123", json);
        Assert.DoesNotContain("firebase", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Account_non_censito_ha_elenco_aziende_vuoto()
    {
        var me = await _f.Client("uid-estraneo", "estraneo@test.it").MeAsync();
        Assert.Empty(me!.Aziende);
    }

    [Fact]
    public async Task Dipendente_censito_dopo_il_primo_login_viene_collegato_al_login_successivo()
    {
        var c = _f.Client("uid-tardi", "tardi@test.it");
        Assert.Empty((await c.MeAsync())!.Aziende);

        await _f.SeedAsync(async db =>
        {
            var az = new Azienda { RagioneSociale = "Tardiva" };
            db.Aziende.Add(az);
            await db.SaveChangesAsync();
            db.Dipendenti.Add(AppFactory.NuovoDipendente(az.Id, "tardi@test.it"));
            await db.SaveChangesAsync();
        });

        Assert.Single((await c.MeAsync())!.Aziende);
    }

    [Fact]
    public async Task Primo_accesso_con_richieste_contemporanee_crea_un_solo_utente()
    {
        var c = _f.Client("uid-insieme", "insieme@test.it");

        var risposte = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => c.GetAsync("/api/v1/me")));

        Assert.All(risposte, r => Assert.True(r.IsSuccessStatusCode, r.StatusCode.ToString()));
        Assert.Equal(1, await _f.LeggiAsync(db => db.Utenti.CountAsync(u => u.FirebaseUid == "uid-insieme")));
    }

    [Fact]
    public async Task Dipendente_gia_collegato_non_viene_ricollegato()
    {
        int primoUtente = 0, dip = 0;
        await _f.SeedAsync(async db =>
        {
            var az = new Azienda { RagioneSociale = "Collegata" };
            var u = new Utente { FirebaseUid = "uid-primo", Email = "x@test.it" };
            db.AddRange(az, u);
            await db.SaveChangesAsync();
            primoUtente = u.Id;
            var d = AppFactory.NuovoDipendente(az.Id, "condiviso@test.it", utenteId: u.Id);
            db.Dipendenti.Add(d);
            await db.SaveChangesAsync();
            dip = d.Id;
        });

        var me = await _f.Client("uid-secondo", "condiviso@test.it").MeAsync();

        Assert.Empty(me!.Aziende);
        Assert.Equal(primoUtente, await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(d => d.Id == dip).Select(d => d.UtenteId!.Value).SingleAsync()));
    }
}
