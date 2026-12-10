using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using Rapportini.Api.Funzionalita.Importazioni;
using Rapportini.Domain.Entita;
using static Rapportini.Tests.Importazioni.FileExcelDiProva;

namespace Rapportini.Tests.Importazioni;

[Collection("pg")]
public class ImportazioneDipendentiTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly string[] Colonne =
        ["Nome", "Cognome", "Email", "Ruolo", "Registra ore", "Costo orario", "Costo interno orario"];

    [Fact]
    public async Task Predefiniti_e_regole_del_dipendente()
    {
        var d = await _f.CreaDueAziendeAsync();
        var a = await d.AdminA().LeggiAnteprimaAsync<DatiDipendente>(d.AziendaA, "dipendenti", Crea(Colonne,
        [
            ["Luca", "Bianchi", "Luca.Bianchi@Test.it", null, null, 32, null],
            ["Anna", "Verdi", "anna@test.it", "Capo", "No", null, null],
            [],
            ["Mario", "Rossi", "mario@", "Operatore", "Sì", null, null],
            ["Sara", "Neri", "sara@test.it", "amministratore", "no", null, 20],
        ]));

        var luca = a.Elementi[0];
        Assert.Equal(StatoElemento.Valido, luca.Stato);
        Assert.Equal(("luca.bianchi@test.it", RuoloDipendente.Operatore, true), (luca.Dati!.Email, luca.Dati.Ruolo, luca.Dati.RegistraOre));

        Assert.Equal(["Riga 3: Ruolo non valido: Amministratore o Operatore"], a.Elementi[1].Errori);

        // Riga 5 con due motivi: email non valida e costo orario mancante per chi registra le ore.
        var mario = a.Elementi[2];
        Assert.Equal([5], mario.Righe);
        Assert.Equal(2, mario.Errori.Count);
        Assert.Contains(mario.Errori, e => e.StartsWith("Riga 5:") && e.Contains("Email"));
        Assert.Contains("Riga 5: Il costo orario è obbligatorio per chi registra le ore", mario.Errori);

        Assert.Equal(StatoElemento.Valido, a.Elementi[3].Stato);
        Assert.Equal(RuoloDipendente.Amministratore, a.Elementi[3].Dati!.Ruolo);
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
            Crea(Colonne, [["Ex", "Dipendente", "EX@test.it", null, "No", null, null]]));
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
            Crea(Colonne, [["Giulia", "Verdi", "Giulia@test.it", null, null, 30, null], ["Piero", "Blu", "piero@test.it", null, null, 28, null]]));
        Assert.Equal(HttpStatusCode.OK, (await admin.ConfermaAsync(d.AziendaA, "dipendenti", a.Validi())).StatusCode);

        var dipendenti = await admin.GetFromJsonAsync<List<DipendenteDto>>($"/api/v1/aziende/{d.AziendaA}/admin/dipendenti", Json);
        Assert.True(dipendenti!.Single(x => x.Email == "giulia@test.it").Collegato);
        Assert.False(dipendenti!.Single(x => x.Email == "piero@test.it").Collegato);
        Assert.Contains((await giulia.MeAsync())!.Aziende, x => x.Id == d.AziendaA);
        Assert.Equal(HttpStatusCode.OK, (await giulia.GetAsync($"/api/v1/aziende/{d.AziendaA}/clienti")).StatusCode);
    }

    [Fact]
    public async Task Dieci_validi_otto_selezionati_otto_creati()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiDipendente>(d.AziendaA, "dipendenti",
            Crea(Colonne, Enumerable.Range(1, 10).Select(i => new object?[] { "N", $"C{i}", $"d{i}@test.it", null, "No", null, null })));
        Assert.Equal(10, a.Valide);

        var r = await admin.ConfermaAsync(d.AziendaA, "dipendenti", a.Validi().Skip(2));
        Assert.Equal(8, (await r.Content.ReadFromJsonAsync<EsitoImportazioneDto>())!.Creati);
        Assert.Equal(8, await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaA && x.Email.StartsWith("d"))));
    }
}
