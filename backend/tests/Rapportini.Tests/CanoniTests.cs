using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

/// <summary>Canoni dei clienti: contratti, applicazione nel mese, mesi senza interventi, PDF senza valore compreso, isolamento.</summary>
[Collection("pg")]
public class CanoniTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private const int Anno = 2025;
    private const int Mese = 11;
    private static readonly DateOnly Lun3 = new(2025, 11, 3);
    private static readonly DateOnly Mer5 = new(2025, 11, 5);

    private static string Admin(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/admin/{percorso}";
    private static string Periodo(int azienda, string resto = "", int anno = Anno, int mese = Mese)
        => Admin(azienda, $"periodi/{anno}/{mese}{resto}");
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private sealed record Az(int Id, HttpClient Admin, HttpClient Operatore, int AdminId, int Tosatura, int Potatura, int Decespugliatore,
        int Furgone, int Condominio, int CondominioInd);

    private async Task<(DueAziende D, Az A, Az B)> PreparaAsync()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CostoOrario, 32.00m)));
        return (d, await CreaAsync(d.AziendaA, d.AdminA(), d.OperatoreA(), d.EmailAdminA),
            await CreaAsync(d.AziendaB, d.AdminB(), d.OperatoreB(), d.EmailAdminB));
    }

    private async Task<Az> CreaAsync(int azienda, HttpClient admin, HttpClient op, string emailAdmin)
    {
        async Task<JsonElement> Crea(string percorso, object corpo)
        {
            var r = await admin.PostAsJsonAsync(Admin(azienda, percorso), corpo);
            Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
            return await Leggi<JsonElement>(r);
        }
        var tosatura = (await Crea("tipi-attivita", new { nome = "Tosatura prato" })).GetProperty("id").GetInt32();
        var potatura = (await Crea("tipi-attivita", new { nome = "Potatura alberi" })).GetProperty("id").GetInt32();
        var decespugliatore = (await Crea("attrezzature", new { nome = "Decespugliatore", tipoCosto = "Orario", costo = 5.00m })).GetProperty("id").GetInt32();
        var furgone = (await Crea("mezzi", new { nome = "Furgone Ducato", costoKm = 0.45m })).GetProperty("id").GetInt32();
        var cond = (await Crea("clienti", new
        {
            tipo = "Condominio", nome = "Condominio Le Rose",
            indirizzi = new object[] { new { via = "Via dei Fiori 3", cap = "20900", comune = "Monza", provincia = "MB" } },
        })).Deserialize<ClienteDto>(Json)!;
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Admin(azienda, $"indirizzi/{cond.Indirizzi[0].Id}/distanza"), new { distanzaKm = 8m })).StatusCode);
        var ids = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == azienda).ToDictionaryAsync(x => x.Email, x => x.Id));
        return new Az(azienda, admin, op, ids[emailAdmin], tosatura, potatura, decespugliatore, furgone, cond.Id, cond.Indirizzi[0].Id);
    }

    private static async Task<int> Registra(Az a, DateOnly data, int minutiTosatura, int minutiPotatura, bool attrezzatura = false, bool mezzo = false)
    {
        var righe = new List<object>();
        if (minutiTosatura > 0) righe.Add(new { tipoAttivitaId = a.Tosatura, minuti = minutiTosatura });
        if (minutiPotatura > 0) righe.Add(new { tipoAttivitaId = a.Potatura, minuti = minutiPotatura });
        var r = await a.Admin.PostAsJsonAsync(Admin(a.Id, "interventi"), new
        {
            data = data.ToString("yyyy-MM-dd"), clienteId = a.Condominio, indirizzoClienteId = a.CondominioInd,
            mezzoId = mezzo ? a.Furgone : (int?)null, dipendenteId = a.AdminId, attivita = righe,
            attrezzature = attrezzatura ? new object[] { new { attrezzaturaId = a.Decespugliatore, quantita = 2m } } : [],
        });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return (await Leggi<JsonElement>(r)).GetProperty("id").GetInt32();
    }

    private static object Contratto(Az a, decimal importo = 350m, string dal = "2025-01-01", string? al = null, bool trasferte = true,
        bool attrezzature = false, int[]? attivita = null) => new
    {
        importoMensile = importo, dal, al, comprendeTrasferte = trasferte, comprendeAttrezzature = attrezzature,
        attivitaIds = attivita ?? [a.Tosatura],
    };

    private static Task<HttpResponseMessage> CreaContratto(Az a, object corpo, int? cliente = null)
        => a.Admin.PostAsJsonAsync(Admin(a.Id, $"clienti/{cliente ?? a.Condominio}/canoni"), corpo);

    private static async Task<ContrattoCanoneDto> ContrattoOk(Az a, object corpo)
    {
        var r = await CreaContratto(a, corpo);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<ContrattoCanoneDto>(r);
    }

    private static async Task<ReportCliente> Report(Az a, int anno = Anno, int mese = Mese)
        => (await a.Admin.GetFromJsonAsync<ReportCliente>(Periodo(a.Id, $"/clienti/{a.Condominio}", anno, mese), Json))!;

    private static async Task<RiepilogoClientiDto> Riepilogo(Az a, int anno = Anno, int mese = Mese)
        => (await a.Admin.GetFromJsonAsync<RiepilogoClientiDto>(Periodo(a.Id, "/clienti", anno, mese), Json))!;

    private static Task<HttpResponseMessage> Post(Az a, string url, object? corpo = null) => a.Admin.PostAsJsonAsync(url, corpo ?? new { });

    private static async Task Chiudi(Az a, int anno = Anno, int mese = Mese)
    {
        Assert.Equal(HttpStatusCode.OK, (await Post(a, Periodo(a.Id, "/avvia-verifica", anno, mese))).StatusCode);
        var r = await Post(a, Periodo(a.Id, "/chiudi", anno, mese), new { confermaAnomalie = true });
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
    }

    // --- 3.1 Sovrapposizione ---

    [Fact]
    public async Task Contratto_salvato_e_sovrapposizione_409()
    {
        var (d, a, _) = await PreparaAsync();
        var c = await ContrattoOk(a, Contratto(a, attivita: [a.Tosatura]));
        Assert.Equal(350m, c.ImportoMensile);
        Assert.Equal(new DateOnly(2025, 1, 1), c.Dal);
        Assert.Null(c.Al);
        Assert.Equal("Tosatura prato", Assert.Single(c.Attivita).Nome);

        // Senza fine: qualunque periodo successivo si sovrappone.
        var r = await CreaContratto(a, Contratto(a, 400m, "2025-06-01"));
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await CreaContratto(a, Contratto(a, 400m, "2024-10-01", "2025-01-31"))).StatusCode);

        // Chiuso il primo a fine febbraio, il secondo da marzo è possibile, ma non da febbraio.
        Assert.Equal(HttpStatusCode.OK, (await a.Admin.PutAsJsonAsync(Admin(a.Id, $"canoni/{c.Id}"), Contratto(a, 350m, "2025-01-01", "2025-02-28"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await CreaContratto(a, Contratto(a, 400m, "2025-02-01"))).StatusCode);
        var secondo = await ContrattoOk(a, Contratto(a, 400m, "2025-03-01"));
        // Prolungare il primo oltre l'inizio del secondo → 409.
        Assert.Equal(HttpStatusCode.Conflict, (await a.Admin.PutAsJsonAsync(Admin(a.Id, $"canoni/{c.Id}"), Contratto(a, 350m, "2025-01-01", "2025-03-31"))).StatusCode);
        // Modificare un contratto senza toccare il periodo non è una sovrapposizione con sé stesso.
        Assert.Equal(HttpStatusCode.OK, (await a.Admin.PutAsJsonAsync(Admin(a.Id, $"canoni/{secondo.Id}"), Contratto(a, 420m, "2025-03-01"))).StatusCode);

        var elenco = (await a.Admin.GetFromJsonAsync<List<ContrattoCanoneDto>>(Admin(a.Id, $"clienti/{a.Condominio}/canoni"), Json))!;
        Assert.Equal([secondo.Id, c.Id], elenco.Select(x => x.Id));
        Assert.Equal(420m, elenco[0].ImportoMensile);

        // Il vincolo è anche nel database (richieste concorrenti).
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => _f.SeedAsync(async db =>
        {
            db.ContrattiCanone.Add(new ContrattoCanone { AziendaId = a.Id, ClienteId = a.Condominio, ImportoMensile = 100, Dal = new(2025, 3, 1) });
            await db.SaveChangesAsync();
        }));
        Assert.Contains("EX_ContrattiCanone_Periodo", ex.InnerException!.Message);
    }

    [Fact]
    public async Task Validazione_ruoli_e_attivita_di_un_altra_azienda()
    {
        var (d, a, b) = await PreparaAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await CreaContratto(a, Contratto(a, 0m))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreaContratto(a, Contratto(a, dal: "2025-01-15"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreaContratto(a, Contratto(a, al: "2025-06-15"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreaContratto(a, Contratto(a, dal: "2025-06-01", al: "2025-05-31"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreaContratto(a, Contratto(a, attivita: [a.Tosatura, a.Tosatura]))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CreaContratto(a, Contratto(a), cliente: 999999)).StatusCode);

        // Attività di un'altra azienda.
        var r = await CreaContratto(a, Contratto(a, attivita: [b.Tosatura]));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("attivitaIds", await r.Content.ReadAsStringAsync());

        // Operatore.
        var op = d.OperatoreA();
        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync(Admin(a.Id, $"clienti/{a.Condominio}/canoni"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PostAsJsonAsync(Admin(a.Id, $"clienti/{a.Condominio}/canoni"), Contratto(a))).StatusCode);
        var c = await ContrattoOk(a, Contratto(a));
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PutAsJsonAsync(Admin(a.Id, $"canoni/{c.Id}"), Contratto(a))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.DeleteAsync(Admin(a.Id, $"canoni/{c.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PutAsJsonAsync(Periodo(a.Id, $"/clienti/{a.Condominio}/canone"), new { importo = 100m })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await a.Admin.DeleteAsync(Admin(a.Id, $"canoni/{c.Id}"))).StatusCode);
        Assert.Empty((await a.Admin.GetFromJsonAsync<List<ContrattoCanoneDto>>(Admin(a.Id, $"clienti/{a.Condominio}/canoni"), Json))!);
    }

    // --- 3.2 Calcolo dell'imponibile ---

    [Fact]
    public async Task Imponibile_con_attivita_comprese_ed_extra()
    {
        var (_, a, _) = await PreparaAsync();
        await ContrattoOk(a, Contratto(a));  // 350 €/mese, Tosatura compresa, trasferte comprese, attrezzature no
        // 12 h di Tosatura (compresa) e 4 h di Potatura alberi (non compresa, 32 €/h), senza attrezzature né mezzo.
        await Registra(a, Lun3, 360, 120);
        await Registra(a, Mer5, 360, 120);

        var r = await Report(a);
        Assert.NotNull(r.Canone);
        Assert.Equal(350m, r.Canone.Importo);
        Assert.Equal(128m, r.Canone.Extra);
        Assert.Equal(384m, r.Canone.ValoreConsuntivoCompreso);
        Assert.Equal(478m, r.Imponibile);
        Assert.Equal(128m, r.Manodopera);
        Assert.Equal(960, r.Minuti);
        Assert.Equal(105.16m, r.Iva);
        Assert.All(r.Indirizzi.SelectMany(s => s.Interventi).SelectMany(i => i.Attivita), x => Assert.Equal(x.Attivita == "Tosatura prato", x.Compresa));

        var riga = Assert.Single((await Riepilogo(a)).Clienti);
        Assert.Equal(478m, riga.Imponibile);
        Assert.Equal(350m, riga.Canone);
        Assert.Equal(128m, riga.Extra);
        Assert.Equal(384m, riga.ValoreConsuntivoCompreso);
    }

    [Fact]
    public async Task Flag_trasferte_e_attrezzature_decidono_cosa_e_extra()
    {
        var (_, a, _) = await PreparaAsync();
        var c = await ContrattoOk(a, Contratto(a, trasferte: true, attrezzature: false));
        // Tosatura 4 h (compresa, 128), Potatura 2 h (extra, 64), decespugliatore 2 h (10), trasferta.
        await Registra(a, Lun3, 240, 120, attrezzatura: true, mezzo: true);
        var (attrezzature, trasferta) = await _f.LeggiAsync(async db =>
        {
            var i = await db.Interventi.IgnoreQueryFilters().SingleAsync(x => x.AziendaId == a.Id);
            return (i.ImportoAttrezzature, i.ImportoTrasferta);
        });
        Assert.Equal(10m, attrezzature);
        Assert.True(trasferta > 0);

        async Task<ReportCliente> Con(bool t, bool at)
        {
            var r = await a.Admin.PutAsJsonAsync(Admin(a.Id, $"canoni/{c.Id}"), Contratto(a, trasferte: t, attrezzature: at));
            Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
            return await Report(a);
        }

        var x = await Con(t: true, at: false);
        Assert.Equal(350m + 64m + attrezzature, x.Imponibile);
        Assert.Equal(64m, x.Manodopera);
        Assert.Equal(attrezzature, x.Attrezzature);
        Assert.Equal(0m, x.Trasferte);
        Assert.Equal(128m + trasferta, x.Canone!.ValoreConsuntivoCompreso);
        var i = x.Indirizzi.Single().Interventi.Single();
        Assert.True(i.Trasferta!.Compresa);
        Assert.False(i.Attrezzature.Single().Compreso);

        x = await Con(t: false, at: true);
        Assert.Equal(350m + 64m + trasferta, x.Imponibile);
        Assert.Equal(0m, x.Attrezzature);
        Assert.Equal(trasferta, x.Trasferte);
        Assert.Equal(128m + attrezzature, x.Canone!.ValoreConsuntivoCompreso);

        x = await Con(t: true, at: true);
        Assert.Equal(350m + 64m, x.Imponibile);
        Assert.Equal(128m + attrezzature + trasferta, x.Canone!.ValoreConsuntivoCompreso);

        x = await Con(t: false, at: false);
        Assert.Equal(350m + 64m + attrezzature + trasferta, x.Imponibile);
        Assert.Equal(128m, x.Canone!.ValoreConsuntivoCompreso);
    }

    [Fact]
    public async Task Cliente_senza_canone_resta_a_consuntivo()
    {
        var (_, a, _) = await PreparaAsync();
        await Registra(a, Lun3, 240, 0);
        var r = await Report(a);
        Assert.Null(r.Canone);
        Assert.Equal(128m, r.Imponibile);
        Assert.Null(Assert.Single((await Riepilogo(a)).Clienti).Canone);
        // Un contratto che non copre il mese non conta.
        await ContrattoOk(a, Contratto(a, dal: "2025-12-01"));
        Assert.Null((await Report(a)).Canone);
    }

    // --- Modifica del canone del mese e chiusura ---

    [Fact]
    public async Task Canone_del_mese_modificabile_fino_alla_chiusura_poi_congelato()
    {
        var (_, a, _) = await PreparaAsync();
        var c = await ContrattoOk(a, Contratto(a));
        await Registra(a, Lun3, 240, 120);
        var url = Periodo(a.Id, $"/clienti/{a.Condominio}/canone");

        // Rateo: il contratto parte a metà mese.
        var r = await a.Admin.PutAsJsonAsync(url, new { importo = 175m });
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        var rep = await Leggi<ReportCliente>(r);
        Assert.Equal(175m, rep.Canone!.Importo);
        Assert.True(rep.Canone.Modificato);
        Assert.Equal(175m + 64m, rep.Imponibile);
        Assert.Equal(239m, Assert.Single((await Riepilogo(a)).Clienti).Imponibile);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.Admin.PutAsJsonAsync(url, new { importo = -1m })).StatusCode);
        // Un altro mese resta intero.
        Assert.Equal(350m, (await Report(a, mese: 12)).Canone!.Importo);

        // Importo null: torna a quello del contratto.
        rep = await Leggi<ReportCliente>(await a.Admin.PutAsJsonAsync(url, new { importo = (decimal?)null }));
        Assert.Equal(350m, rep.Canone!.Importo);
        Assert.False(rep.Canone.Modificato);
        await a.Admin.PutAsJsonAsync(url, new { importo = 175m });

        // Chiusura: i totali salvati includono canone, extra e valore compreso; la modifica resta.
        await Chiudi(a);
        var salvata = await _f.LeggiAsync(db => db.ReportClientiMese.IgnoreQueryFilters().SingleAsync(x => x.AziendaId == a.Id));
        Assert.Equal(c.Id, salvata.ContrattoCanoneId);
        Assert.Equal(175m, salvata.ImportoCanone);
        Assert.Equal(64m, salvata.ImportoExtra);
        Assert.Equal(128m, salvata.ValoreConsuntivoCompreso);
        Assert.Equal(239m, salvata.Imponibile);
        Assert.True(salvata.CanoneModificato);
        var chiuso = Assert.Single((await Riepilogo(a)).Clienti);
        Assert.Equal((175m, 64m, 128m), (chiuso.Canone, chiuso.Extra, chiuso.ValoreConsuntivoCompreso));

        // Mese chiuso: canone non modificabile; il contratto non cambia il passato.
        Assert.Equal(HttpStatusCode.Conflict, (await a.Admin.PutAsJsonAsync(url, new { importo = 200m })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await a.Admin.PutAsJsonAsync(Admin(a.Id, $"canoni/{c.Id}"), Contratto(a, 500m))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await a.Admin.PutAsJsonAsync(Admin(a.Id, $"canoni/{c.Id}"), Contratto(a, attivita: [a.Tosatura, a.Potatura]))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await a.Admin.PutAsJsonAsync(Admin(a.Id, $"canoni/{c.Id}"), Contratto(a, al: "2025-10-31"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await a.Admin.DeleteAsync(Admin(a.Id, $"canoni/{c.Id}"))).StatusCode);
        // Si può invece indicare una data di fine dal mese chiuso in poi.
        Assert.Equal(HttpStatusCode.OK, (await a.Admin.PutAsJsonAsync(Admin(a.Id, $"canoni/{c.Id}"), Contratto(a, al: "2025-11-30"))).StatusCode);
        Assert.Equal(239m, (await Report(a)).Imponibile);
    }

    [Fact]
    public async Task Modifica_del_canone_senza_contratto_attivo_o_su_cliente_inesistente()
    {
        var (_, a, _) = await PreparaAsync();
        await Registra(a, Lun3, 240, 0);
        Assert.Equal(HttpStatusCode.Conflict, (await a.Admin.PutAsJsonAsync(Periodo(a.Id, $"/clienti/{a.Condominio}/canone"), new { importo = 100m })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Admin.PutAsJsonAsync(Periodo(a.Id, "/clienti/999999/canone"), new { importo = 100m })).StatusCode);
    }

    [Fact]
    public async Task Eliminare_il_contratto_azzera_le_modifiche_del_canone_dei_mesi_non_chiusi()
    {
        var (_, a, _) = await PreparaAsync();
        var c = await ContrattoOk(a, Contratto(a));
        await Registra(a, Lun3, 240, 0);
        await a.Admin.PutAsJsonAsync(Periodo(a.Id, $"/clienti/{a.Condominio}/canone"), new { importo = 100m });
        Assert.Equal(HttpStatusCode.NoContent, (await a.Admin.DeleteAsync(Admin(a.Id, $"canoni/{c.Id}"))).StatusCode);
        var r = await Report(a);
        Assert.Null(r.Canone);
        Assert.Equal(128m, r.Imponibile);
        // Il cliente a consuntivo chiude normalmente: nessun residuo del canone.
        await Chiudi(a);
        var salvata = await _f.LeggiAsync(db => db.ReportClientiMese.IgnoreQueryFilters().SingleAsync(x => x.AziendaId == a.Id));
        Assert.Null(salvata.ContrattoCanoneId);
        Assert.Equal(0m, salvata.ImportoCanone);
        Assert.False(salvata.CanoneModificato);
    }

    // --- 3.3 Mese senza interventi ---

    [Fact]
    public async Task Mese_senza_interventi_con_canone_attivo()
    {
        var (_, a, _) = await PreparaAsync();
        await ContrattoOk(a, Contratto(a, dal: "2025-01-01", al: "2025-12-31"));

        // Gennaio: nessun intervento, ma il canone è dovuto.
        var riepilogo = await Riepilogo(a, 2025, 1);
        var riga = Assert.Single(riepilogo.Clienti);
        Assert.Equal("Condominio Le Rose", riga.Nome);
        Assert.Equal(350m, riga.Imponibile);
        Assert.Equal(0, riga.Minuti);
        Assert.Equal(350m, riepilogo.Imponibile);
        Assert.Equal(77m, riga.Iva);
        var rep = await Report(a, 2025, 1);
        Assert.Equal(350m, rep.Imponibile);
        Assert.Empty(rep.Indirizzi);
        // Fuori dal contratto (gennaio 2026) il cliente non compare.
        Assert.Empty((await Riepilogo(a, 2026, 1)).Clienti);

        // Il canone si addebita anche alla chiusura; poi il cliente si può fatturare.
        await Chiudi(a, 2025, 1);
        var salvata = await _f.LeggiAsync(db => db.ReportClientiMese.IgnoreQueryFilters().SingleAsync(x => x.AziendaId == a.Id));
        Assert.Equal((350m, 0m, 350m, 427m), (salvata.ImportoCanone, salvata.ImportoExtra, salvata.Imponibile, salvata.Totale));
        Assert.Equal(0m, salvata.ValoreConsuntivoCompreso);
        var chiuso = Assert.Single((await Riepilogo(a, 2025, 1)).Clienti);
        Assert.Equal(350m, chiuso.Imponibile);
        Assert.Equal(StatoFatturazione.DaFatturare, chiuso.Fatturazione.Stato);
        Assert.Equal(HttpStatusCode.OK, (await a.Admin.PutAsJsonAsync(Periodo(a.Id, $"/clienti/{a.Condominio}/fatturazione", 2025, 1),
            new { stato = "Fatturato", numeroFattura = "1/2025", dataFattura = "2025-02-03" })).StatusCode);
        // Il PDF del mese senza interventi si genera.
        var pdf = await a.Admin.GetAsync(Periodo(a.Id, $"/clienti/{a.Condominio}/pdf", 2025, 1));
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
    }

    [Fact]
    public async Task Cliente_disattivato_senza_interventi_non_e_a_canone_nel_mese()
    {
        var (_, a, _) = await PreparaAsync();
        await ContrattoOk(a, Contratto(a));
        Assert.Single((await Riepilogo(a)).Clienti);
        await _f.SeedAsync(db => db.Clienti.IgnoreQueryFilters().Where(x => x.Id == a.Condominio).ExecuteUpdateAsync(s => s.SetProperty(x => x.Attivo, false)));
        Assert.Empty((await Riepilogo(a)).Clienti);
    }

    // --- 3.4 PDF senza il valore a consuntivo ---

    private static ReportCliente ModelloReport(decimal tariffa, decimal importoCompreso, decimal valoreCompreso, decimal canone = 350m) => new(
        new DatiAziendaReport("Verde Srl", "01234567890", "Via Roma 1, 20900 Monza (MB)"),
        new DatiClienteReport(1, "Condominio Le Rose", TipoCliente.Condominio, null, null, null, null, null),
        2025, 11, StatoPeriodo.Chiuso, false,
        [new SezioneIndirizzoReport(1, null, "Via dei Fiori 3, 20900 Monza (MB)",
            [new InterventoReport(1, new DateOnly(2025, 11, 3), 1, "Mario Rossi",
                [new RigaReport("Tosatura prato", null, 360, tariffa, importoCompreso, true), new RigaReport("Potatura alberi", null, 120, 32m, 64m)],
                [new UtilizzoReport("Decespugliatore", 2m, "h", tariffa, importoCompreso, true)],
                new TrasfertaReport("Furgone", 16m, 0.45m, importoCompreso, true), 480, 999m)], 480, 999m)],
        [new RiepilogoVoceReport("Tosatura prato", 360, importoCompreso, true), new RiepilogoVoceReport("Potatura alberi", 120, 64m)],
        [new RiepilogoVoceReport("Mario Rossi", 480, importoCompreso)], 480, 64m, 0m, 0m, canone + 64m, 22m, 91m, canone + 155m,
        new FatturazioneDto(StatoFatturazione.DaFatturare, null, null, null, null, false),
        new CanoneReport(1, new DateOnly(2025, 1, 1), null, canone, false, 64m, valoreCompreso, true, true, ["Tosatura prato"]));

    [Fact]
    public void Pdf_non_dipende_da_importi_e_valore_di_quanto_compreso()
    {
        // Si varia tutto ciò che è "compreso" (valore a consuntivo, tariffe e importi delle voci comprese): il PDF reso resta
        // identico. Come controllo, il canone o gli extra cambiano il PDF.
        foreach (var (formato, tariffe) in new[] { (FormatoPdf.Dettagliato, false), (FormatoPdf.Dettagliato, true), (FormatoPdf.Sintetico, false) })
        {
            var base1 = Pagine(ModelloReport(32m, 384m, 421.17m), formato, tariffe);
            var base2 = Pagine(ModelloReport(77m, 9876.54m, 31337.31m), formato, tariffe);
            Assert.Equal(base1.Count, base2.Count);
            for (var n = 0; n < base1.Count; n++) Assert.True(base1[n].SequenceEqual(base2[n]), $"{formato} tariffe={tariffe} pagina {n + 1}");

            var altroCanone = Pagine(ModelloReport(32m, 384m, 421.17m, canone: 410m), formato, tariffe);
            Assert.False(base1.Count == altroCanone.Count && base1.Zip(altroCanone).All(p => p.First.SequenceEqual(p.Second)));
        }
    }

    private static List<byte[]> Pagine(ReportCliente r, FormatoPdf formato, bool nascondiTariffe)
        => ReportPdf.Documento(r, formato, nascondiTariffe).GenerateImages().ToList();

    [Fact]
    public async Task Pdf_ed_excel_del_cliente_a_canone()
    {
        var (_, a, _) = await PreparaAsync();
        await ContrattoOk(a, Contratto(a));
        await Registra(a, Lun3, 360, 120);
        await Registra(a, Mer5, 360, 120);

        foreach (var url in new[] { "/pdf", "/pdf?formato=dettagliato&nascondiTariffe=true", "/pdf?formato=sintetico" })
        {
            var r = await a.Admin.GetAsync(Periodo(a.Id, $"/clienti/{a.Condominio}{url}"));
            Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
            var bytes = await r.Content.ReadAsByteArrayAsync();
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        }

        var x = await a.Admin.GetAsync(Periodo(a.Id, "/excel"));
        Assert.Equal(HttpStatusCode.OK, x.StatusCode);
        using var wb = new XLWorkbook(await x.Content.ReadAsStreamAsync());
        var riepilogo = wb.Worksheet("Riepilogo");
        Assert.Equal("Canone", riepilogo.Cell(1, 18).GetString());
        Assert.Equal(478m, riepilogo.Cell(2, 11).GetValue<decimal>());
        Assert.Equal(350m, riepilogo.Cell(2, 18).GetValue<decimal>());
        Assert.Equal(128m, riepilogo.Cell(2, 19).GetValue<decimal>());
        Assert.Equal(384m, riepilogo.Cell(2, 20).GetValue<decimal>());   // l'Excel è dell'amministratore: il valore compreso c'è
        var dettaglio = wb.Worksheet("Dettaglio");
        Assert.Equal("Compresa nel canone", dettaglio.Cell(1, 11).GetString());
        var voci = dettaglio.RowsUsed().Skip(1).Select(row => (row.Cell(6).GetString(), row.Cell(11).GetString())).ToList();
        Assert.Contains(("Tosatura prato", "Sì"), voci);
        Assert.Contains(("Potatura alberi", "No"), voci);
    }

    // --- 3.5 Isolamento tra aziende ---

    [Fact]
    public async Task Contratti_e_attivita_comprese_limitati_all_azienda_corrente()
    {
        var (_, a, b) = await PreparaAsync();
        var c = await ContrattoOk(a, Contratto(a));
        await Registra(a, Lun3, 240, 120);

        // L'amministratore B non vede né tocca i contratti di A, nemmeno per Id.
        Assert.Equal(HttpStatusCode.NotFound, (await b.Admin.GetAsync(Admin(b.Id, $"clienti/{a.Condominio}/canoni"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Admin.PostAsJsonAsync(Admin(b.Id, $"clienti/{a.Condominio}/canoni"), Contratto(b))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Admin.PutAsJsonAsync(Admin(b.Id, $"canoni/{c.Id}"), Contratto(b))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Admin.DeleteAsync(Admin(b.Id, $"canoni/{c.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Admin.PutAsJsonAsync(Periodo(b.Id, $"/clienti/{a.Condominio}/canone"), new { importo = 1m })).StatusCode);
        // Nessuna delle rotte di A è raggiungibile da B.
        Assert.Equal(HttpStatusCode.NotFound, (await b.Admin.GetAsync(Admin(a.Id, $"clienti/{a.Condominio}/canoni"))).StatusCode);

        // Il contratto di A è intatto e B non ha nulla nel proprio riepilogo.
        Assert.Equal(350m, (await Report(a)).Canone!.Importo);
        Assert.Empty((await Riepilogo(b)).Clienti);

        // Attività comprese: solo quelle dell'azienda del contratto, anche su PUT.
        Assert.Equal(HttpStatusCode.BadRequest, (await a.Admin.PutAsJsonAsync(Admin(a.Id, $"canoni/{c.Id}"), Contratto(a, attivita: [a.Tosatura, b.Potatura]))).StatusCode);
        // Un contratto con lo stesso periodo in aziende diverse non si sovrappone: il vincolo è per cliente.
        var cb = await ContrattoOk(b, Contratto(b));
        Assert.NotEqual(c.Id, cb.Id);
        Assert.Equal(b.Id, await _f.LeggiAsync(db => db.ContrattiCanone.IgnoreQueryFilters().Where(x => x.Id == cb.Id).Select(x => x.AziendaId).SingleAsync()));
    }
}
