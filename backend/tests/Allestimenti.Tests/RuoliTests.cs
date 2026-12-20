using System.Net;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

[Collection("pg")]
public class RuoliTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    [Fact]
    public async Task Operatore_su_admin_403()
    {
        var d = await _f.CreaDueAziendeAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await d.OperatoreA().GetAsync($"/api/v1/aziende/{d.AziendaA}/admin/contesto")).StatusCode);
    }

    [Fact]
    public async Task Amministratore_su_admin_della_propria_azienda_200()
    {
        var d = await _f.CreaDueAziendeAsync();
        Assert.Equal(HttpStatusCode.OK, (await d.AdminA().GetAsync($"/api/v1/aziende/{d.AziendaA}/admin/contesto")).StatusCode);
    }

    [Fact]
    public async Task Amministratore_di_un_altra_azienda_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminA().GetAsync($"/api/v1/aziende/{d.AziendaB}/admin/contesto")).StatusCode);
    }

    [Fact]
    public async Task Ruoli_diversi_in_due_aziende()
    {
        var d = await _f.CreaDueAziendeAsync();
        var email = $"consulente-{d.AziendaA}@test.it";
        await _f.SeedAsync(async db =>
        {
            db.Dipendenti.Add(AppFactory.NuovoDipendente(d.AziendaA, email, RuoloDipendente.Amministratore));
            db.Dipendenti.Add(AppFactory.NuovoDipendente(d.AziendaB, email, RuoloDipendente.Operatore));
            await db.SaveChangesAsync();
        });
        var c = _f.Client("uid-consulente-" + d.AziendaA, email);

        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/v1/aziende/{d.AziendaA}/admin/contesto")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync($"/api/v1/aziende/{d.AziendaB}/admin/contesto")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/v1/aziende/{d.AziendaB}/contesto")).StatusCode);
    }
}
