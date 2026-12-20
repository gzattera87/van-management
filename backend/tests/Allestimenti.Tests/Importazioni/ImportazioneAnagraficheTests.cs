using System.Net;
using System.Net.Http.Json;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Api.Funzionalita.Importazioni;
using Microsoft.EntityFrameworkCore;
using static Allestimenti.Tests.Importazioni.FileExcelDiProva;

namespace Allestimenti.Tests.Importazioni;

[Collection("pg")]
public class ImportazioneUnitaMisuraTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly string[] Colonne = ["Sigla", "Descrizione", "Decimali"];

    [Fact]
    public async Task Anteprima_senza_effetti_poi_conferma_in_coda_dall_Ufficio()
    {
        var d = await _f.CreaDueAziendeAsync();
        var ufficio = d.UfficioA();
        var a = await ufficio.LeggiAnteprimaAsync<DatiUnitaMisura>(d.AziendaA, "unita-misura", Crea(Colonne,
            [["q", "quintale", 2], ["PZ ", null, null], ["t", null, 5]]));

        Assert.Equal([StatoElemento.Valido, StatoElemento.GiaPresente, StatoElemento.Errore], a.Elementi.Select(e => e.Stato));
        Assert.Equal(["Riga 4: Decimali: un numero intero da 0 a 3"], a.Elementi[2].Errori);
        Assert.False(await _f.LeggiAsync(db => db.UnitaMisura.IgnoreQueryFilters().AnyAsync(x => x.Sigla == "q")));

        var r = await ufficio.ConfermaAsync(d.AziendaA, "unita-misura", a.Validi());
        Assert.Equal(1, (await r.Content.ReadFromJsonAsync<EsitoImportazioneDto>())!.Creati);
        var q = await _f.LeggiAsync(db => db.UnitaMisura.IgnoreQueryFilters().SingleAsync(x => x.Sigla == "q"));
        Assert.Equal((d.AziendaA, (short)2, (short)DatiInizialiAzienda.Unita.Length), (q.AziendaId, q.Decimali, q.Ordine));
    }

    [Fact]
    public async Task Creata_nel_frattempo_conferma_400_e_niente_salvato()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiUnitaMisura>(d.AziendaA, "unita-misura",
            Crea(Colonne, [["q", null, null], ["t", null, null]]));
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(
            $"/api/v1/aziende/{d.AziendaA}/gestione/unita-misura", new { sigla = "t" })).StatusCode);

        var r = await admin.ConfermaAsync(d.AziendaA, "unita-misura", a.Validi());

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("riga 3", await r.Content.ReadAsStringAsync());
        Assert.False(await _f.LeggiAsync(db => db.UnitaMisura.IgnoreQueryFilters().AnyAsync(x => x.Sigla == "q")));
    }
}
