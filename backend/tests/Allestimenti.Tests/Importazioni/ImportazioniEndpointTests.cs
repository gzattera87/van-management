using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Allestimenti.Api.Funzionalita.Importazioni;
using static Allestimenti.Tests.Importazioni.FileExcelDiProva;

namespace Allestimenti.Tests.Importazioni;

[Collection("pg")]
public class ImportazioniEndpointTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private const string Unita = "unita-misura";
    private static readonly byte[] FileUnita = Crea(["Sigla"], [["q"]]);
    private static readonly DatiUnitaMisura Elemento = new(2, "q", null, null);

    private static async Task<string[]> ErroriFile(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var p = await r.Content.ReadFromJsonAsync<JsonElement>();
        return [.. p.GetProperty("errors").GetProperty("file").EnumerateArray().Select(e => e.GetString()!)];
    }

    [Theory]
    [InlineData("dipendenti")]
    [InlineData("unita-misura")]
    public async Task Modello_scaricabile_per_ogni_anagrafica(string anagrafica)
    {
        var d = await _f.CreaDueAziendeAsync();
        var r = await d.AdminA().GetAsync(Url(d.AziendaA, anagrafica, "modello"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(ModelloExcel.ContentType, r.Content.Headers.ContentType?.MediaType);
        Assert.Equal($"modello-{anagrafica}.xlsx", r.Content.Headers.ContentDisposition?.FileNameStar ?? r.Content.Headers.ContentDisposition?.FileName);
    }

    [Fact]
    public async Task Anagrafica_sconosciuta_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminA().GetAsync(Url(d.AziendaA, "clienti", "modello"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminA().AnteprimaAsync(d.AziendaA, "clienti", FileUnita)).StatusCode);
    }

    [Fact]
    public async Task Operatore_403_su_modello_anteprima_e_conferma()
    {
        var d = await _f.CreaDueAziendeAsync();
        var op = d.OperatoreA();
        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync(Url(d.AziendaA, Unita, "modello"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.AnteprimaAsync(d.AziendaA, Unita, FileUnita)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.ConfermaAsync(d.AziendaA, Unita, [Elemento])).StatusCode);
    }

    [Fact]
    public async Task Non_membro_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        var b = d.AdminB();
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(Url(d.AziendaA, Unita, "modello"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.AnteprimaAsync(d.AziendaA, Unita, FileUnita)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.ConfermaAsync(d.AziendaA, Unita, [Elemento])).StatusCode);
    }

    [Fact]
    public async Task File_non_valido_400_con_il_motivo()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();

        Assert.Contains(".xlsx", (await ErroriFile(await admin.AnteprimaAsync(d.AziendaA, Unita, "sigla"u8.ToArray(), "unita.csv")))[0]);
        Assert.Contains("5 MB", (await ErroriFile(await admin.AnteprimaAsync(d.AziendaA, Unita, new byte[5 * 1024 * 1024 + 1])))[0]);
        Assert.Contains("Excel", (await ErroriFile(await admin.AnteprimaAsync(d.AziendaA, Unita, "non excel"u8.ToArray())))[0]);

        var troppe = Enumerable.Range(1, 2500).Select(i => new object?[] { $"u{i}" });
        Assert.Contains("2000", (await ErroriFile(await admin.AnteprimaAsync(d.AziendaA, Unita, Crea(["Sigla"], troppe))))[0]);

        // Il file delle unità caricato tra i dipendenti.
        Assert.Contains("Cognome, Email", (await ErroriFile(await admin.AnteprimaAsync(d.AziendaA, "dipendenti", FileUnita)))[0]);
    }

    [Fact]
    public async Task Conferma_vuota_o_oltre_2000_elementi_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ConfermaAsync<DatiUnitaMisura>(d.AziendaA, Unita, [])).StatusCode);
        var troppi = Enumerable.Range(1, 2001).Select(i => new DatiUnitaMisura(i + 1, $"u{i}", null, null));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ConfermaAsync(d.AziendaA, Unita, troppi)).StatusCode);
    }
}
