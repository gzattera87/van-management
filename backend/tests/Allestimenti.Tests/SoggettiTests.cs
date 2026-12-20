using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Api.Funzionalita.Importazioni;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Tests.Importazioni;
using static Allestimenti.Tests.Importazioni.FileExcelDiProva;

namespace Allestimenti.Tests;

[Collection("pg")]
public class SoggettiTests(PostgresFixture pg) : IAsyncLifetime
{
    private const string Iva = "12345678903";
    private const string AltraIva = "01234567897";

    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string Gestione(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/gestione/{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private static object Azienda(string denominazione, string? stato = "Cliente", bool fornitore = false,
        string? iva = null, string? telefono = null, string? paese = null) => new
    {
        forma = "Azienda", statoCliente = stato, fornitore, denominazione, partitaIva = iva, telefono, idPaese = paese,
    };

    private static object Potenziale(string nome, string cognome, string? telefono = null, string? prossimo = null) => new
    {
        forma = "Privato", statoCliente = "Potenziale", fornitore = false, nome, cognome, telefono,
        prossimoContatto = prossimo,
    };

    private static async Task<SoggettoDto> CreaAsync(HttpClient c, int azienda, object corpo)
    {
        var r = await c.PostAsJsonAsync(Gestione(azienda, "soggetti"), corpo);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await Leggi<SoggettoDto>(r);
    }

    private static async Task<List<string>> NomiAsync(HttpClient c, int azienda, string query)
        => [.. (await c.GetFromJsonAsync<PaginaDto<SoggettoDto>>(Gestione(azienda, "soggetti" + query), Json))!
            .Elementi.Select(x => x.NomeCompleto)];

    private static async Task<string> ErroriAsync(HttpResponseMessage r, HttpStatusCode atteso = HttpStatusCode.BadRequest)
    {
        Assert.Equal(atteso, r.StatusCode);
        return await r.Content.ReadAsStringAsync();
    }

    private static string Campi(string problema)
        => string.Join(',', JsonDocument.Parse(problema).RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name));

    [Fact]
    public async Task Cliente_e_fornitore_e_un_solo_soggetto_nei_due_elenchi()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var s = await CreaAsync(c, d.AziendaA, Azienda("Elettronica Nord srl", stato: null, fornitore: true));
        Assert.Empty(await NomiAsync(c, d.AziendaA, "?ruolo=cliente"));

        var r = await c.PostAsync(Gestione(d.AziendaA, $"soggetti/{s.Id}/diventa-cliente"), null);

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(["Elettronica Nord srl"], await NomiAsync(c, d.AziendaA, "?ruolo=cliente"));
        Assert.Equal(["Elettronica Nord srl"], await NomiAsync(c, d.AziendaA, "?ruolo=fornitore"));
        Assert.Equal(["Elettronica Nord srl"], await NomiAsync(c, d.AziendaA, ""));
    }

    [Fact]
    public async Task Senza_ruolo_o_senza_nome_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();

        var senzaRuolo = await c.PostAsJsonAsync(Gestione(d.AziendaA, "soggetti"), Azienda("Ditta", stato: null));
        var senzaNome = await c.PostAsJsonAsync(Gestione(d.AziendaA, "soggetti"), Azienda("  "));

