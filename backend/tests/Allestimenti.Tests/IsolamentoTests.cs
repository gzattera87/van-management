using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Tests;

[Collection("pg")]
public class IsolamentoTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    [Fact]
    public async Task Utente_non_dipendente_dell_azienda_riceve_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().GetAsync($"/api/v1/aziende/{d.AziendaB}/contesto");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Azienda_inesistente_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminA().GetAsync("/api/v1/aziende/999999/contesto")).StatusCode);
    }

    [Fact]
    public async Task Senza_token_sulle_rotte_azienda_401()
    {
        var d = await _f.CreaDueAziendeAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await _f.CreateClient().GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);
    }

    [Fact]
    public async Task Dipendente_disattivato_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        var op = d.OperatoreA();
        Assert.Equal(HttpStatusCode.OK, (await op.GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);

        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(x => x.Email == d.EmailOperatoreA).ExecuteUpdateAsync(s => s.SetProperty(x => x.Attivo, false)));

        Assert.Equal(HttpStatusCode.NotFound, (await op.GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);
        Assert.Empty((await op.MeAsync())!.Aziende);
    }

    [Fact]
    public async Task Azienda_disattivata_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(db => db.Aziende.Where(a => a.Id == d.AziendaA).ExecuteUpdateAsync(s => s.SetProperty(a => a.Attiva, false)));

        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminA().GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);
        Assert.Empty((await d.AdminA().MeAsync())!.Aziende);
    }

    [Fact]
    public async Task Contesto_restituisce_ruolo_e_azienda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = await d.OperatoreA().GetFromJsonAsync<ContestoDto>($"/api/v1/aziende/{d.AziendaA}/contesto");
        Assert.Equal(d.AziendaA, c!.AziendaId);
        Assert.Equal("Operatore", c.Ruolo);
    }

    [Fact]
    public async Task Query_filter_nasconde_le_entita_di_altre_aziende()
    {
        var d = await _f.CreaDueAziendeAsync();
        await using var scope = _f.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ContestoRichiesta>()
            .ImpostaAzienda(d.AziendaA, 0, RuoloDipendente.Amministratore, true);
        var db = scope.ServiceProvider.GetRequiredService<AllestimentiDbContext>();

        var visibili = await db.Dipendenti.ToListAsync();

        Assert.Equal(3, visibili.Count);
        Assert.All(visibili, x => Assert.Equal(d.AziendaA, x.AziendaId));
        Assert.Equal(5, await db.Dipendenti.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB));
    }

    [Fact]
    public async Task SaveChanges_valorizza_AziendaId_sulle_nuove_entita()
    {
        var d = await _f.CreaDueAziendeAsync();
        await using var scope = _f.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ContestoRichiesta>()
            .ImpostaAzienda(d.AziendaB, 0, RuoloDipendente.Amministratore, true);
        var db = scope.ServiceProvider.GetRequiredService<AllestimentiDbContext>();

        var nuovo = new Dipendente { Nome = "N", Cognome = "C", Email = "nuovo-" + d.AziendaB + "@test.it", Ruolo = RuoloDipendente.Operatore };
        db.Dipendenti.Add(nuovo);
        await db.SaveChangesAsync();

        Assert.Equal(d.AziendaB, nuovo.AziendaId);
        Assert.True(nuovo.CreatoIl > DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task SaveChanges_rifiuta_AziendaId_diverso_dall_azienda_corrente()
    {
        var d = await _f.CreaDueAziendeAsync();
        await using var scope = _f.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ContestoRichiesta>()
            .ImpostaAzienda(d.AziendaA, 0, RuoloDipendente.Amministratore, true);
        var db = scope.ServiceProvider.GetRequiredService<AllestimentiDbContext>();

        db.Dipendenti.Add(AppFactory.NuovoDipendente(d.AziendaB, "intruso@test.it"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Email_dipendente_unica_per_azienda_ma_non_globale()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(async db =>
        {
            db.Dipendenti.Add(AppFactory.NuovoDipendente(d.AziendaB, d.EmailOperatoreA)); // altra azienda: ok
            await db.SaveChangesAsync();
            db.Dipendenti.Add(AppFactory.NuovoDipendente(d.AziendaA, d.EmailOperatoreA.ToUpperInvariant())); // stessa azienda: no
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        });
    }
}
