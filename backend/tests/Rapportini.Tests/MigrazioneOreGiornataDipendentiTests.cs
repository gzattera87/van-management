using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Tests;

/// <summary>Ore di lavoro al giorno dei dipendenti: gli esistenti prendono 8, il check rifiuta 0 e 25.</summary>
[Collection("pg")]
public class MigrazioneOreGiornataDipendentiTests(PostgresFixture pg)
{
    private static async Task<object?> ScalareAsync(NpgsqlConnection c, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, c);
        return await cmd.ExecuteScalarAsync();
    }

    [Fact]
    public async Task I_dipendenti_esistenti_hanno_8_ore_e_il_check_rifiuta_0_e_25()
    {
        var cs = await pg.NuovoDatabaseAsync();
        await using var db = new RapportiniDbContext(
            new DbContextOptionsBuilder<RapportiniDbContext>().UseNpgsql(cs).Options, new ContestoRichiesta());
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("AddInvitiDipendenti");

        await using var c = new NpgsqlConnection(cs);
        await c.OpenAsync();
        await ScalareAsync(c, """
            INSERT INTO "Aziende" ("Id", "RagioneSociale", "CreatoIl", "ModificatoIl") VALUES (1, 'Verde', now(), now());
            INSERT INTO "Dipendenti" ("Id", "AziendaId", "Nome", "Cognome", "Email", "Ruolo", "CreatoIl", "ModificatoIl")
            VALUES (1, 1, 'Luca', 'Bianchi', 'luca@example.com', 1, now(), now());
            """);

        await migrator.MigrateAsync("OreGiornataDipendenti");

        Assert.Equal(8m, await ScalareAsync(c, """SELECT "OreGiornata" FROM "Dipendenti" WHERE "Id" = 1"""));
        foreach (var ore in new[] { "0", "25" })
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(() =>
                ScalareAsync(c, $"""UPDATE "Dipendenti" SET "OreGiornata" = {ore} WHERE "Id" = 1"""));
            Assert.Equal("CK_Dipendenti_OreGiornata", ex.ConstraintName);
        }
        await ScalareAsync(c, """UPDATE "Dipendenti" SET "OreGiornata" = 4.5 WHERE "Id" = 1""");
        Assert.Equal(4.5m, await ScalareAsync(c, """SELECT "OreGiornata" FROM "Dipendenti" WHERE "Id" = 1"""));
        NpgsqlConnection.ClearPool(c);
    }
}
