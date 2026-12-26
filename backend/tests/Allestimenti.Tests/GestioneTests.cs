using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Allestimenti.Tests;

internal static class Rotte
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    public static string Azienda(int id, string percorso) => $"/api/v1/aziende/{id}/{percorso}";
    public static async Task<T> LeggiAsync<T>(this HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;
}

[Collection("pg")]
public class CostiDipendentiTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private Task<int> IdAsync(string email) => _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
        .Where(x => x.Email == email).Select(x => x.Id).SingleAsync());

    private Task<List<CostoDipendente>> CostiAsync(int dipendente) => _f.LeggiAsync(db => db.CostiDipendenti
        .IgnoreQueryFilters().Where(c => c.DipendenteId == dipendente).ToListAsync());

    [Fact]
    public async Task Costo_in_vigore_prima_durante_e_dopo_una_decorrenza()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var id = await IdAsync(d.EmailOperatoreA);
        var url = Rotte.Azienda(d.AziendaA, $"admin/dipendenti/{id}/costi");
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(url, new { dal = "2027-01-01", costoOrario = 24m })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(url, new { dal = "2027-07-01", costoOrario = 25.5m })).StatusCode);

        var costi = await CostiAsync(id);
        Assert.Null(CostoInVigore.Alla(costi, new DateOnly(2026, 12, 31)));
        Assert.Equal(24m, CostoInVigore.Alla(costi, new DateOnly(2027, 1, 1)));
        Assert.Equal(24m, CostoInVigore.Alla(costi, new DateOnly(2027, 6, 30)));
        Assert.Equal(25.5m, CostoInVigore.Alla(costi, new DateOnly(2027, 7, 1)));

        // La stessa regola tradotta in SQL.
        var daDatabase = await _f.LeggiAsync(db => db.CostiDipendenti.IgnoreQueryFilters().Where(c => c.DipendenteId == id)
            .Alla(new DateOnly(2027, 8, 1)).Select(c => c.CostoOrario).SingleAsync());
        Assert.Equal(25.5m, daDatabase);

        var elenco = await admin.GetFromJsonAsync<List<CostoDto>>(url, Rotte.Json);
        Assert.Equal([new DateOnly(2027, 7, 1), new DateOnly(2027, 1, 1)], elenco!.Select(c => c.Dal));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{url}/{elenco![0].Id}")).StatusCode);
        Assert.Single(await CostiAsync(id));
    }

    [Fact]
    public async Task Stessa_decorrenza_409_e_costo_non_positivo_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var url = Rotte.Azienda(d.AziendaA, $"admin/dipendenti/{await IdAsync(d.EmailOperatoreA)}/costi");
        await admin.PostAsJsonAsync(url, new { dal = "2027-01-01", costoOrario = 24m });

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(url, new { dal = "2027-01-01", costoOrario = 30m })).StatusCode);
        foreach (var corpo in new object[] { new { dal = "2027-02-01", costoOrario = 0m }, new { dal = "2027-02-01", costoOrario = -1m },
                     new { dal = "2027-02-01" }, new { costoOrario = 1m } })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(url, corpo)).StatusCode);
    }

    [Fact]
    public async Task Costi_isolati_tra_aziende()
    {
        var d = await _f.CreaDueAziendeAsync();
        var diA = await IdAsync(d.EmailOperatoreA);
        var url = Rotte.Azienda(d.AziendaA, $"admin/dipendenti/{diA}/costi");
        var creato = await (await d.AdminA().PostAsJsonAsync(url, new { dal = "2027-01-01", costoOrario = 24m })).LeggiAsync<CostoDto>();

        var b = d.AdminB();
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(url)).StatusCode);
        // Dalla propria azienda, con gli id dell'altra: non trovati.
        var daB = Rotte.Azienda(d.AziendaB, $"admin/dipendenti/{diA}/costi");
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(daB)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsJsonAsync(daB, new { dal = "2028-01-01", costoOrario = 1m })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"{daB}/{creato.Id}")).StatusCode);
        Assert.Single(await CostiAsync(diA));
    }
}

