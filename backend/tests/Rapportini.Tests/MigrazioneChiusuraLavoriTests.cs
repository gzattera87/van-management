using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Tests;

/// <summary>Migration AddChiusuraLavoriDaInterventi: valori predefiniti sui dati esistenti e check.</summary>
[Collection("pg")]
public class MigrazioneChiusuraLavoriTests(PostgresFixture pg)
{
    private static async Task EseguiAsync(NpgsqlConnection c, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, c);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ScalareAsync(NpgsqlConnection c, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, c);
        return await cmd.ExecuteScalarAsync();
    }

    [Fact]
    public async Task Le_aziende_e_le_voci_esistenti_hanno_i_valori_predefiniti_e_i_check_valgono()
    {
        var cs = await pg.NuovoDatabaseAsync();
        await using var db = new RapportiniDbContext(
            new DbContextOptionsBuilder<RapportiniDbContext>().UseNpgsql(cs).Options, new ContestoRichiesta());
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("AddListaLavori");

        await using var c = new NpgsqlConnection(cs);
        await c.OpenAsync();
        // Un'azienda e una voce che esistono già prima della migration.
        await EseguiAsync(c, """
            INSERT INTO "Aziende" ("Id", "RagioneSociale", "CreatoIl", "ModificatoIl") VALUES (1, 'Verde', now(), now());
            INSERT INTO "Dipendenti" ("Id", "AziendaId", "Nome", "Cognome", "Email", "Ruolo", "CreatoIl", "ModificatoIl")
                VALUES (1, 1, 'Anna', 'Neri', 'anna@test.it', 1, now(), now());
            INSERT INTO "TipiAttivita" ("Id", "AziendaId", "Nome", "CreatoIl", "ModificatoIl") VALUES (1, 1, 'Potatura', now(), now());
            INSERT INTO "Clienti" ("Id", "AziendaId", "Tipo", "Nome", "CreatoDaId", "ModificatoDaId", "CreatoIl", "ModificatoIl")
                VALUES (1, 1, 1, 'Giulia', 1, 1, now(), now());
            INSERT INTO "IndirizziClienti" ("Id", "AziendaId", "ClienteId", "Via", "Cap", "Comune", "Provincia", "StatoDistanza", "CreatoIl", "ModificatoIl")
                VALUES (1, 1, 1, 'Via Roma 1', '20900', 'Monza', 'MB', 1, now(), now());
            INSERT INTO "LavoriDaFare" ("Id", "AziendaId", "TipoAttivitaId", "Descrizione", "ClienteId", "IndirizzoClienteId",
                "StimaMinuti", "CreatoDaId", "ModificatoDaId", "CreatoIl", "ModificatoIl")
                VALUES (1, 1, 1, 'Prato', 1, 1, 60, 1, 1, now(), now())
            """);
        await migrator.MigrateAsync();

        Assert.Equal((short)1, await ScalareAsync(c, """SELECT "ModalitaChiusuraLavori" FROM "Aziende" WHERE "Id" = 1"""));
        Assert.Equal(false, await ScalareAsync(c, """SELECT "Riaperta" FROM "LavoriDaFare" WHERE "Id" = 1"""));

        async Task ViolaAsync(string vincolo, string sql) => Assert.Equal(vincolo,
            (await Assert.ThrowsAsync<PostgresException>(() => EseguiAsync(c, sql))).ConstraintName);

        await ViolaAsync("CK_Aziende_ModalitaChiusuraLavori", """UPDATE "Aziende" SET "ModalitaChiusuraLavori" = 3 WHERE "Id" = 1""");
        await ViolaAsync("CK_LavoriDaFare_ChiusoRiaperta", """UPDATE "LavoriDaFare" SET "Chiuso" = true, "Riaperta" = true WHERE "Id" = 1""");
        await EseguiAsync(c, """UPDATE "LavoriDaFare" SET "Riaperta" = true WHERE "Id" = 1""");
        NpgsqlConnection.ClearPool(c);
    }
}
