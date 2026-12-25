using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Allestimenti.Tests;

[Collection("pg")]
public class CodiceArticoloMigrationTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private sealed record Riga(string Nome, string Prefisso, long UltimoNumero);

    [Fact]
    public async Task Le_categorie_esistenti_ricevono_un_prefisso_dal_nome_e_gli_articoli_tengono_il_codice()
    {
        var d = await _f.CreaDueAziendeAsync();
        var pz = await _f.UnitaIdAsync(d.AziendaA, "pz");
        string[] nomi = ["Impianto elettrico", "Impianto idraulico", "Impianto gas", "Caffè & Co.", "12 / 24", "230", "Cavi"];

        // Schema precedente con i dati dentro, poi la migration.
        await _f.SeedAsync(db => db.GetService<IMigrator>().MigrateAsync("Listini"));
        await _f.SeedAsync(async db =>
        {
            foreach (var azienda in new[] { d.AziendaA, d.AziendaB })
                foreach (var nome in nomi)
                    await db.Database.ExecuteSqlAsync($"""
                        INSERT INTO "CategorieArticolo" ("AziendaId", "Nome", "Ordine", "Attivo", "CreatoIl", "ModificatoIl")
                        VALUES ({azienda}, {nome}, 0, true, now(), now())
                        """);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "Articoli" ("AziendaId", "Codice", "Descrizione", "Tipo", "UnitaMisuraId", "PrezzoListino",
                    "AliquotaIvaId", "GestitoAMagazzino", "Attivo", "CreatoIl", "ModificatoIl")
                SELECT {d.AziendaA}, 'BAT-LI-100', 'Batteria', 1, {pz}, 1, "Id", false, true, now(), now()
                FROM "AliquoteIva" WHERE "AziendaId" = {d.AziendaA} AND "Predefinita"
                """);
        });
        await _f.SeedAsync(db => db.Database.MigrateAsync());

        foreach (var azienda in new[] { d.AziendaA, d.AziendaB })
        {
            var righe = await _f.LeggiAsync(db => db.CategorieArticolo.IgnoreQueryFilters()
                .Where(x => x.AziendaId == azienda).OrderBy(x => x.Id)
                .Select(x => new Riga(x.Nome, x.Prefisso, x.UltimoNumero)).ToListAsync());
            Assert.Equal(["IMPIAN", "IMPIAA", "IMPIAB", "CAFFEC", "CAT", "CATA", "CAVI"], righe.Select(x => x.Prefisso));
            Assert.All(righe, x => Assert.Equal(0, x.UltimoNumero));
        }
        Assert.Equal("BAT-LI-100", await _f.LeggiAsync(db => db.Articoli.IgnoreQueryFilters().Select(x => x.Codice).SingleAsync()));
    }
}