[Collection("pg")]
public class PermessiTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    [Theory]
    [InlineData("Amministratore", 200, 200, 200)]
    [InlineData("Ufficio", 200, 200, 403)]
    [InlineData("Operatore", 200, 403, 403)]
    public async Task Matrice_dei_tre_gruppi_di_rotte(string ruolo, int diTutti, int gestione, int admin)
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = ruolo switch { "Amministratore" => d.AdminA(), "Ufficio" => d.UfficioA(), _ => d.OperatoreA() };
        async Task<int> Stato(int azienda, string percorso) => (int)(await c.GetAsync(Rotte.Azienda(azienda, percorso))).StatusCode;

        Assert.Equal(diTutti, await Stato(d.AziendaA, "contesto"));
        Assert.Equal(gestione, await Stato(d.AziendaA, "gestione/contesto"));
        Assert.Equal(gestione, await Stato(d.AziendaA, "gestione/unita-misura"));
        Assert.Equal(admin, await Stato(d.AziendaA, "admin/contesto"));
        Assert.Equal(admin, await Stato(d.AziendaA, "admin/dipendenti"));
        Assert.Equal(admin, await Stato(d.AziendaA, "admin/impostazioni"));
        foreach (var percorso in new[] { "contesto", "gestione/contesto", "admin/contesto" })
            Assert.Equal(404, await Stato(d.AziendaB, percorso));
    }

    [Fact]
    public async Task Ufficio_legge_i_nomi_dei_dipendenti_senza_costi_ne_email()
    {
        var d = await _f.CreaDueAziendeAsync();
        var corpo = await (await d.UfficioA().GetAsync(Rotte.Azienda(d.AziendaA, "gestione/dipendenti/nomi"))).LeggiAsync<List<JsonElement>>();
        Assert.Equal(3, corpo.Count);
        Assert.All(corpo, x => Assert.Equal(["id", "nome", "cognome", "rapporto"], x.EnumerateObject().Select(p => p.Name)));
    }
}

[Collection("pg")]
public class ElenchiTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    [Fact]
    public async Task Ricerca_senza_accenti_ordinamento_e_paginazione()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var url = Rotte.Azienda(d.AziendaA, "gestione/unita-misura");
        await admin.PostAsJsonAsync(url, new { sigla = "up", descrizione = "Unità pompa" });
        Task<PaginaDto<UnitaMisuraDto>?> Elenco(string q) => admin.GetFromJsonAsync<PaginaDto<UnitaMisuraDto>>(url + q, Rotte.Json);

        Assert.Equal("up", Assert.Single((await Elenco("?q=UNITA"))!.Elementi).Sigla);
        // I jolly di LIKE valgono per sé stessi.
        Assert.Equal(0, (await Elenco("?q=%25"))!.Totale);

        var pagina = (await Elenco("?ordina=-sigla&dimensione=3&pagina=2"))!;
        Assert.Equal(10, pagina.Totale);
        Assert.Equal(3, pagina.Elementi.Count);
        var tutte = (await Elenco("?ordina=-sigla&dimensione=200"))!.Elementi;
        Assert.Equal(tutte.Skip(3).Take(3).Select(u => u.Id), pagina.Elementi.Select(u => u.Id));
        Assert.Empty((await Elenco("?pagina=99"))!.Elementi);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(url + "?ordina=sistema")).StatusCode);
    }

    [Fact]
    public async Task Dipendenti_cercati_per_nome_completo_e_disattivati_su_richiesta()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var url = Rotte.Azienda(d.AziendaA, "admin/dipendenti");
        var creato = await (await admin.PostAsJsonAsync(url, new { nome = "Nicolò", cognome = "Bianchi", email = "nb@test.it", ruolo = "Ufficio", registraOre = false }))
            .LeggiAsync<DipendenteDto>();
        Assert.Equal((RuoloDipendente.Ufficio, 8m), (creato.Ruolo, creato.OreGiornata));
        Task<PaginaDto<DipendenteDto>?> Elenco(string q) => admin.GetFromJsonAsync<PaginaDto<DipendenteDto>>(url + q, Rotte.Json);

        Assert.Equal(creato.Id, Assert.Single((await Elenco("?q=bianchi+nicolo"))!.Elementi).Id);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{url}/{creato.Id}")).StatusCode);
        Assert.Equal(0, (await Elenco("?q=nicolo"))!.Totale);
        Assert.False(Assert.Single((await Elenco("?q=nicolo&attivi=false"))!.Elementi).Attivo);
    }
}

