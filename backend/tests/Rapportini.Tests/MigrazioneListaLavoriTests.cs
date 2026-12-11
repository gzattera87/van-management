using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Tests;

/// <summary>Migration AddListaLavori: check, collegamento nullo sui lavori esistenti e FK RESTRICT.</summary>
[Collection("pg")]
public class MigrazioneListaLavoriTests(PostgresFixture pg)
{
    private static async Task EseguiAsync(NpgsqlConnection c, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, c);
        await cmd.ExecuteNonQueryAsync();
    }

    private static string Voce(int id, int stima = 60, string nonPrimaDel = "NULL", string entroIl = "NULL") => $"""
        INSERT INTO "LavoriDaFare" ("Id", "AziendaId", "TipoAttivitaId", "Descrizione", "ClienteId", "IndirizzoClienteId",
            "StimaMinuti", "NonPrimaDel", "EntroIl", "CreatoDaId", "ModificatoDaId", "CreatoIl", "ModificatoIl")
        VALUES ({id}, 1, 1, 'Prato', 1, 1, {stima}, {nonPrimaDel}, {entroIl}, 1, 1, now(), now())
        """;

    [Fact]
    public async Task Controlla_stima_date_e_collegamento_dei_lavori()
    {
        var cs = await pg.NuovoDatabaseAsync();
        await using var db = new RapportiniDbContext(
            new DbContextOptionsBuilder<RapportiniDbContext>().UseNpgsql(cs).Options, new ContestoRichiesta());
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("AddLoghiAzienda");

        await using var c = new NpgsqlConnection(cs);
        await c.OpenAsync();
        // Un lavoro pianificato che esiste già prima della migration.
        await EseguiAsync(c, """
            INSERT INTO "Aziende" ("Id", "RagioneSociale", "CreatoIl", "ModificatoIl") VALUES (1, 'Verde', now(), now());
            INSERT INTO "Dipendenti" ("Id", "AziendaId", "Nome", "Cognome", "Email", "Ruolo", "CreatoIl", "ModificatoIl")
                VALUES (1, 1, 'Anna', 'Neri', 'anna@test.it', 1, now(), now());
            INSERT INTO "TipiAttivita" ("Id", "AziendaId", "Nome", "CreatoIl", "ModificatoIl") VALUES (1, 1, 'Potatura', now(), now());
            INSERT INTO "Clienti" ("Id", "AziendaId", "Tipo", "Nome", "CreatoDaId", "ModificatoDaId", "CreatoIl", "ModificatoIl")
                VALUES (1, 1, 1, 'Giulia', 1, 1, now(), now());
            INSERT INTO "IndirizziClienti" ("Id", "AziendaId", "ClienteId", "Via", "Cap", "Comune", "Provincia", "StatoDistanza", "CreatoIl", "ModificatoIl")
                VALUES (1, 1, 1, 'Via Roma 1', '20900', 'Monza', 'MB', 1, now(), now());
            INSERT INTO "LavoriPianificati" ("Id", "AziendaId", "Data", "ClienteId", "IndirizzoClienteId", "Stato", "CreatoDaId", "ModificatoDaId", "CreatoIl", "ModificatoIl")
                VALUES (1, 1, '2026-12-14', 1, 1, 1, 1, 1, now(), now())
            """);
        await migrator.MigrateAsync();

        await using (var cmd = new NpgsqlCommand("""SELECT "LavoroDaFareId" FROM "LavoriPianificati" WHERE "Id" = 1""", c))
            Assert.Equal(DBNull.Value, await cmd.ExecuteScalarAsync());

        async Task ViolaAsync(string vincolo, string sql) => Assert.Equal(vincolo,
            (await Assert.ThrowsAsync<PostgresException>(() => EseguiAsync(c, sql))).ConstraintName);

        await ViolaAsync("CK_LavoriDaFare_StimaMinuti", Voce(1, stima: 0));
        await ViolaAsync("CK_LavoriDaFare_Date", Voce(1, nonPrimaDel: "'2026-12-20'", entroIl: "'2026-12-19'"));

        await EseguiAsync(c, Voce(1, nonPrimaDel: "'2026-12-20'", entroIl: "'2026-12-20'"));
        await EseguiAsync(c, """UPDATE "LavoriPianificati" SET "LavoroDaFareId" = 1 WHERE "Id" = 1""");
        await ViolaAsync("FK_LavoriPianificati_LavoriDaFare_AziendaId_LavoroDaFareId", """DELETE FROM "LavoriDaFare" WHERE "Id" = 1""");
        NpgsqlConnection.ClearPool(c);
    }
}
