using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

[Collection("pg")]
public class PiattaformaTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private async Task<HttpClient> GestoreAsync()
    {
        var uid = "uid-gestore-" + Guid.NewGuid().ToString("N")[..6];
        await _f.SeedAsync(async db =>
        {
            db.Utenti.Add(new Utente { FirebaseUid = uid, Email = uid + "@test.it", GestorePiattaforma = true });
            await db.SaveChangesAsync();
        });
        return _f.Client(uid, uid + "@test.it");
    }

    private static NuovaAziendaRequest Nuova(string email) =>
        new("Giardini Rossi srl", new NuovoAmministratore("Anna", "Rossi", email));

    [Fact]
    public async Task Non_gestore_403_su_tutte_le_rotte_piattaforma()
    {
        var c = _f.Client("uid-comune", "comune@test.it");
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsJsonAsync("/api/v1/piattaforma/aziende", Nuova("a@b.it"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/v1/piattaforma/aziende")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsync("/api/v1/piattaforma/aziende/1/disattiva", null)).StatusCode);
    }

    [Fact]
    public async Task Gestore_crea_azienda_e_il_primo_amministratore_vi_accede()
    {
        var gestore = await GestoreAsync();
        var email = $"anna-{Guid.NewGuid():N}@giardinirossi.it";

        var r = await gestore.PostAsJsonAsync("/api/v1/piattaforma/aziende", Nuova(email));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var creata = await r.Content.ReadFromJsonAsync<AziendaPiattaformaDto>();

        var me = await _f.Client("uid-anna-" + creata!.Id, email).MeAsync();
        var az = Assert.Single(me!.Aziende);
        Assert.Equal(creata.Id, az.Id);
        Assert.Equal("Amministratore", az.Ruolo);
    }

    [Fact]
    public async Task Elenco_aziende_ha_solo_i_dati_della_piattaforma()
    {
        var gestore = await GestoreAsync();
        var d = await _f.CreaDueAziendeAsync();

        var json = await (await gestore.GetAsync("/api/v1/piattaforma/aziende")).Content.ReadAsStringAsync();
        var elenco = System.Text.Json.JsonSerializer.Deserialize<List<AziendaPiattaformaDto>>(json,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        var a = elenco.Single(x => x.Id == d.AziendaA);
        Assert.Equal(3, a.DipendentiAttivi);
        Assert.DoesNotContain("@test.it", json);
    }

    [Fact]
    public async Task Gestore_non_dipendente_non_vede_i_dati_dell_azienda()
    {
        var gestore = await GestoreAsync();
        var d = await _f.CreaDueAziendeAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await gestore.GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);
    }

    [Fact]
    public async Task Creazione_con_dati_non_validi_400()
    {
        var gestore = await GestoreAsync();
        var r = await gestore.PostAsJsonAsync("/api/v1/piattaforma/aziende", Nuova("non-una-email"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await gestore.PostAsJsonAsync("/api/v1/piattaforma/aziende", new { ragioneSociale = "" })).StatusCode);
    }

    [Fact]
    public async Task Disattiva_e_riattiva_azienda()
    {
        var gestore = await GestoreAsync();
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await gestore.PostAsync($"/api/v1/piattaforma/aziende/{d.AziendaA}/disattiva", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);
        Assert.Empty((await admin.MeAsync())!.Aziende);
        Assert.Equal(1, await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaA && x.Email == d.EmailAdminA)));

        Assert.Equal(HttpStatusCode.NoContent, (await gestore.PostAsync($"/api/v1/piattaforma/aziende/{d.AziendaA}/riattiva", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);
    }

    [Fact]
    public async Task Disattiva_azienda_inesistente_404()
    {
        var gestore = await GestoreAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await gestore.PostAsync("/api/v1/piattaforma/aziende/999999/disattiva", null)).StatusCode);
    }
}
