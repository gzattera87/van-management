using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using Rapportini.Api.Funzionalita.Importazioni;
using Rapportini.Domain.Entita;
using static Rapportini.Tests.Importazioni.FileExcelDiProva;

namespace Rapportini.Tests.Importazioni;

/// <summary>Tipi di attività, attrezzature e mezzi.</summary>
[Collection("pg")]
public class ImportazioneAnagraficheTests(PostgresFixture pg) : IAsyncLifetime
{
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly string[] Tipi = ["Nome", "Tariffa oraria"];
    private static readonly string[] Attrezzature = ["Nome", "Tipo costo", "Costo", "Unità di misura"];
    private static readonly string[] Mezzi = ["Nome", "Targa", "Costo al km"];

    private static async Task<JsonElement> Problema(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        return await r.Content.ReadFromJsonAsync<JsonElement>();
    }

    // --- Tipi di attività ---

    [Fact]
    public async Task Tipi_attivita_anteprima_senza_effetti_poi_conferma_in_coda()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(async db =>
        {
            db.TipiAttivita.Add(new TipoAttivita { AziendaId = d.AziendaA, Nome = "Esistente", Ordine = 4 });
            await db.SaveChangesAsync();
        });
        var admin = d.AdminA();
        var nomi = Enumerable.Range(1, 8).Select(i => $"Attività {i}").ToList();
        var file = Crea(Tipi, nomi.Select((n, i) => new object?[] { n, i == 0 ? 35.5 : null }));

