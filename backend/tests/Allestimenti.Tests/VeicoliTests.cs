using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using static Allestimenti.Tests.Importazioni.FileExcelDiProva;

namespace Allestimenti.Tests;

[Collection("pg")]
public class VeicoliTests(PostgresFixture pg) : IAsyncLifetime
{
    private const string Telaio = "ZFA25000002123456";

    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string Gestione(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/gestione/{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private static async Task<int> SoggettoAsync(HttpClient c, int azienda, string cognome, string nome)
    {
        var r = await c.PostAsJsonAsync(Gestione(azienda, "soggetti"),
            new { forma = "Privato", statoCliente = "Cliente", fornitore = false, nome, cognome });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await Leggi<SoggettoDto>(r)).Id;
    }

    private static object Ducato(int? proprietario, string? targa = null, string? telaio = null, int? massima = null,
        int? tara = null, string? proprieta = null, bool? attivo = null) => new
    {
        marca = "Fiat", modello = "Ducato", versione = "L3H2", proprietarioId = proprietario, targa, telaio,
        massaMassimaKg = massima, massaInOrdineDiMarciaKg = tara, proprieta = proprieta ?? "Cliente", attivo,
    };

    private static async Task<VeicoloDto> CreaAsync(HttpClient c, int azienda, object corpo)
    {
        var r = await c.PostAsJsonAsync(Gestione(azienda, "veicoli"), corpo);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await Leggi<VeicoloDto>(r);
    }

    private static async Task<List<string?>> TargheAsync(HttpClient c, int azienda, string percorso = "veicoli")
        => [.. (await c.GetFromJsonAsync<PaginaDto<VeicoloDto>>(Gestione(azienda, percorso), Json))!
            .Elementi.Select(x => x.Targa)];

    private static async Task<JsonElement> ProblemaAsync(HttpResponseMessage r, HttpStatusCode atteso = HttpStatusCode.BadRequest)
    {
        Assert.Equal(atteso, r.StatusCode);
        return JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
    }

    private static async Task<string> CampiAsync(HttpResponseMessage r)
        => string.Join(',', (await ProblemaAsync(r)).GetProperty("errors").EnumerateObject().Select(p => p.Name));

    [Fact]
    public async Task Targa_normalizzata_scheda_del_proprietario_e_ricerca()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var riva = await SoggettoAsync(c, d.AziendaA, "Riva", "Marco");

        var v = await CreaAsync(c, d.AziendaA, Ducato(riva, targa: "gh 123 kl", massima: 3500, tara: 2100));

        Assert.Equal(("GH123KL", "Riva Marco", 1400), (v.Targa, v.Proprietario, v.PortataKg!.Value));
        Assert.Equal((riva, "Riva Marco", (DateOnly?)null), v.Storico!.Select(p => (p.SoggettoId, p.Proprietario, p.Al)).Single());
        var suoi = await c.GetFromJsonAsync<List<VeicoloDto>>(Gestione(d.AziendaA, $"soggetti/{riva}/veicoli"), Json);
        Assert.Equal("GH123KL", suoi!.Single().Targa);
        foreach (var q in new[] { "gh 123", "123KL", "riva", "duca" })
            Assert.Equal(["GH123KL"], await TargheAsync(c, d.AziendaA, "veicoli?q=" + Uri.EscapeDataString(q)));
        Assert.Empty(await TargheAsync(c, d.AziendaA, "veicoli?q=zz999"));
    }

    [Fact]
    public async Task Targa_e_telaio_duplicati_409_con_il_veicolo_esistente()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var url = Gestione(d.AziendaA, "veicoli");
        var riva = await SoggettoAsync(c, d.AziendaA, "Riva", "Marco");
        var primo = await CreaAsync(c, d.AziendaA, Ducato(riva, targa: "GH123KL", telaio: Telaio));

        foreach (var doppio in new[] { Ducato(riva, targa: "gh 123kl"), Ducato(riva, telaio: Telaio.ToLower()) })
        {
            var problema = await ProblemaAsync(await c.PostAsJsonAsync(url, doppio), HttpStatusCode.Conflict);
            Assert.Equal(primo.Id, problema.GetProperty("veicoloId").GetInt32());
        }

