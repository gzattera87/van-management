using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Rapportini.Api.Funzionalita.Importazioni;
using static Rapportini.Tests.Importazioni.FileExcelDiProva;

namespace Rapportini.Tests.Importazioni;

[Collection("pg")]
public class ImportazioniEndpointTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly byte[] FileMezzi = Crea(["Nome", "Targa", "Costo al km"], [["Furgone", "AB123CD", 0.35]]);

    private static async Task<string[]> ErroriFile(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var p = await r.Content.ReadFromJsonAsync<JsonElement>();
        return [.. p.GetProperty("errors").GetProperty("file").EnumerateArray().Select(e => e.GetString()!)];
    }

    [Theory]
    [InlineData("clienti")]
    [InlineData("dipendenti")]
    [InlineData("tipi-attivita")]
    [InlineData("attrezzature")]
    [InlineData("mezzi")]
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
        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminA().GetAsync(Url(d.AziendaA, "interventi", "modello"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminA().AnteprimaAsync(d.AziendaA, "interventi", FileMezzi)).StatusCode);
    }

    [Fact]
    public async Task Operatore_403_su_modello_anteprima_e_conferma()
    {
        var d = await _f.CreaDueAziendeAsync();
        var op = d.OperatoreA();
        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync(Url(d.AziendaA, "mezzi", "modello"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.AnteprimaAsync(d.AziendaA, "mezzi", FileMezzi)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await op.ConfermaAsync(d.AziendaA, "mezzi", [new DatiMezzo(2, "Furgone", null, null)])).StatusCode);
    }

    [Fact]
    public async Task Non_membro_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        var b = d.AdminB();
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(Url(d.AziendaA, "mezzi", "modello"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.AnteprimaAsync(d.AziendaA, "mezzi", FileMezzi)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await b.ConfermaAsync(d.AziendaA, "mezzi", [new DatiMezzo(2, "Furgone", null, null)])).StatusCode);
    }

    [Fact]
    public async Task File_non_valido_400_con_il_motivo()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();

        Assert.Contains(".xlsx", (await ErroriFile(await admin.AnteprimaAsync(d.AziendaA, "mezzi", "nome;targa"u8.ToArray(), "mezzi.csv")))[0]);
        Assert.Contains("1 MB", (await ErroriFile(await admin.AnteprimaAsync(d.AziendaA, "mezzi", new byte[1024 * 1024 + 1])))[0]);
        Assert.Contains("Excel", (await ErroriFile(await admin.AnteprimaAsync(d.AziendaA, "mezzi", "non excel"u8.ToArray())))[0]);

        var seicento = Enumerable.Range(1, 600).Select(i => new object?[] { $"Mezzo {i}" });
        Assert.Contains("500", (await ErroriFile(await admin.AnteprimaAsync(d.AziendaA, "mezzi", Crea(["Nome"], seicento))))[0]);

        // Il modello dei mezzi caricato tra i dipendenti.
        Assert.Contains("Cognome, Email", (await ErroriFile(await admin.AnteprimaAsync(d.AziendaA, "dipendenti", FileMezzi)))[0]);
    }

    [Fact]
    public async Task Conferma_vuota_o_oltre_500_elementi_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ConfermaAsync<DatiMezzo>(d.AziendaA, "mezzi", [])).StatusCode);
        var troppi = Enumerable.Range(1, 501).Select(i => new DatiMezzo(i + 1, $"Mezzo {i}", null, null));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.ConfermaAsync(d.AziendaA, "mezzi", troppi)).StatusCode);
    }
}
