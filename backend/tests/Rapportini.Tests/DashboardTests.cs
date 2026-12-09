using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

/// <summary>Dashboard: coerenza con i riepiloghi mensili, €/ora, margine, ruoli e isolamento tra aziende.</summary>
[Collection("pg")]
public class DashboardTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static readonly DateOnly Ott15 = new(2025, 10, 15);
    private static readonly DateOnly Nov3 = new(2025, 11, 3);
    private static readonly DateOnly Nov12 = new(2025, 11, 12);
    private static readonly DateOnly Dic10 = new(2025, 12, 10);
    private static readonly DateOnly Nov2024 = new(2024, 11, 5);
    private const string Intervallo = "dal=2025-10&al=2025-12";

    private static readonly string[] Endpoint = ["andamento", "clienti", "attivita", "dipendenti", "trasferte", "attrezzature"];

    private static string Admin(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/admin/{percorso}";
    private static string Op(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/{percorso}";
    private static string Dash(int azienda, string voce, string query = Intervallo) => Admin(azienda, $"dashboard/{voce}?{query}");
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;
    private static async Task<T> Get<T>(HttpClient c, string url)
    {
        var r = await c.GetAsync(url);
        Assert.True(r.StatusCode == HttpStatusCode.OK, $"{url}: {(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        return await Leggi<T>(r);
    }

    private sealed record Az(int Id, HttpClient Admin, HttpClient Operatore, int AdminId, int OperatoreId,
        int Tosatura, int Decespugliatore, int Furgone, int Cliente, int Villa, int Bar, int BarInd);

    private async Task<(DueAziende D, Az A, Az B)> PreparaAsync()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CostoOrario, 32.00m)));
        return (d, await AnagraficheAsync(d.AziendaA, d.AdminA(), d.OperatoreA(), d.EmailAdminA, d.EmailOperatoreA),
            await AnagraficheAsync(d.AziendaB, d.AdminB(), d.OperatoreB(), d.EmailAdminB, d.EmailOperatoreB));
    }

    private async Task<Az> AnagraficheAsync(int azienda, HttpClient admin, HttpClient op, string emailAdmin, string emailOp)
    {
        async Task<JsonElement> Crea(string percorso, object corpo)
        {
            var r = await admin.PostAsJsonAsync(Admin(azienda, percorso), corpo);
            Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
            return await Leggi<JsonElement>(r);
        }
        var tosatura = (await Crea("tipi-attivita", new { nome = "Tosatura prato" })).GetProperty("id").GetInt32();
        var decespugliatore = (await Crea("attrezzature", new { nome = "Decespugliatore", tipoCosto = "Orario", costo = 5.00m })).GetProperty("id").GetInt32();
        var furgone = (await Crea("mezzi", new { nome = "Furgone Ducato", costoKm = 0.45m })).GetProperty("id").GetInt32();
        var cliente = (await Crea("clienti", new
        {
            tipo = "Privato", nome = "Giulia Verdi",
            indirizzi = new object[] { new { etichetta = "Villa", via = "Via Roma 12", cap = "20900", comune = "Monza", provincia = "MB" } },
        })).Deserialize<ClienteDto>(Json)!;
        var villa = cliente.Indirizzi[0].Id;
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Admin(azienda, $"indirizzi/{villa}/distanza"), new { distanzaKm = 12.4m })).StatusCode);
        var bar = (await Crea("clienti", new
        {
            tipo = "Azienda", nome = "Bar Centrale",
            indirizzi = new object[] { new { via = "Piazza Duomo 1", cap = "20900", comune = "Monza", provincia = "MB" } },
        })).Deserialize<ClienteDto>(Json)!;
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Admin(azienda, $"indirizzi/{bar.Indirizzi[0].Id}/distanza"), new { distanzaKm = 2m })).StatusCode);

        var ids = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == azienda)
            .ToDictionaryAsync(x => x.Email, x => x.Id));
        return new Az(azienda, admin, op, ids[emailAdmin], ids[emailOp], tosatura, decespugliatore, furgone,
            cliente.Id, villa, bar.Id, bar.Indirizzi[0].Id);
    }

    /// <summary>Intervento dell'operatore o, con <paramref name="dipendenteId"/>, registrato dall'amministratore.</summary>
    private static async Task Registra(Az a, DateOnly data, int? cliente = null, int? indirizzo = null, int minuti = 120,
        int? dipendenteId = null, decimal quantita = 2m)
    {
        var corpo = new
        {
            data = data.ToString("yyyy-MM-dd"),
            clienteId = cliente ?? a.Cliente,
            indirizzoClienteId = indirizzo ?? a.Villa,
            mezzoId = a.Furgone,
            dipendenteId,
            attivita = new object[] { new { tipoAttivitaId = a.Tosatura, minuti } },
            attrezzature = new object[] { new { attrezzaturaId = a.Decespugliatore, quantita } },
        };
        var r = dipendenteId is null
            ? await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"), corpo)
            : await a.Admin.PostAsJsonAsync(Admin(a.Id, "interventi"), corpo);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
    }

    private static async Task Chiudi(Az a, int anno, int mese)
    {
        Assert.Equal(HttpStatusCode.OK, (await a.Admin.PostAsJsonAsync(Admin(a.Id, $"periodi/{anno}/{mese}/avvia-verifica"), new { })).StatusCode);
        var r = await a.Admin.PostAsJsonAsync(Admin(a.Id, $"periodi/{anno}/{mese}/chiudi"), new { confermaAnomalie = true });
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
    }

    // --- 3.1 Coerenza con i riepiloghi mensili ---

    [Fact]
    public async Task Andamento_coincide_con_i_riepiloghi_mensili_chiusi_e_aperti()
    {
        var (_, a, _) = await PreparaAsync();
        // Bar a canone da ottobre: in ottobre solo il canone, a novembre canone + extra.
        var rc = await a.Admin.PostAsJsonAsync(Admin(a.Id, $"clienti/{a.Bar}/canoni"), new
        {
            importoMensile = 200m, dal = "2025-10-01", al = (string?)null, comprendeTrasferte = true,
            comprendeAttrezzature = false, attivitaIds = new[] { a.Tosatura },
        });
        Assert.True(rc.StatusCode == HttpStatusCode.Created, await rc.Content.ReadAsStringAsync());

        await Registra(a, Nov3);
        await Registra(a, Nov12, minuti: 90, dipendenteId: a.AdminId);
        await Registra(a, Nov12, a.Bar, a.BarInd, minuti: 60);
        await Registra(a, Dic10, minuti: 45);
        await Registra(a, Nov2024, minuti: 60);
        await Chiudi(a, 2025, 11);
        // Dopo la chiusura i totali salvati restano anche se il listino cambia.
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == a.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CostoOrario, 50m)));

        var andamento = await Get<List<AndamentoMeseDto>>(a.Admin, Dash(a.Id, "andamento"));
        Assert.Equal(["2025-10", "2025-11", "2025-12"], andamento.Select(m => m.Mese));
        Assert.Equal([true, false, true], andamento.Select(m => m.Provvisorio));
        Assert.Equal(200m, andamento[0].Imponibile);

        var mesi = new[] { (2025, 10), (2025, 11), (2025, 12) };
        for (var n = 0; n < mesi.Length; n++)
        {
            var (anno, mese) = mesi[n];
            var riepilogo = await Get<RiepilogoClientiDto>(a.Admin, Admin(a.Id, $"periodi/{anno}/{mese}/clienti"));
            Assert.Equal(riepilogo.Imponibile, andamento[n].Imponibile);
            Assert.Equal(riepilogo.Minuti, andamento[n].Minuti);
        }

        // Anno prima: novembre 2024 aperto, calcolato dagli interventi.
        var nov2024 = await Get<RiepilogoClientiDto>(a.Admin, Admin(a.Id, "periodi/2024/11/clienti"));
        Assert.True(nov2024.Imponibile > 0);
        Assert.Equal([0m, nov2024.Imponibile, 0m], andamento.Select(m => m.ImponibileAnnoPrima));

        // La classifica clienti somma gli stessi valori.
        var clienti = await Get<List<DashboardClienteDto>>(a.Admin, Dash(a.Id, "clienti"));
        Assert.Equal(andamento.Sum(m => m.Imponibile), clienti.Sum(c => c.Imponibile));
        Assert.Equal(andamento.Sum(m => m.Minuti), clienti.Sum(c => c.Minuti));
        Assert.Equal(clienti.OrderByDescending(c => c.Imponibile).Select(c => c.ClienteId), clienti.Select(c => c.ClienteId));
        foreach (var c in clienti)
            Assert.Equal(Math.Round(c.Imponibile * 60m / c.Minuti, 2, MidpointRounding.AwayFromZero), c.EuroOra);
    }

    [Fact]
    public void Euro_ora_e_imponibile_diviso_le_ore()
    {
        Assert.Equal(30.00m, DashboardService.EuroOra(1200.00m, 40 * 60));
        Assert.Null(DashboardService.EuroOra(200m, 0));
    }

    [Fact]
    public async Task Attivita_trasferte_e_attrezzature_aggregano_gli_interventi()
    {
        var (_, a, _) = await PreparaAsync();
        await Registra(a, Nov3, minuti: 120, quantita: 2m);
        await Registra(a, Dic10, minuti: 60, quantita: 1.5m);
        var interventi = await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().Where(i => i.AziendaId == a.Id).ToListAsync());

        var attivita = Assert.Single(await Get<List<DashboardAttivitaDto>>(a.Admin, Dash(a.Id, "attivita")));
        Assert.Equal((a.Tosatura, "Tosatura prato", 180), (attivita.TipoAttivitaId, attivita.Nome, attivita.Minuti));
        Assert.Equal(interventi.Sum(i => i.ImportoManodopera), attivita.Importo);

        var attrezzatura = Assert.Single(await Get<List<DashboardAttrezzaturaDto>>(a.Admin, Dash(a.Id, "attrezzature")));
        Assert.Equal((a.Decespugliatore, TipoCosto.Orario, 3.5m, 17.50m),
            (attrezzatura.AttrezzaturaId, attrezzatura.TipoCosto, attrezzatura.Quantita, attrezzatura.Importo));

        var trasferte = await Get<DashboardTrasferteDto>(a.Admin, Dash(a.Id, "trasferte"));
        Assert.Equal(interventi.Sum(i => i.KmTrasferta ?? 0), trasferte.Km);
        Assert.Equal(interventi.Sum(i => i.ImportoTrasferta), trasferte.Importo);
        Assert.Equal(Math.Round(trasferte.Importo / interventi.Sum(i => i.ImportoTotale) * 100m, 1, MidpointRounding.AwayFromZero),
            trasferte.IncidenzaPercentuale);

        // Intervallo senza dati: tutto a zero.
        Assert.Equal(new DashboardTrasferteDto(0, 0, 0), await Get<DashboardTrasferteDto>(a.Admin, Dash(a.Id, "trasferte", "dal=2020-01&al=2020-03")));
    }

    // --- 3.2 Margine ---

    [Fact]
    public async Task Margine_esclude_i_dipendenti_senza_costo_interno()
    {
        var (_, a, _) = await PreparaAsync();
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.Id == a.AdminId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CostoInternoOrario, 20.00m)));
        await Registra(a, Nov3, minuti: 180, dipendenteId: a.AdminId);
        await Registra(a, Nov12, minuti: 60);

        var dipendenti = await Get<List<DashboardDipendenteDto>>(a.Admin, Dash(a.Id, "dipendenti"));
        Assert.Equal([a.AdminId, a.OperatoreId], dipendenti.Select(d => d.DipendenteId));

        var admin = dipendenti[0];
        Assert.Equal((180, 96.00m, 60.00m, 36.00m), (admin.Minuti, admin.ImportoManodopera, admin.CostoInterno!.Value, admin.Margine!.Value));
        var op = dipendenti[1];
        Assert.Equal((60, 32.00m), (op.Minuti, op.ImportoManodopera));
        Assert.Null(op.CostoInterno);
        Assert.Null(op.Margine);

        // Quota di ore coperta dal calcolo: 180 su 240 = 75%.
        var coperti = dipendenti.Where(d => d.CostoInterno is not null).Sum(d => d.Minuti);
        Assert.Equal(75m, Math.Round(coperti * 100m / dipendenti.Sum(d => d.Minuti), 0));
    }

    // --- 3.3 Ruoli e parametri ---

    [Fact]
    public async Task Operatore_riceve_403_su_tutti_gli_endpoint()
    {
        var (d, a, _) = await PreparaAsync();
        foreach (var e in Endpoint)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await a.Operatore.GetAsync(Dash(a.Id, e))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await a.Admin.GetAsync(Dash(a.Id, e))).StatusCode);
            // Non membro dell'azienda: 404.
            Assert.Equal(HttpStatusCode.NotFound, (await d.AdminB().GetAsync(Dash(a.Id, e))).StatusCode);
        }
    }

    [Fact]
    public async Task Intervallo_predefinito_e_validazione()
    {
        var (_, a, _) = await PreparaAsync();
        var andamento = await Get<List<AndamentoMeseDto>>(a.Admin, Admin(a.Id, "dashboard/andamento"));
        Assert.Equal(12, andamento.Count);
        var oggi = ValidatoreIntervento.OggiIn(TimeProvider.System);
        Assert.Equal($"{oggi:yyyy-MM}", andamento[^1].Mese);
        Assert.True(andamento[^1].Provvisorio);

        foreach (var q in new[] { "dal=2025-13", "dal=abc", "dal=2025-12&al=2025-01", "dal=2020-01&al=2025-01" })
            Assert.Equal(HttpStatusCode.BadRequest, (await a.Admin.GetAsync(Dash(a.Id, "andamento", q))).StatusCode);
    }

    // --- 3.4 Isolamento ---

    [Fact]
    public async Task Indicatori_solo_dell_azienda_corrente()
    {
        var (_, a, b) = await PreparaAsync();
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == a.Id || x.AziendaId == b.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CostoInternoOrario, 20.00m)));
        await Registra(a, Nov3, minuti: 60);
        await Registra(b, Nov3, minuti: 240);
        await Registra(b, Nov12, b.Bar, b.BarInd, minuti: 120);
        await Chiudi(b, 2025, 11);

        var interventiA = await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().Where(i => i.AziendaId == a.Id).ToListAsync());

        var andamento = await Get<List<AndamentoMeseDto>>(a.Admin, Dash(a.Id, "andamento"));
        Assert.Equal(60, andamento.Sum(m => m.Minuti));
        Assert.Equal(interventiA.Sum(i => i.ImportoTotale), andamento.Sum(m => m.Imponibile));
        Assert.True(andamento.Single(m => m.Mese == "2025-11").Provvisorio);

        Assert.Equal([a.Cliente], (await Get<List<DashboardClienteDto>>(a.Admin, Dash(a.Id, "clienti"))).Select(c => c.ClienteId));
        Assert.Equal([a.Tosatura], (await Get<List<DashboardAttivitaDto>>(a.Admin, Dash(a.Id, "attivita"))).Select(x => x.TipoAttivitaId));
        Assert.Equal([a.OperatoreId], (await Get<List<DashboardDipendenteDto>>(a.Admin, Dash(a.Id, "dipendenti"))).Select(x => x.DipendenteId));
        Assert.Equal([a.Decespugliatore], (await Get<List<DashboardAttrezzaturaDto>>(a.Admin, Dash(a.Id, "attrezzature"))).Select(x => x.AttrezzaturaId));
        Assert.Equal(interventiA.Sum(i => i.KmTrasferta ?? 0), (await Get<DashboardTrasferteDto>(a.Admin, Dash(a.Id, "trasferte"))).Km);

        // B vede i propri dati (mese chiuso, non provvisorio).
        var andamentoB = await Get<List<AndamentoMeseDto>>(b.Admin, Dash(b.Id, "andamento"));
        Assert.Equal(360, andamentoB.Sum(m => m.Minuti));
        Assert.False(andamentoB.Single(m => m.Mese == "2025-11").Provvisorio);
    }
}