        // Disattivato il primo, la targa è libera; riattivarlo mentre è usata no.
        var r = await c.PutAsJsonAsync($"{url}/{primo.Id}", Ducato(riva, targa: "GH123KL", telaio: Telaio, attivo: false));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        await CreaAsync(c, d.AziendaA, Ducato(riva, targa: "GH123KL"));
        var riattivato = await c.PutAsJsonAsync($"{url}/{primo.Id}", Ducato(riva, targa: "GH123KL", telaio: Telaio, attivo: true));
        Assert.Equal(HttpStatusCode.Conflict, riattivato.StatusCode);

        // In un'altra azienda targa e telaio sono liberi.
        var galli = await SoggettoAsync(d.AdminB(), d.AziendaB, "Galli", "Sara");
        await CreaAsync(d.AdminB(), d.AziendaB, Ducato(galli, targa: "GH123KL", telaio: Telaio));
    }

    [Theory]
    [InlineData("ZFA2500000212345O", HttpStatusCode.BadRequest)]
    [InlineData("ZFA2500000212345I", HttpStatusCode.BadRequest)]
    [InlineData("ZFA2500000212345Q", HttpStatusCode.BadRequest)]
    [InlineData("1234", HttpStatusCode.BadRequest)]
    [InlineData("ZFA250000021234567", HttpStatusCode.BadRequest)]
    [InlineData("12-345", HttpStatusCode.BadRequest)]
    [InlineData("12345", HttpStatusCode.Created)]
    [InlineData("IOQ 9876", HttpStatusCode.Created)]
    [InlineData(Telaio, HttpStatusCode.Created)]
    public async Task Controllo_del_telaio(string telaio, HttpStatusCode atteso)
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var riva = await SoggettoAsync(c, d.AziendaA, "Riva", "Marco");

        var r = await c.PostAsJsonAsync(Gestione(d.AziendaA, "veicoli"), Ducato(riva, telaio: telaio));

        if (atteso == HttpStatusCode.Created) Assert.Equal(atteso, r.StatusCode);
        else Assert.Equal("telaio", await CampiAsync(r));
    }

    [Fact]
    public async Task Senza_identificativi_proprietario_o_con_masse_incoerenti_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var url = Gestione(d.AziendaA, "veicoli");
        var riva = await SoggettoAsync(c, d.AziendaA, "Riva", "Marco");

        Assert.Equal("targa", await CampiAsync(await c.PostAsJsonAsync(url, Ducato(riva, targa: "  "))));
        Assert.Equal("proprietarioId", await CampiAsync(await c.PostAsJsonAsync(url, Ducato(null, targa: "AA000AA"))));
        Assert.Equal("massaInOrdineDiMarciaKg",
            await CampiAsync(await c.PostAsJsonAsync(url, Ducato(riva, targa: "AA000AA", massima: 3000, tara: 3500))));
    }

    [Fact]
    public async Task Veicolo_dell_azienda_400_funzione_non_attiva()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.AdminA();

        var r = await c.PostAsJsonAsync(Gestione(d.AziendaA, "veicoli"), Ducato(null, targa: "AA000AA", proprieta: "Azienda"));

        var errori = (await ProblemaAsync(r)).GetProperty("errors");
        Assert.Equal("Funzione non attiva", errori.GetProperty("proprieta")[0].GetString());
        Assert.False(await _f.LeggiAsync(db => db.Veicoli.IgnoreQueryFilters().AnyAsync()));
    }

    [Fact]
    public async Task Passaggio_di_proprieta_una_sola_riga_aperta_e_date_coerenti()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var riva = await SoggettoAsync(c, d.AziendaA, "Riva", "Marco");
        var galli = await SoggettoAsync(c, d.AziendaA, "Galli", "Sara");
        var v = await CreaAsync(c, d.AziendaA, Ducato(riva, targa: "GH123KL"));
        var url = Gestione(d.AziendaA, $"veicoli/{v.Id}/passaggio");
        var dal = v.Storico!.Single().Dal.AddDays(80);

        var r = await c.PostAsJsonAsync(url, new { soggettoId = galli, dal });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var scheda = await Leggi<VeicoloDto>(r);
        Assert.Equal((galli, "Galli Sara"), (scheda.ProprietarioId!.Value, scheda.Proprietario));
        Assert.Equal([("Galli Sara", dal, (DateOnly?)null), ("Riva Marco", v.Storico!.Single().Dal, (DateOnly?)dal)],
            scheda.Storico!.Select(p => (p.Proprietario, p.Dal, p.Al)));
        var righe = await _f.LeggiAsync(db => db.ProprietaVeicoli.Where(p => p.VeicoloId == v.Id).ToListAsync());
        Assert.Equal(galli, righe.Single(p => p.Al == null).SoggettoId);

        Assert.Equal("dal", await CampiAsync(await c.PostAsJsonAsync(url, new { soggettoId = riva, dal = dal.AddDays(-1) })));
        Assert.Equal("dal", await CampiAsync(await c.PostAsJsonAsync(url, new { soggettoId = riva })));
        Assert.Equal("soggettoId", await CampiAsync(await c.PostAsJsonAsync(url, new { soggettoId = galli, dal })));
        // Il proprietario non si cambia modificando la scheda.
        var put = await c.PutAsJsonAsync(Gestione(d.AziendaA, $"veicoli/{v.Id}"), Ducato(riva, targa: "GH123KL"));
        Assert.Equal("proprietarioId", await CampiAsync(put));
        Assert.Equal(2, await _f.LeggiAsync(db => db.ProprietaVeicoli.CountAsync(p => p.VeicoloId == v.Id)));

        // Chi ha avuto un veicolo non si cancella: si disattiva.
        var elimina = await c.DeleteAsync(Gestione(d.AziendaA, $"soggetti/{riva}"));
        Assert.Equal(HttpStatusCode.OK, elimina.StatusCode);
    }

    [Fact]
    public async Task Eliminare_un_veicolo_cancella_lo_storico()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var riva = await SoggettoAsync(c, d.AziendaA, "Riva", "Marco");
        var v = await CreaAsync(c, d.AziendaA, Ducato(riva, targa: "GH123KL"));

        var r = await c.DeleteAsync(Gestione(d.AziendaA, $"veicoli/{v.Id}"));

        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        Assert.False(await _f.LeggiAsync(db => db.ProprietaVeicoli.AnyAsync(p => p.VeicoloId == v.Id)));
    }

    [Fact]
    public async Task Veicolo_o_proprietario_di_un_altra_azienda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var galli = await SoggettoAsync(d.AdminB(), d.AziendaB, "Galli", "Sara");
        var altrui = await CreaAsync(d.AdminB(), d.AziendaB, Ducato(galli, targa: "BB000BB"));
        var c = d.AdminA();
        var riva = await SoggettoAsync(c, d.AziendaA, "Riva", "Marco");
        var mio = await CreaAsync(c, d.AziendaA, Ducato(riva, targa: "AA000AA"));
        string Url(string resto) => Gestione(d.AziendaA, resto);

        Assert.All(new[]
        {
            await c.GetAsync(Url($"veicoli/{altrui.Id}")),
            await c.PutAsJsonAsync(Url($"veicoli/{altrui.Id}"), Ducato(riva, targa: "CC000CC")),
            await c.DeleteAsync(Url($"veicoli/{altrui.Id}")),
            await c.PostAsJsonAsync(Url($"veicoli/{altrui.Id}/passaggio"), new { soggettoId = riva, dal = "2030-01-01" }),
            await c.GetAsync(Url($"soggetti/{galli}/veicoli")),
            await c.GetAsync(Gestione(d.AziendaB, "veicoli")),
        }, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));

        var creato = await c.PostAsJsonAsync(Url("veicoli"), Ducato(galli, targa: "DD000DD"));
        Assert.Equal("proprietarioId", await CampiAsync(creato));
        var passato = await c.PostAsJsonAsync(Url($"veicoli/{mio.Id}/passaggio"), new { soggettoId = galli, dal = "2030-01-01" });
        Assert.Equal("soggettoId", await CampiAsync(passato));
        Assert.Equal(["AA000AA"], await TargheAsync(c, d.AziendaA));
    }

    [Fact]
    public async Task Operatore_403()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.OperatoreA();

        foreach (var percorso in new[] { "veicoli", "veicoli/1", "soggetti/1/veicoli" })
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync(Gestione(d.AziendaA, percorso))).StatusCode);
    }
}