        Assert.Equal("fornitore", Campi(await ErroriAsync(senzaRuolo)));
        Assert.Equal("denominazione", Campi(await ErroriAsync(senzaNome)));
    }

    [Fact]
    public async Task Potenziale_con_solo_telefono_poi_cliente_con_il_suo_diario()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var s = await CreaAsync(c, d.AziendaA, Potenziale("Marco", "Riva", "333 1234567"));
        Assert.Equal("Riva Marco", s.NomeCompleto);
        await c.PostAsJsonAsync(Gestione(d.AziendaA, $"soggetti/{s.Id}/note"), new { testo = "Vuole un letto a castello" });
        await c.PostAsJsonAsync(Gestione(d.AziendaA, $"soggetti/{s.Id}/contatti"), new { nome = "Anna", principale = true });

        var cliente = await Leggi<SoggettoDto>(
            await c.PostAsync(Gestione(d.AziendaA, $"soggetti/{s.Id}/diventa-cliente"), null));

        Assert.Equal((StatoCliente.Cliente, "333 1234567"), (cliente.StatoCliente, cliente.Telefono));
        Assert.Empty(await NomiAsync(c, d.AziendaA, "?ruolo=potenziale"));
        Assert.Equal(["Riva Marco"], await NomiAsync(c, d.AziendaA, "?ruolo=cliente"));
        var note = await c.GetFromJsonAsync<List<NotaDto>>(Gestione(d.AziendaA, $"soggetti/{s.Id}/note"), Json);
        Assert.Equal(("Vuole un letto a castello", "Nome Cognome"), (note!.Single().Testo, note!.Single().Autore));
        Assert.Single((await c.GetFromJsonAsync<List<ContattoDto>>(Gestione(d.AziendaA, $"soggetti/{s.Id}/contatti"), Json))!);
    }

    [Fact]
    public async Task Potenziale_senza_recapiti_400()
    {
        var d = await _f.CreaDueAziendeAsync();

        var r = await d.UfficioA().PostAsJsonAsync(Gestione(d.AziendaA, "soggetti"), Potenziale("Marco", "Riva"));

        Assert.Equal("telefono", Campi(await ErroriAsync(r)));
    }

    [Theory]
    [InlineData(Iva, true)]
    [InlineData("12345678901", false)]
    [InlineData("1234567890", false)]
    public void Controllo_della_partita_iva(string valore, bool valida)
        => Assert.Equal(valida, CodiciFiscali.PartitaIvaValida(valore));

    [Theory]
    [InlineData("RSSMRA80A01H501U", true)]
    [InlineData("rssmra80a01h501u", true)]
    [InlineData("RSSMRA80A01H501A", false)]
    [InlineData(Iva, true)]
    public void Controllo_del_codice_fiscale(string valore, bool valido)
        => Assert.Equal(valido, CodiciFiscali.CodiceFiscaleValido(valore));

    [Fact]
    public async Task Partita_iva_errata_estera_e_duplicata()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var url = Gestione(d.AziendaA, "soggetti");

        var errata = await c.PostAsJsonAsync(url, Azienda("Errata", iva: "12345678901"));
        Assert.Equal("partitaIva", Campi(await ErroriAsync(errata)));

        var estera = await CreaAsync(c, d.AziendaA, Azienda("Camping GmbH", iva: "de 123456789", paese: "de"));
        Assert.Equal(("DE123456789", "DE"), (estera.PartitaIva, estera.IdPaese));

        var primo = await CreaAsync(c, d.AziendaA, Azienda("Prima srl", iva: Iva));
        var doppia = await ErroriAsync(await c.PostAsJsonAsync(url, Azienda("Seconda srl", iva: Iva)), HttpStatusCode.Conflict);
        var problema = JsonDocument.Parse(doppia).RootElement;
        Assert.Contains("Prima srl", problema.GetProperty("title").GetString());
        Assert.Equal(primo.Id, problema.GetProperty("soggettoId").GetInt32());

        // In un'altra azienda la stessa partita IVA è libera.
        await CreaAsync(d.AdminB(), d.AziendaB, Azienda("Seconda srl", iva: Iva));
    }

    [Fact]
    public async Task Soggetti_simili_per_telefono_email_o_nome()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var s = await CreaAsync(c, d.AziendaA, Azienda("Elettronica Nord srl", telefono: "+39 045 1234567"));
        await CreaAsync(d.AdminB(), d.AziendaB, Azienda("Elettronica Nord srl", telefono: "045 1234567"));

        async Task<List<SoggettoSimileDto>> Simili(string query)
            => (await c.GetFromJsonAsync<List<SoggettoSimileDto>>(Gestione(d.AziendaA, "soggetti/simili?" + query), Json))!;

        Assert.Equal((s.Id, "telefono"), (await Simili("telefono=045%201234567")).Select(x => (x.Id, x.Motivi.Single())).Single());
        Assert.Equal("nome", (await Simili("nome=elettronica%20nord")).Single().Motivi.Single());
        Assert.Empty(await Simili("nome=Falegnameria%20Rossi&telefono=02%209999999"));
        Assert.Empty(await Simili($"telefono=045%201234567&escludi={s.Id}"));
    }

    [Fact]
    public async Task Da_ricontattare_dai_piu_in_ritardo_e_svuotando_la_data_si_esce()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var oggi = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome")).DateTime);
        string Giorni(int n) => oggi.AddDays(n).ToString("yyyy-MM-dd");
        var riva = await CreaAsync(c, d.AziendaA, Potenziale("Marco", "Riva", "333 1", Giorni(-3)));
        await CreaAsync(c, d.AziendaA, Potenziale("Luca", "Bianchi", "333 2", Giorni(0)));
        await CreaAsync(c, d.AziendaA, Potenziale("Sara", "Verdi", "333 3", Giorni(1)));
        await CreaAsync(d.AdminB(), d.AziendaB, Potenziale("Altra", "Azienda", "333 4", Giorni(-9)));

        async Task<List<DaRicontattareDto>> Elenco()
            => (await c.GetFromJsonAsync<List<DaRicontattareDto>>(Gestione(d.AziendaA, "soggetti/da-ricontattare"), Json))!;

        Assert.Equal([("Riva Marco", 3), ("Bianchi Luca", 0)], (await Elenco()).Select(x => (x.NomeCompleto, x.GiorniRitardo)));

        var r = await c.PutAsJsonAsync(Gestione(d.AziendaA, $"soggetti/{riva.Id}"), Potenziale("Marco", "Riva", "333 1"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(["Bianchi Luca"], (await Elenco()).Select(x => x.NomeCompleto));
    }

    [Fact]
    public async Task Eliminare_un_potenziale_cancella_anche_contatti_e_diario()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var s = await CreaAsync(c, d.AziendaA, Potenziale("Marco", "Riva", "333 1"));
        await c.PostAsJsonAsync(Gestione(d.AziendaA, $"soggetti/{s.Id}/note"), new { testo = "nota" });
        await c.PostAsJsonAsync(Gestione(d.AziendaA, $"soggetti/{s.Id}/contatti"), new { nome = "Anna" });

        var r = await c.DeleteAsync(Gestione(d.AziendaA, $"soggetti/{s.Id}"));

        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        Assert.False(await _f.LeggiAsync(db => db.Soggetti.IgnoreQueryFilters().AnyAsync(x => x.Id == s.Id)));
        Assert.False(await _f.LeggiAsync(db => db.NoteSoggetto.AnyAsync(x => x.SoggettoId == s.Id)));
        Assert.False(await _f.LeggiAsync(db => db.ContattiSoggetto.AnyAsync(x => x.SoggettoId == s.Id)));
    }

    [Fact]
    public async Task Un_solo_contatto_principale()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var s = await CreaAsync(c, d.AziendaA, Azienda("Ditta"));
        var url = Gestione(d.AziendaA, $"soggetti/{s.Id}/contatti");
        await c.PostAsJsonAsync(url, new { nome = "Anna", principale = true });
        await c.PostAsJsonAsync(url, new { nome = "Bruno", principale = true });

        var contatti = await c.GetFromJsonAsync<List<ContattoDto>>(url, Json);

        Assert.Equal([("Bruno", true), ("Anna", false)], contatti!.Select(x => (x.Nome, x.Principale)));
    }

    // --- Fornitori degli articoli ---

    private async Task<int> ArticoloAsync(HttpClient c, int azienda, string codice)
    {
        var r = await c.PostAsJsonAsync(Gestione(azienda, "articoli"), new
        {
            codice, descrizione = "Articolo " + codice, tipo = "Materiale",
            unitaMisuraId = await _f.UnitaIdAsync(azienda, "pz"), prezzoListino = 100m, costo = 60m,
        });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await Leggi<ArticoloDto>(r)).Id;
    }

    [Fact]
    public async Task Un_solo_fornitore_preferito_ricerca_per_codice_e_costo_invariato()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var articolo = await ArticoloAsync(c, d.AziendaA, "BAT");
        await ArticoloAsync(c, d.AziendaA, "ALTRO");
        var nord = await CreaAsync(c, d.AziendaA, Azienda("Nord", stato: null, fornitore: true));
        var sud = await CreaAsync(c, d.AziendaA, Azienda("Sud", stato: null, fornitore: true));
        string Url(int soggetto) => Gestione(d.AziendaA, $"articoli/{articolo}/fornitori/{soggetto}");

        await c.PutAsJsonAsync(Url(nord.Id), new { codiceFornitore = "NRD-77_X", prezzo = 55.5m, preferito = true });
        var r = await c.PutAsJsonAsync(Url(sud.Id), new { prezzo = 50m, giorniConsegna = 5, preferito = true });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var fornitori = await Leggi<List<FornitoreArticoloDto>>(r);
        Assert.Equal([("Sud", true), ("Nord", false)], fornitori.Select(x => (x.Fornitore, x.Preferito)));

        var trovati = await c.GetFromJsonAsync<PaginaDto<ArticoloDto>>(Gestione(d.AziendaA, "articoli?q=nrd-77_x"), Json);
        Assert.Equal((articolo, 60m), trovati!.Elementi.Select(x => (x.Id, x.Costo!.Value)).Single());
        var cerca = await c.GetFromJsonAsync<List<ArticoloDto>>(Gestione(d.AziendaA, "articoli/cerca?q=NRD"), Json);
        Assert.Equal(articolo, cerca!.Single().Id);

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync(Url(sud.Id))).StatusCode);
    }

    [Fact]
    public async Task Soggetto_non_fornitore_o_di_un_altra_azienda_400()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var articolo = await ArticoloAsync(c, d.AziendaA, "BAT");
        var cliente = await CreaAsync(c, d.AziendaA, Azienda("Solo cliente"));
        var altrui = await CreaAsync(d.AdminB(), d.AziendaB, Azienda("Di B", stato: null, fornitore: true));

        foreach (var id in new[] { cliente.Id, altrui.Id })
        {
            var r = await c.PutAsJsonAsync(Gestione(d.AziendaA, $"articoli/{articolo}/fornitori/{id}"), new { prezzo = 1m });
            Assert.Equal("soggettoId", Campi(await ErroriAsync(r)));
        }
    }

    // --- Isolamento e permessi ---

    [Fact]
    public async Task Soggetto_di_un_altra_azienda_404()
    {
        var d = await _f.CreaDueAziendeAsync();
        var s = await CreaAsync(d.AdminB(), d.AziendaB, Azienda("Di B"));
        var c = d.AdminA();
        string Url(string resto = "") => Gestione(d.AziendaA, $"soggetti/{s.Id}{resto}");

        Assert.All(new[]
        {
            await c.GetAsync(Url()),
            await c.PutAsJsonAsync(Url(), Azienda("Mia")),
            await c.DeleteAsync(Url()),
            await c.PostAsync(Url("/diventa-cliente"), null),
            await c.GetAsync(Url("/note")),
            await c.PostAsJsonAsync(Url("/note"), new { testo = "x" }),
            await c.GetAsync(Url("/contatti")),
            await c.PostAsJsonAsync(Url("/contatti"), new { nome = "x" }),
        }, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.False(await _f.LeggiAsync(db => db.NoteSoggetto.AnyAsync(x => x.SoggettoId == s.Id)));
        Assert.Empty(await NomiAsync(c, d.AziendaA, ""));
    }

    [Fact]
    public async Task Operatore_403()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.OperatoreA();

        foreach (var percorso in new[]
                 { "soggetti", "soggetti/1", "soggetti/1/note", "soggetti/da-ricontattare", "articoli/1/fornitori" })
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync(Gestione(d.AziendaA, percorso))).StatusCode);
    }

    // --- Importazione ---

    private static readonly string[] Colonne = ["Denominazione", "Nome", "Cognome", "Partita IVA", "Telefono"];

    [Fact]
    public async Task Importando_i_fornitori_un_cliente_esistente_riceve_il_ruolo()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        var cliente = await CreaAsync(c, d.AziendaA, Azienda("Elettronica Nord srl", iva: Iva, telefono: "045 1"));
        await CreaAsync(c, d.AziendaA, Azienda("Già fornitore", stato: null, fornitore: true));

        var a = await c.LeggiAnteprimaAsync<DatiSoggetto>(d.AziendaA, "fornitori", Crea(Colonne,
        [
            ["Elettronica Nord", null, null, Iva, "999"],
            ["già fornitore", null, null, null, null],
            ["Nuovo srl", null, null, AltraIva, null],
            ["Sbagliato srl", null, null, "12345678901", null],
        ]));

        Assert.Equal([StatoElemento.Valido, StatoElemento.GiaPresente, StatoElemento.Valido, StatoElemento.Errore],
            a.Elementi.Select(e => e.Stato));
        Assert.Contains("ruolo Fornitore", a.Elementi[0].Avviso);
        var r = await c.ConfermaAsync(d.AziendaA, "fornitori", a.Validi());
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);

        var tutti = await _f.LeggiAsync(db => db.Soggetti.IgnoreQueryFilters().Where(x => x.AziendaId == d.AziendaA)
            .OrderBy(x => x.Id).ToListAsync());
        Assert.Equal(["Elettronica Nord srl", "Già fornitore", "Nuovo srl"], tutti.Select(x => x.NomeCompleto));
        Assert.Equal((cliente.Id, true, StatoCliente.Cliente, "045 1"),
            (tutti[0].Id, tutti[0].Fornitore, tutti[0].StatoCliente, tutti[0].Telefono));
    }

    [Fact]
    public async Task Importando_i_clienti_privati_dal_nome_e_potenziale_che_diventa_cliente()
    {
        var d = await _f.CreaDueAziendeAsync();
        var c = d.UfficioA();
        await CreaAsync(c, d.AziendaA, Potenziale("Marco", "Riva", "333 1"));

        var a = await c.LeggiAnteprimaAsync<DatiSoggetto>(d.AziendaA, "clienti", Crea(Colonne,
            [[null, "Marco", "Riva", null, null], [null, "Anna", "Neri", null, "333 2"]]));
        Assert.Contains("diventa cliente", a.Elementi[0].Avviso);
        Assert.Equal(HttpStatusCode.OK, (await c.ConfermaAsync(d.AziendaA, "clienti", a.Validi())).StatusCode);

        Assert.Equal(["Neri Anna", "Riva Marco"], await NomiAsync(c, d.AziendaA, "?ruolo=cliente"));
        Assert.Equal(2, await _f.LeggiAsync(db => db.Soggetti.IgnoreQueryFilters().CountAsync(x => x.AziendaId == d.AziendaA)));
    }
}
