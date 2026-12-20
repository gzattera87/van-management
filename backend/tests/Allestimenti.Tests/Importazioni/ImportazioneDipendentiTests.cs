using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Api.Funzionalita.Importazioni;
using Allestimenti.Domain.Entita;
using static Allestimenti.Tests.Importazioni.FileExcelDiProva;

namespace Allestimenti.Tests.Importazioni;

[Collection("pg")]
public class ImportazioneDipendentiTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly string[] Colonne =
        ["Nome", "Cognome", "Email", "Ruolo", "Registra ore"];

    [Fact]
    public async Task Predefiniti_e_regole_del_dipendente()
    {
        var d = await _f.CreaDueAziendeAsync();
        var a = await d.AdminA().LeggiAnteprimaAsync<DatiDipendente>(d.AziendaA, "dipendenti", Crea(Colonne,
        [
            ["Luca", "Bianchi", "Luca.Bianchi@Test.it", null, null],
            ["Anna", "Verdi", "anna@test.it", "Capo", "No"],
            [],
            ["", "Rossi", "mario@", "Operatore", "Sì"],
            ["Sara", "Neri", "sara@test.it", "amministratore", "no"],
            ["Ugo", "Gialli", "ugo@test.it", "ufficio", null],
        ]));

        var luca = a.Elementi[0];
        Assert.Equal(StatoElemento.Valido, luca.Stato);
        Assert.Equal(("luca.bianchi@test.it", RuoloDipendente.Operatore, true), (luca.Dati!.Email, luca.Dati.Ruolo, luca.Dati.RegistraOre));

        Assert.Equal(["Riga 3: Ruolo non valido: Amministratore, Operatore o Ufficio"], a.Elementi[1].Errori);

        // Riga 5 con due motivi: nome mancante ed email non valida.
        var mario = a.Elementi[2];
        Assert.Equal([5], mario.Righe);
        Assert.Equal(2, mario.Errori.Count);
        Assert.All(mario.Errori, e => Assert.StartsWith("Riga 5:", e));
        Assert.Contains(mario.Errori, e => e.Contains("Email"));
        Assert.Contains(mario.Errori, e => e.Contains("Nome"));

        Assert.Equal(RuoloDipendente.Amministratore, a.Elementi[3].Dati!.Ruolo);
        Assert.Equal(RuoloDipendente.Ufficio, a.Elementi[4].Dati!.Ruolo);
    }

    [Fact]
    public async Task Ufficio_non_importa_dipendenti_403()
    {
        var d = await _f.CreaDueAziendeAsync();
        var ufficio = d.UfficioA();
        var file = Crea(Colonne, [["N", "C", "n@test.it", null, null]]);
        Assert.Equal(HttpStatusCode.Forbidden, (await ufficio.GetAsync(Url(d.AziendaA, "dipendenti", "modello"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ufficio.AnteprimaAsync(d.AziendaA, "dipendenti", file)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ufficio.ConfermaAsync(d.AziendaA, "dipendenti",
            [new DatiDipendente(2, "N", "C", "n@test.it", RuoloDipendente.Operatore, true)])).StatusCode);
    }

    [Fact]
    public async Task Email_di_un_dipendente_disattivato_gia_presente()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(async db =>
        {
            db.Dipendenti.Add(AppFactory.NuovoDipendente(d.AziendaA, "ex@test.it", attivo: false));
            await db.SaveChangesAsync();
        });
        var a = await d.AdminA().LeggiAnteprimaAsync<DatiDipendente>(d.AziendaA, "dipendenti",
            Crea(Colonne, [["Ex", "Dipendente", "EX@test.it", null, "No"]]));
        Assert.Equal(StatoElemento.GiaPresente, Assert.Single(a.Elementi).Stato);
        Assert.False(await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.Email == "ex@test.it").Select(x => x.Attivo).SingleAsync()));
    }

    [Fact]
    public async Task Dipendente_con_account_esistente_collegato_e_accede_all_azienda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var giulia = _f.Client("uid-giulia", "giulia@test.it");
        Assert.Empty((await giulia.MeAsync())!.Aziende);

        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiDipendente>(d.AziendaA, "dipendenti",
            Crea(Colonne, [["Giulia", "Verdi", "Giulia@test.it", null, null], ["Piero", "Blu", "piero@test.it", null, null]]));
        Assert.Equal(HttpStatusCode.OK, (await admin.ConfermaAsync(d.AziendaA, "dipendenti", a.Validi())).StatusCode);

        var dipendenti = (await admin.GetFromJsonAsync<PaginaDto<DipendenteDto>>($"/api/v1/aziende/{d.AziendaA}/admin/dipendenti", Json))!.Elementi;
        Assert.True(dipendenti!.Single(x => x.Email == "giulia@test.it").Collegato);
        Assert.False(dipendenti!.Single(x => x.Email == "piero@test.it").Collegato);
        Assert.Contains((await giulia.MeAsync())!.Aziende, x => x.Id == d.AziendaA);
        Assert.Equal(HttpStatusCode.OK, (await giulia.GetAsync($"/api/v1/aziende/{d.AziendaA}/contesto")).StatusCode);
    }

    [Fact]
    public async Task Dieci_validi_otto_selezionati_otto_creati()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiDipendente>(d.AziendaA, "dipendenti",
            Crea(Colonne, Enumerable.Range(1, 10).Select(i => new object?[] { "N", $"C{i}", $"d{i}@test.it", null, "No" })));
        Assert.Equal(10, a.Valide);

        var r = await admin.ConfermaAsync(d.AziendaA, "dipendenti", a.Validi().Skip(2));
        Assert.Equal(8, (await r.Content.ReadFromJsonAsync<EsitoImportazioneDto>())!.Creati);
        Assert.Equal(8, await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaA && x.Email.StartsWith("d"))));
    }
}