[Collection("pg")]
public class ImpostazioniTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly FakeTimeProvider _orologio = new(DateTimeOffset.UtcNow);
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg, orologio: _orologio);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static object Corpo(string? iban = null, short passo = 15) => new
    {
        ragioneSociale = "Camper Srl", sedeVia = "Via Roma 1", sedeCap = "10100", sedeComune = "Torino", sedeProvincia = "to",
        telefono = "011 123", codiceFiscale = "rssmra80a01h501u", iban, arrotondamentoMinuti = passo, oreGiornata = 8m,
    };

    [Fact]
    public async Task Dati_salvati_normalizzati_e_indipendenti_per_azienda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var r = await admin.PutAsJsonAsync(Rotte.Azienda(d.AziendaA, "admin/impostazioni"), Corpo("it60 x054 2811 1010 0000 0123 456"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var dto = await r.LeggiAsync<ImpostazioniDto>();
        Assert.Equal(("IT60X0542811101000000123456", "TO", "RSSMRA80A01H501U"), (dto.Iban, dto.SedeProvincia, dto.CodiceFiscale));

        var b = await d.AdminB().GetFromJsonAsync<ImpostazioniDto>(Rotte.Azienda(d.AziendaB, "admin/impostazioni"), Rotte.Json);
        Assert.Null(b!.SedeVia);
    }

    [Theory]
    [InlineData("IT61X0542811101000000123456", 15, "iban")]
    [InlineData("IT60X054281110100000012345", 15, "iban")]
    [InlineData(null, 7, "arrotondamentoMinuti")]
    public async Task Iban_errato_o_passo_non_ammesso_400(string? iban, short passo, string campo)
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().PutAsJsonAsync(Rotte.Azienda(d.AziendaA, "admin/impostazioni"), Corpo(iban, passo));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True((await r.LeggiAsync<JsonElement>()).GetProperty("errors").TryGetProperty(campo, out _));
    }

    [Fact]
    public async Task Data_dell_ultimo_backup_e_avviso_oltre_48_ore()
    {
        var d = await _f.CreaDueAziendeAsync();
        var url = Rotte.Azienda(d.AziendaA, "admin/impostazioni/backup");
        var admin = d.AdminA();
        Task<BackupDto?> Stato() => admin.GetFromJsonAsync<BackupDto>(url, Rotte.Json);

        Assert.Equal(new BackupDto(null, true), await Stato());

        var cartella = Path.Combine(_f.CartellaArchivio, "backup", "giornalieri");
        Directory.CreateDirectory(cartella);
        // Un file vuoto non è una copia.
        File.WriteAllBytes(Path.Combine(cartella, "vuoto.dump"), []);
        Assert.Null((await Stato())!.UltimaCopia);

        File.WriteAllText(Path.Combine(cartella, "copia.dump"), "dati");
        var recente = (await Stato())!;
        Assert.NotNull(recente.UltimaCopia);
        Assert.False(recente.Vecchia);

        _orologio.Advance(TimeSpan.FromHours(49));
        Assert.True((await Stato())!.Vecchia);
    }
}
