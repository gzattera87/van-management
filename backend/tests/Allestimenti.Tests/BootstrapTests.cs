using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

[Collection("pg")]
public class BootstrapTests(PostgresFixture pg)
{
    private const string Admin = "boss@test.it";

    [Fact]
    public async Task Database_vuoto_crea_azienda_amministratore_e_gestore()
    {
        await using var f = await AppFactory.CreaAsync(pg, Admin);

        var me = await f.Client("uid-boss", Admin, name: "Anna Verdi").MeAsync();

        Assert.True(me!.GestorePiattaforma);
        var az = Assert.Single(me.Aziende);
        Assert.Equal("La mia azienda", az.RagioneSociale);
        Assert.Equal("Amministratore", az.Ruolo);
        Assert.True(az.RegistraOre);
    }

    [Fact]
    public async Task Secondo_accesso_non_crea_altre_aziende()
    {
        await using var f = await AppFactory.CreaAsync(pg, Admin);
        var c = f.Client("uid-boss", Admin);
        await c.GetAsync("/api/v1/me");
        await c.GetAsync("/api/v1/me");
        Assert.Equal(1, await f.LeggiAsync(db => db.Aziende.CountAsync()));
    }

    [Fact]
    public async Task Con_aziende_gia_presenti_il_bootstrap_non_crea_nulla()
    {
        await using var f = await AppFactory.CreaAsync(pg, Admin);
        await f.SeedAsync(async db => { db.Aziende.Add(new Azienda { RagioneSociale = "Esistente" }); await db.SaveChangesAsync(); });

        var me = await f.Client("uid-boss", Admin).MeAsync();

        Assert.Empty(me!.Aziende);
        Assert.False(me.GestorePiattaforma);
        Assert.Equal(1, await f.LeggiAsync(db => db.Aziende.CountAsync()));
    }

    [Fact]
    public async Task Altra_email_non_attiva_il_bootstrap()
    {
        await using var f = await AppFactory.CreaAsync(pg, Admin);
        var me = await f.Client("uid-altro", "altro@test.it").MeAsync();
        Assert.Empty(me!.Aziende);
        Assert.Equal(0, await f.LeggiAsync(db => db.Aziende.CountAsync()));
    }
}