        var a = await admin.LeggiAnteprimaAsync<DatiTipoAttivita>(d.AziendaA, "tipi-attivita", file);
        Assert.Equal(8, a.Valide);
        Assert.All(a.Elementi, e => Assert.Equal(StatoElemento.Valido, e.Stato));
        Assert.Equal(1, await _f.LeggiAsync(db => db.TipiAttivita.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaA)));

        var r = await admin.ConfermaAsync(d.AziendaA, "tipi-attivita", a.Validi());
        Assert.Equal(8, (await r.Content.ReadFromJsonAsync<EsitoImportazioneDto>())!.Creati);
        var creati = await admin.GetFromJsonAsync<List<TipoAttivitaDto>>($"/api/v1/aziende/{d.AziendaA}/admin/tipi-attivita", Json);
        Assert.Equal(["Esistente", .. nomi], creati!.Select(x => x.Nome));
        Assert.Equal(Enumerable.Range(4, 9).Select(i => (short)i), creati!.Select(x => x.Ordine));
        Assert.Equal(35.5m, creati![1].TariffaOraria);
        Assert.All(creati!, x => Assert.True(x.Attivo));
    }

    [Fact]
    public async Task Tipo_attivita_gia_presente_per_nome_tra_gli_attivi()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(async db =>
        {
            db.TipiAttivita.AddRange(
                new TipoAttivita { AziendaId = d.AziendaA, Nome = "decespugliatore " },
                new TipoAttivita { AziendaId = d.AziendaA, Nome = "Vecchia", Attivo = false });
            await db.SaveChangesAsync();
        });
        var a = await d.AdminA().LeggiAnteprimaAsync<DatiTipoAttivita>(d.AziendaA, "tipi-attivita",
            Crea(Tipi, [["Decespugliatore", 20], ["vecchia", null]]));
        Assert.Equal(StatoElemento.GiaPresente, a.Elementi[0].Stato);
        Assert.Equal(StatoElemento.Valido, a.Elementi[1].Stato);
    }

    [Fact]
    public async Task Nome_presente_solo_in_un_altra_azienda_valido_e_creato_nella_rotta()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(async db =>
        {
            db.TipiAttivita.Add(new TipoAttivita { AziendaId = d.AziendaB, Nome = "Potatura" });
            await db.SaveChangesAsync();
        });
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiTipoAttivita>(d.AziendaA, "tipi-attivita", Crea(Tipi, [["Potatura"]]));
        Assert.Equal(StatoElemento.Valido, Assert.Single(a.Elementi).Stato);
        Assert.Equal(HttpStatusCode.OK, (await admin.ConfermaAsync(d.AziendaA, "tipi-attivita", a.Validi())).StatusCode);

        Assert.Equal(1, await _f.LeggiAsync(db => db.TipiAttivita.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaA && x.Nome == "Potatura")));
        Assert.Equal(1, await _f.LeggiAsync(db => db.TipiAttivita.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaB)));
    }

    // --- Attrezzature ---

    [Fact]
    public async Task Attrezzature_regole_dell_app()
    {
        var d = await _f.CreaDueAziendeAsync();
        var a = await d.AdminA().LeggiAnteprimaAsync<DatiAttrezzatura>(d.AziendaA, "attrezzature", Crea(Attrezzature,
        [
            ["Terriccio", "Unitario", 5.5, null],
            ["Tosaerba", "orario", 12, "pz"],
            ["Concime", "Unitario", "12,345", "sacco"],
            ["Rete", "A peso", 3, "kg"],
        ]));

        Assert.Equal(StatoElemento.Errore, a.Elementi[0].Stato);
        Assert.Contains(a.Elementi[0].Errori, e => e.Contains("unità di misura è obbligatoria"));

        Assert.Equal(StatoElemento.Valido, a.Elementi[1].Stato);
        Assert.Equal(TipoCosto.Orario, a.Elementi[1].Dati!.TipoCosto);
        Assert.Equal("h", a.Elementi[1].Dati!.UnitaMisura);

        Assert.Equal(StatoElemento.Errore, a.Elementi[2].Stato);
        Assert.Contains(a.Elementi[2].Errori, e => e.StartsWith("Riga 4: Costo: Al massimo 2 decimali"));
        Assert.Equal(["Riga 5: Tipo costo non valido: Orario o Unitario"], a.Elementi[3].Errori);
    }

    [Fact]
    public async Task Attrezzatura_gia_presente_non_cambia_costo()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(async db =>
        {
            db.Attrezzature.Add(new Attrezzatura
            {
                AziendaId = d.AziendaA, Nome = "decespugliatore ", TipoCosto = TipoCosto.Orario, Costo = 8,
                UnitaMisuraId = await _f.UnitaIdAsync(d.AziendaA, "h"),
            });
            await db.SaveChangesAsync();
        });
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiAttrezzatura>(d.AziendaA, "attrezzature",
            Crea(Attrezzature, [["Decespugliatore", "Orario", 15, null], ["Soffiatore", "Orario", 6, null]]));
        Assert.Equal(StatoElemento.GiaPresente, a.Elementi[0].Stato);

        Assert.Equal(HttpStatusCode.OK, (await admin.ConfermaAsync(d.AziendaA, "attrezzature", a.Validi())).StatusCode);
        Assert.Equal(8m, await _f.LeggiAsync(db => db.Attrezzature.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA && x.Nome == "decespugliatore ").Select(x => x.Costo).SingleAsync()));
        // La conferma di un elemento già presente è rifiutata.
        var r = await admin.ConfermaAsync(d.AziendaA, "attrezzature", [new DatiAttrezzatura(2, "Decespugliatore", TipoCosto.Orario, 15, null)]);
        Assert.Contains(MotoreImportazione.MotivoGiaPresente, (await Problema(r)).GetProperty("errors").GetProperty("riga 2")[0].GetString());
    }

    [Fact]
    public async Task Conferma_di_12_attrezzature_attive_in_coda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiAttrezzatura>(d.AziendaA, "attrezzature",
            Crea(Attrezzature, Enumerable.Range(1, 12).Select(i => new object?[] { $"Attrezzo {i}", "Unitario", i, "pz" })));
        var r = await admin.ConfermaAsync(d.AziendaA, "attrezzature", a.Validi());
        Assert.Equal(12, (await r.Content.ReadFromJsonAsync<EsitoImportazioneDto>())!.Creati);

        var creati = await admin.GetFromJsonAsync<List<AttrezzaturaDto>>($"/api/v1/aziende/{d.AziendaA}/admin/attrezzature", Json);
        Assert.Equal(12, creati!.Count);
        Assert.All(creati, x => Assert.True(x.Attivo));
        Assert.Equal(Enumerable.Range(0, 12).Select(i => (short)i), creati.Select(x => x.Ordine));
    }

    // --- Unità di misura delle attrezzature ---

    [Fact]
    public async Task Modello_attrezzature_propone_le_unita_attive_senza_le_ore()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(db => db.UnitaMisura.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA && x.Sigla != "h" && x.Sigla != "pz" && x.Sigla != "sacco")
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Attivo, false)));

        var r = await d.AdminA().GetAsync(Url(d.AziendaA, "attrezzature", "modello"));
        using var wb = new XLWorkbook(new MemoryStream(await r.Content.ReadAsByteArrayAsync()));
        Assert.Equal(["Unità di misura", "pz", "sacco"],
            wb.Worksheet("Elenchi").Column(2).CellsUsed().Select(c => c.GetString()));
        Assert.Equal(2, wb.Worksheet("Attrezzature").DataValidations.Count());
    }

    [Fact]
    public async Task Sigla_riconosciuta_senza_distinzione_di_maiuscole_e_spazi()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiAttrezzatura>(d.AziendaA, "attrezzature",
            Crea(Attrezzature, [["Terriccio", "Unitario", 8, " SACCO"]]));
        var elemento = Assert.Single(a.Elementi);
        Assert.Equal(StatoElemento.Valido, elemento.Stato);
        var sacco = await _f.UnitaIdAsync(d.AziendaA, "sacco");
        Assert.Equal(("sacco", sacco), (elemento.Dati!.UnitaMisura, elemento.Dati.UnitaMisuraId));

        Assert.Equal(HttpStatusCode.OK, (await admin.ConfermaAsync(d.AziendaA, "attrezzature", a.Validi())).StatusCode);
        Assert.Equal(sacco, await _f.LeggiAsync(db => db.Attrezzature.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA).Select(x => x.UnitaMisuraId).SingleAsync()));
    }

    [Fact]
    public async Task Unita_sconosciuta_o_di_un_altra_azienda_in_errore_e_non_creata()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(async db =>
        {
            db.UnitaMisura.Add(new UnitaMisura { AziendaId = d.AziendaB, Sigla = "bancale" });
            await db.SaveChangesAsync();
        });
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiAttrezzatura>(d.AziendaA, "attrezzature",
            Crea(Attrezzature, [["Mattoni", "Unitario", 100, "bancale"], ["Noleggio", "Unitario", 10, "h"]]));
        Assert.Equal(["Riga 2: Unità di misura sconosciuta: bancale"], a.Elementi[0].Errori);
        Assert.Equal(["Riga 3: Unità di misura sconosciuta: h"], a.Elementi[1].Errori);

        // Anche inviata a mano, con l'Id dell'unità di B, la conferma non la accetta e non crea nulla.
        var r = await admin.ConfermaAsync(d.AziendaA, "attrezzature",
            [new DatiAttrezzatura(2, "Mattoni", TipoCosto.Unitario, 100, "bancale", await _f.UnitaIdAsync(d.AziendaB, "bancale"))]);
        await Problema(r);
        Assert.Equal(0, await _f.LeggiAsync(db => db.Attrezzature.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaA)));
        Assert.Equal(0, await _f.LeggiAsync(db => db.UnitaMisura.IgnoreQueryFilters()
            .CountAsync(x => x.AziendaId == d.AziendaA && x.Sigla == "bancale")));
    }

    [Fact]
    public async Task Unita_disattivata_dopo_l_anteprima_conferma_400_e_nulla_salvato()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiAttrezzatura>(d.AziendaA, "attrezzature",
            Crea(Attrezzature, [["Soffiatore", "Orario", 6, null], ["Terriccio", "Unitario", 8, "sacco"]]));
        Assert.Equal(2, a.Valide);
        var sacco = await _f.UnitaIdAsync(d.AziendaA, "sacco");
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/v1/aziende/{d.AziendaA}/admin/unita-misura/{sacco}",
            new { sigla = "sacco", attivo = false })).StatusCode);

        var p = await Problema(await admin.ConfermaAsync(d.AziendaA, "attrezzature", a.Validi()));
        Assert.True(p.GetProperty("errors").TryGetProperty("riga 3", out _));
        Assert.Equal(0, await _f.LeggiAsync(db => db.Attrezzature.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaA)));
    }

    // --- Importazione delle unità di misura ---

    [Fact]
    public async Task Unita_di_misura_modello_gia_presenti_e_conferma_in_coda()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();

        var modello = await admin.GetAsync(Url(d.AziendaA, "unita-misura", "modello"));
        using (var wb = new XLWorkbook(new MemoryStream(await modello.Content.ReadAsByteArrayAsync())))
        {
            Assert.Equal(["Sigla", "Descrizione"], wb.Worksheet("Unità di misura").Row(1).CellsUsed().Select(c => c.GetString()));
            Assert.True(wb.Worksheets.Contains("Istruzioni"));
        }

        var a = await admin.LeggiAnteprimaAsync<DatiUnitaMisura>(d.AziendaA, "unita-misura", Crea(["Sigla", "Descrizione"],
            [["Sacco", "altro testo"], [" bancale ", "pallet"], ["rotolo", null], ["BANCALE", null], ["1234567890123456", null]]));
        Assert.Equal(
            [StatoElemento.GiaPresente, StatoElemento.Valido, StatoElemento.Valido, StatoElemento.Errore, StatoElemento.Errore],
            a.Elementi.Select(e => e.Stato));

        var r = await admin.ConfermaAsync(d.AziendaA, "unita-misura", a.Validi());
        Assert.Equal(2, (await r.Content.ReadFromJsonAsync<EsitoImportazioneDto>())!.Creati);
        var unita = await admin.GetFromJsonAsync<List<UnitaMisuraDto>>($"/api/v1/aziende/{d.AziendaA}/admin/unita-misura", Json);
        Assert.Equal([("bancale", "pallet"), ("rotolo", null)], unita!.TakeLast(2).Select(u => (u.Sigla, u.Descrizione)));
        Assert.All(unita!.TakeLast(2), u => Assert.True(u.Attivo && !u.Sistema));
        Assert.Null(unita!.Single(u => u.Sigla == "sacco").Descrizione);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await d.OperatoreA().GetAsync(Url(d.AziendaA, "unita-misura", "modello"))).StatusCode);
    }

    // --- Mezzi ---

    [Fact]
    public async Task Mezzi_targa_ripetuta_e_costo_al_km_a_tre_decimali()
    {
        var d = await _f.CreaDueAziendeAsync();
        var a = await d.AdminA().LeggiAnteprimaAsync<DatiMezzo>(d.AziendaA, "mezzi", Crea(Mezzi,
        [
            ["Furgone", "ab 123 cd", "0,345"],
            ["Camion", "AB123CD", 0.5],
            ["Auto", null, 0.3456],
        ]));
        Assert.Equal(StatoElemento.Valido, a.Elementi[0].Stato);
        Assert.Equal("AB123CD", a.Elementi[0].Dati!.Targa);
        Assert.Equal(0.345m, a.Elementi[0].Dati!.CostoKm);
        Assert.Equal(["Riga 3: Ripetuto alla riga 2"], a.Elementi[1].Errori);
        Assert.Equal(StatoElemento.Errore, a.Elementi[2].Stato);
    }

    [Fact]
    public async Task Mezzo_creato_nel_frattempo_conferma_400_e_nulla_salvato()
    {
        var d = await _f.CreaDueAziendeAsync();
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiMezzo>(d.AziendaA, "mezzi",
            Crea(Mezzi, [["Furgone", "AB123CD", null], ["Pickup", "XY987ZW", null]]));
        Assert.Equal(2, a.Valide);

        // Un altro amministratore crea lo stesso mezzo dall'app.
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync($"/api/v1/aziende/{d.AziendaA}/admin/mezzi",
            new { nome = "Furgone bianco", targa = "ab123cd" })).StatusCode);

        var p = await Problema(await admin.ConfermaAsync(d.AziendaA, "mezzi", a.Validi()));
        Assert.True(p.GetProperty("errors").TryGetProperty("riga 2", out _));
        Assert.Equal(1, await _f.LeggiAsync(db => db.Mezzi.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaA)));
    }

    [Fact]
    public async Task Mezzi_creati_solo_nell_azienda_della_rotta()
    {
        var d = await _f.CreaDueAziendeAsync();
        // L'amministratore di A lo è anche di B.
        await _f.SeedAsync(async db =>
        {
            db.Dipendenti.Add(AppFactory.NuovoDipendente(d.AziendaB, d.EmailAdminA, RuoloDipendente.Amministratore));
            await db.SaveChangesAsync();
        });
        var admin = d.AdminA();
        var a = await admin.LeggiAnteprimaAsync<DatiMezzo>(d.AziendaA, "mezzi", Crea(Mezzi, [["Furgone", null, null]]));
        Assert.Equal(HttpStatusCode.OK, (await admin.ConfermaAsync(d.AziendaA, "mezzi", a.Validi())).StatusCode);

        Assert.Contains("Furgone", await admin.GetStringAsync($"/api/v1/aziende/{d.AziendaA}/admin/mezzi"));
        Assert.DoesNotContain("Furgone", await admin.GetStringAsync($"/api/v1/aziende/{d.AziendaB}/admin/mezzi"));
    }
}
