using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

[Collection("pg")]
public class UnitaMisuraTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string Admin(int azienda, string percorso = "") => $"/api/v1/aziende/{azienda}/admin/unita-misura{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;
    private static Task<List<UnitaMisuraDto>?> Elenco(HttpClient c, int azienda)
        => c.GetFromJsonAsync<List<UnitaMisuraDto>>(Admin(azienda), Json);

    [Fact]
    public async Task Nuova_unita_in_coda_attiva_e_senza_spazi()
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().PostAsJsonAsync(Admin(d.AziendaA), new { sigla = " q.li ", descrizione = "  " });

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var nuova = await Leggi<UnitaMisuraDto>(r);
        Assert.Equal(("q.li", null, true, false), (nuova.Sigla, nuova.Descrizione, nuova.Attivo, nuova.Sistema));
        Assert.Equal(nuova.Id, (await Elenco(d.AdminA(), d.AziendaA))![^1].Id);

        var modifica = await d.AdminA().PutAsJsonAsync(Admin(d.AziendaA, $"/{nuova.Id}"), new { sigla = "q", descrizione = "quintale" });
        Assert.Equal(HttpStatusCode.OK, modifica.StatusCode);
        Assert.Equal("quintale", (await Leggi<UnitaMisuraDto>(modifica)).Descrizione);
    }

    [Fact]
    public async Task Sigla_duplicata_tra_le_attive_409_e_libera_se_disattivata()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();

        var r = await admin.PostAsJsonAsync(Admin(d.AziendaA), new { sigla = "PZ " });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Contains("Esiste già un elemento attivo con questo nome", await r.Content.ReadAsStringAsync());

        var pz = await _f.UnitaIdAsync(d.AziendaA, "pz");
        await admin.PutAsJsonAsync(Admin(d.AziendaA, $"/{pz}"), new { sigla = "pz", attivo = false });
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(Admin(d.AziendaA), new { sigla = "Pz" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"/{pz}"), new { sigla = "pz", attivo = true })).StatusCode);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("1234567890123456", null)]
    [InlineData("ok", "1234567890123456789012345678901234567890123456789012345678901")]
    public async Task Sigla_mancante_o_testi_troppo_lunghi_400(string sigla, string? descrizione)
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().PostAsJsonAsync(Admin(d.AziendaA), new { sigla, descrizione });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Riordino()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var ids = (await Elenco(admin, d.AziendaA))!.Select(u => u.Id).Reverse().ToList();

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(Admin(d.AziendaA, "/ordine"), new { ids })).StatusCode);
        Assert.Equal(ids, (await Elenco(admin, d.AziendaA))!.Select(u => u.Id));

        var altra = await _f.UnitaIdAsync(d.AziendaB, "pz");
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync(Admin(d.AziendaA, "/ordine"), new { ids = new[] { altra } })).StatusCode);
    }

    [Fact]
    public async Task Isolamento_e_permessi()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();

        // La stessa sigla in un'altra azienda è ammessa.
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(Admin(d.AziendaA), new { sigla = "bancale" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await d.AdminB().PostAsJsonAsync(Admin(d.AziendaB), new { sigla = "bancale" })).StatusCode);

        var diB = await _f.UnitaIdAsync(d.AziendaB, "bancale");
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.PutAsJsonAsync(Admin(d.AziendaA, $"/{diB}"), new { sigla = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync(Admin(d.AziendaA, $"/{diB}"))).StatusCode);
        // Anche le ore di un'altra azienda sono "non trovate", non "non modificabili".
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.DeleteAsync(Admin(d.AziendaA, $"/{await _f.UnitaIdAsync(d.AziendaB, "h")}"))).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminB().GetAsync(Admin(d.AziendaA))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await d.OperatoreA().GetAsync(Admin(d.AziendaA))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await d.OperatoreA().PostAsJsonAsync(Admin(d.AziendaA), new { sigla = "x" })).StatusCode);
    }

    [Fact]
    public async Task Unita_usata_disattivata_mai_usata_cancellata()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var sacco = await _f.UnitaIdAsync(d.AziendaA, "sacco");
        // Basta un'attrezzatura disattivata perché l'unità resti.
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync($"/api/v1/aziende/{d.AziendaA}/admin/attrezzature",
            new { nome = "Terriccio", tipoCosto = "Unitario", costo = 8m, unitaMisuraId = sacco, attivo = false })).StatusCode);

        var r = await admin.DeleteAsync(Admin(d.AziendaA, $"/{sacco}"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True((await Leggi<JsonElement>(r)).GetProperty("disattivato").GetBoolean());
        Assert.False((await Elenco(admin, d.AziendaA))!.Single(u => u.Id == sacco).Attivo);

        var kg = await _f.UnitaIdAsync(d.AziendaA, "kg");
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Admin(d.AziendaA, $"/{kg}"))).StatusCode);
        Assert.DoesNotContain((await Elenco(admin, d.AziendaA))!, u => u.Id == kg);
    }

    [Fact]
    public async Task Unita_delle_ore_non_modificabile_ne_eliminabile()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var ore = await _f.UnitaIdAsync(d.AziendaA, "h");

        foreach (var corpo in new object[] { new { sigla = "ore" }, new { sigla = "h", attivo = false } })
        {
            var r = await admin.PutAsJsonAsync(Admin(d.AziendaA, $"/{ore}"), corpo);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Equal("L'unità delle ore non è modificabile",
                (await Leggi<JsonElement>(r)).GetProperty("errors").GetProperty("sigla")[0].GetString());
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync(Admin(d.AziendaA, $"/{ore}"))).StatusCode);

        var h = (await Elenco(admin, d.AziendaA))!.Single(u => u.Id == ore);
        Assert.Equal(("h", true, true), (h.Sigla, h.Sistema, h.Attivo));
        // Il vincolo vale anche nel database.
        await Assert.ThrowsAnyAsync<Exception>(() => _f.SeedAsync(db => db.UnitaMisura.IgnoreQueryFilters()
            .Where(x => x.Id == ore).ExecuteUpdateAsync(u => u.SetProperty(x => x.Attivo, false))));
    }
}
