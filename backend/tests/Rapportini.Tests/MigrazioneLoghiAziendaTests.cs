using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Tests;

/// <summary>Tabella dei loghi: uno per azienda, contenuto non vuoto, solo PNG, JPEG e WebP.</summary>
[Collection("pg")]
public class MigrazioneLoghiAziendaTests(PostgresFixture pg)
{
    private static async Task EseguiAsync(NpgsqlConnection c, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, c);
        await cmd.ExecuteNonQueryAsync();
    }

    private static string Inserisci(int aziendaId, string contenuto = @"'\x89504e47'", string tipo = "image/png") => $"""
        INSERT INTO "LoghiAzienda" ("AziendaId", "Contenuto", "TipoContenuto", "Versione", "CreatoIl", "ModificatoIl")
        VALUES ({aziendaId}, {contenuto}, '{tipo}', 'v1', now(), now())
        """;

    [Fact]
    public async Task Un_logo_per_azienda_non_vuoto_e_di_un_formato_ammesso()
    {
        var cs = await pg.NuovoDatabaseAsync();
        await using var db = new RapportiniDbContext(
            new DbContextOptionsBuilder<RapportiniDbContext>().UseNpgsql(cs).Options, new ContestoRichiesta());
        await db.GetService<IMigrator>().MigrateAsync();

        await using var c = new NpgsqlConnection(cs);
        await c.OpenAsync();
        await EseguiAsync(c, """
            INSERT INTO "Aziende" ("Id", "RagioneSociale", "CreatoIl", "ModificatoIl")
            VALUES (1, 'Verde', now(), now()), (2, 'Rossa', now(), now())
            """);
        await EseguiAsync(c, Inserisci(1));

        async Task ViolaAsync(string vincolo, string sql) => Assert.Equal(vincolo,
            (await Assert.ThrowsAsync<PostgresException>(() => EseguiAsync(c, sql))).ConstraintName);

        await ViolaAsync("IX_LoghiAzienda_AziendaId", Inserisci(1));
        await ViolaAsync("CK_LoghiAzienda_Dimensione", Inserisci(2, contenuto: @"'\x'"));
        await ViolaAsync("CK_LoghiAzienda_Tipo", Inserisci(2, tipo: "image/svg+xml"));
        NpgsqlConnection.ClearPool(c);
    }
}
