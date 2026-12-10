using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Tests;

/// <summary>Trasformazione dei dati esistenti: le sigle scritte nelle attrezzature diventano unità di misura.</summary>
[Collection("pg")]
public class MigrazioneUnitaMisuraTests(PostgresFixture pg)
{
    private static async Task<List<string>> RigheAsync(NpgsqlConnection c, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, c);
        await using var r = await cmd.ExecuteReaderAsync();
        var righe = new List<string>();
        while (await r.ReadAsync())
            righe.Add(string.Join("|", Enumerable.Range(0, r.FieldCount).Select(i => r.IsDBNull(i) ? "" : r.GetValue(i).ToString())));
        return righe;
    }

    [Fact]
    public async Task Le_sigle_scritte_diventano_unita_collegate_e_il_down_le_riporta_nel_testo()
    {
        var cs = await pg.NuovoDatabaseAsync();
        await using var db = new RapportiniDbContext(
            new DbContextOptionsBuilder<RapportiniDbContext>().UseNpgsql(cs).Options, new ContestoRichiesta());
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("Promemoria");

        await using var c = new NpgsqlConnection(cs);
        await c.OpenAsync();
        await RigheAsync(c, """
            INSERT INTO "Aziende" ("Id", "RagioneSociale", "CreatoIl", "ModificatoIl")
            VALUES (1, 'Verde', now(), now()), (2, 'Senza attrezzature', now(), now());
            INSERT INTO "Attrezzature" ("AziendaId", "Nome", "TipoCosto", "Costo", "UnitaMisura", "CreatoIl", "ModificatoIl")
            VALUES (1, 'Terriccio', 2, 8, 'sacco', now(), now()),
                   (1, 'Concime', 2, 6, 'Sacco ', now(), now()),
                   (1, 'Conferimento', 2, 35, 'viaggio', now(), now()),
                   (1, 'Tosaerba', 1, 4, 'h', now(), now()),
                   (1, 'Noleggio', 2, 10, 'h', now(), now()),
                   (1, 'Telo', 2, 2, 'Rotolo', now(), now());
            """);

        await migrator.MigrateAsync("UnitaMisura");

        // Le unità scritte (una sola "sacco", dalla grafia più vecchia) precedono quelle iniziali mancanti.
        Assert.Equal(["h|0|True", "sacco|1|False", "viaggio|2|False", "Rotolo|3|False", "pz|4|False", "m³|5|False",
                "kg|6|False", "l|7|False", "m|8|False"],
            await RigheAsync(c, """SELECT "Sigla", "Ordine", "Sistema" FROM "UnitaMisura" WHERE "AziendaId" = 1 ORDER BY "Ordine" """));
        Assert.Equal(["h", "pz", "sacco", "viaggio", "m³", "kg", "l", "m"],
            await RigheAsync(c, """SELECT "Sigla" FROM "UnitaMisura" WHERE "AziendaId" = 2 ORDER BY "Ordine" """));
        const string Collegamenti = """
            SELECT a."Nome", u."Sigla", u."Sistema" FROM "Attrezzature" a
            JOIN "UnitaMisura" u ON u."Id" = a."UnitaMisuraId" AND u."AziendaId" = a."AziendaId" ORDER BY a."Id"
            """;
        Assert.Equal(["Terriccio|sacco|False", "Concime|sacco|False", "Conferimento|viaggio|False", "Tosaerba|h|True",
            "Noleggio|h|True", "Telo|Rotolo|False"], await RigheAsync(c, Collegamenti));

        await migrator.MigrateAsync("Promemoria");

        Assert.Equal(["Terriccio|sacco", "Concime|sacco", "Conferimento|viaggio", "Tosaerba|h", "Noleggio|h", "Telo|Rotolo"],
            await RigheAsync(c, """SELECT "Nome", "UnitaMisura" FROM "Attrezzature" ORDER BY "Id" """));
        Assert.Empty(await RigheAsync(c, "SELECT 1 FROM information_schema.tables WHERE table_name = 'UnitaMisura'"));
        NpgsqlConnection.ClearPool(c);
    }
}
