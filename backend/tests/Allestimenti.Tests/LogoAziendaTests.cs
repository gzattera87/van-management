using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

[Collection("pg")]
public class LogoAziendaTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string UrlCarica(int aziendaId) => $"/api/v1/aziende/{aziendaId}/admin/impostazioni/logo";
    private static string UrlLeggi(int aziendaId) => $"/api/v1/aziende/{aziendaId}/logo";

    private static Task<HttpResponseMessage> CaricaAsync(HttpClient c, int aziendaId, byte[] contenuto, string nome = "logo.png")
    {
        var file = new ByteArrayContent(contenuto);
        // Il tipo dichiarato non conta: vale la firma del contenuto.
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return c.PutAsync(UrlCarica(aziendaId), new MultipartFormDataContent { { file, "file", nome } });
    }

    private static async Task<string> VersioneCaricataAsync(HttpClient c, int aziendaId, byte[] contenuto)
    {
        var r = await CaricaAsync(c, aziendaId, contenuto);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<LogoDto>())!.Versione;
    }

    private Task<List<LogoAzienda>> LoghiAsync(int aziendaId) => _f.LeggiAsync(db => db.LoghiAzienda.IgnoreQueryFilters()
        .Where(x => x.AziendaId == aziendaId).ToListAsync());

    private static async Task ErroreAsync(HttpResponseMessage r, string messaggio)
    {
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType!.MediaType);
        var problema = await r.Content.ReadFromJsonAsync<Problema>();
        Assert.Equal([messaggio], problema!.Errors["file"]);
    }

    private record Problema(Dictionary<string, string[]> Errors);

    [Fact]
    public async Task Primo_caricamento_sostituzione_e_stesso_file()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();

        var prima = await VersioneCaricataAsync(admin, d.AziendaA, FormatoLogoTests.Png);
        var salvato = Assert.Single(await LoghiAsync(d.AziendaA));
        Assert.Equal((prima, "image/png"), (salvato.Versione, salvato.TipoContenuto));
        Assert.NotNull(salvato.CreatoDaId);

        var seconda = await VersioneCaricataAsync(admin, d.AziendaA, FormatoLogoTests.Jpeg);
        Assert.NotEqual(prima, seconda);
        salvato = Assert.Single(await LoghiAsync(d.AziendaA));
        Assert.Equal((seconda, "image/jpeg"), (salvato.Versione, salvato.TipoContenuto));
        Assert.Equal(FormatoLogoTests.Jpeg, salvato.Contenuto);

        Assert.Equal(seconda, await VersioneCaricataAsync(admin, d.AziendaA, FormatoLogoTests.Jpeg));
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"/>", "logo.svg")]
    [InlineData("%PDF-1.7", "logo.pdf")]
    [InlineData("solo testo", "logo.png")]
    public async Task Formato_non_ammesso_400_e_logo_invariato(string testo, string nome)
    {
        var d = await _f.CreaDueAziendeAsync();
        var versione = await VersioneCaricataAsync(d.AdminA(), d.AziendaA, FormatoLogoTests.Png);

        await ErroreAsync(await CaricaAsync(d.AdminA(), d.AziendaA, Encoding.ASCII.GetBytes(testo), nome),
            "Formati ammessi: PNG, JPEG, WebP");

        Assert.Equal(versione, Assert.Single(await LoghiAsync(d.AziendaA)).Versione);
    }

    [Fact]
    public async Task File_troppo_grande_o_mancante_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var grande = new byte[600 * 1024];
        FormatoLogoTests.Png.CopyTo(grande, 0);

        await ErroreAsync(await CaricaAsync(d.AdminA(), d.AziendaA, grande), "Il logo può pesare al massimo 512 KB");
        await ErroreAsync(await CaricaAsync(d.AdminA(), d.AziendaA, []), "Scegli un'immagine");
        await ErroreAsync(await d.AdminA().PutAsync(UrlCarica(d.AziendaA),
            new MultipartFormDataContent { { new StringContent("x"), "altro" } }), "Scegli un'immagine");
        Assert.Empty(await LoghiAsync(d.AziendaA));
    }

    [Fact]
    public async Task Rimozione_anche_senza_logo_204()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        await VersioneCaricataAsync(admin, d.AziendaA, FormatoLogoTests.Png);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(UrlCarica(d.AziendaA))).StatusCode);
        Assert.Empty(await LoghiAsync(d.AziendaA));
        Assert.Null(Assert.Single((await admin.MeAsync())!.Aziende).LogoVersione);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(UrlCarica(d.AziendaA))).StatusCode);
    }

    [Fact]
    public async Task Un_operatore_scarica_il_logo_con_ETag_e_riceve_304_se_non_e_cambiato()
    {
        var d = await _f.CreaDueAziendeAsync();
        var operatore = d.OperatoreA();
        Assert.Equal(HttpStatusCode.NotFound, (await operatore.GetAsync(UrlLeggi(d.AziendaA))).StatusCode);

        var versione = await VersioneCaricataAsync(d.AdminA(), d.AziendaA, FormatoLogoTests.Png);

        var r = await operatore.GetAsync(UrlLeggi(d.AziendaA));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(FormatoLogoTests.Png, await r.Content.ReadAsByteArrayAsync());
        Assert.Equal("image/png", r.Content.Headers.ContentType!.MediaType);
        Assert.Equal($"\"{versione}\"", r.Headers.ETag!.Tag);
        Assert.Equal("no-cache, private", r.Headers.CacheControl!.ToString());
        Assert.Equal("nosniff", Assert.Single(r.Headers.GetValues("X-Content-Type-Options")));

        var richiesta = new HttpRequestMessage(HttpMethod.Get, UrlLeggi(d.AziendaA));
        richiesta.Headers.IfNoneMatch.Add(r.Headers.ETag);
        var invariato = await operatore.SendAsync(richiesta);
        Assert.Equal(HttpStatusCode.NotModified, invariato.StatusCode);
        Assert.Empty(await invariato.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Me_riporta_la_versione_del_logo_di_ogni_azienda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var versione = await VersioneCaricataAsync(d.AdminA(), d.AziendaA, FormatoLogoTests.Png);
        await _f.SeedAsync(async db =>
        {
            db.Dipendenti.Add(AppFactory.NuovoDipendente(d.AziendaB, d.EmailAdminA));
            await db.SaveChangesAsync();
        });

        var aziende = (await d.AdminA().MeAsync())!.Aziende;

        Assert.Equal(versione, aziende.Single(a => a.Id == d.AziendaA).LogoVersione);
        Assert.Null(aziende.Single(a => a.Id == d.AziendaB).LogoVersione);
    }

    [Fact]
    public async Task Un_operatore_non_carica_e_non_rimuove_il_logo()
    {
        var d = await _f.CreaDueAziendeAsync();
        var versione = await VersioneCaricataAsync(d.AdminA(), d.AziendaA, FormatoLogoTests.Png);
        var operatore = d.OperatoreA();

        Assert.Equal(HttpStatusCode.Forbidden, (await CaricaAsync(operatore, d.AziendaA, FormatoLogoTests.Jpeg)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await operatore.DeleteAsync(UrlCarica(d.AziendaA))).StatusCode);

        Assert.Equal(versione, Assert.Single(await LoghiAsync(d.AziendaA)).Versione);
    }

    [Fact]
    public async Task Il_logo_e_isolato_per_azienda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var versione = await VersioneCaricataAsync(d.AdminA(), d.AziendaA, FormatoLogoTests.Png);

        // B non è dipendente di A: 404 anche se il logo c'è.
        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminB().GetAsync(UrlLeggi(d.AziendaA))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CaricaAsync(d.AdminB(), d.AziendaA, FormatoLogoTests.Jpeg)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminB().DeleteAsync(UrlCarica(d.AziendaA))).StatusCode);
        // E B continua a non avere un logo, anche dopo una rimozione che non tocca A.
        Assert.Equal(HttpStatusCode.NotFound, (await d.AdminB().GetAsync(UrlLeggi(d.AziendaB))).StatusCode);
        Assert.Null(Assert.Single((await d.AdminB().MeAsync())!.Aziende).LogoVersione);
        Assert.Equal(HttpStatusCode.NoContent, (await d.AdminB().DeleteAsync(UrlCarica(d.AziendaB))).StatusCode);

        Assert.Equal(versione, Assert.Single(await LoghiAsync(d.AziendaA)).Versione);
    }
}
