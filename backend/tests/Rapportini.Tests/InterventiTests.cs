using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

[Collection("pg")]
public class InterventiTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string Admin(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/admin/{percorso}";
    private static string Op(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private static readonly DateOnly Oggi =
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome")).DateTime);
    private static readonly DateOnly Ieri = Oggi.AddDays(-1);

    /// <summary>Anagrafiche di un'azienda: Luca (operatore, 32 €/h), attività, attrezzature, furgone, un cliente a 12,4 km.</summary>
    private sealed record Azienda(int Id, HttpClient Admin, HttpClient Operatore, int AdminId, int OperatoreId,
        int Tosatura, int Potatura, int Progettazione, int Decespugliatore, int Terriccio, int Furgone,
        int Cliente, int Villa, int Rustico, int AltroCliente, int AltroIndirizzo);

    private async Task<(DueAziende D, Azienda A, Azienda B)> PreparaAsync()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CostoOrario, 32.00m)));
        return (d, await AnagraficheAsync(d.AziendaA, d.AdminA(), d.OperatoreA(), d.EmailAdminA, d.EmailOperatoreA, 60m),
            await AnagraficheAsync(d.AziendaB, d.AdminB(), d.OperatoreB(), d.EmailAdminB, d.EmailOperatoreB, 90m));
    }

    private async Task<Azienda> AnagraficheAsync(int azienda, HttpClient admin, HttpClient op, string emailAdmin,
        string emailOp, decimal tariffaProgettazione)
    {
        async Task<int> Crea(string percorso, object corpo)
        {
            var r = await admin.PostAsJsonAsync(Admin(azienda, percorso), corpo);
            Assert.Equal(HttpStatusCode.Created, r.StatusCode);
            return (await Leggi<JsonElement>(r)).GetProperty("id").GetInt32();
        }

        var tosatura = await Crea("tipi-attivita", new { nome = "Tosatura prato" });
        var potatura = await Crea("tipi-attivita", new { nome = "Potatura siepi" });
        var progettazione = await Crea("tipi-attivita", new { nome = "Progettazione", tariffaOraria = tariffaProgettazione });
        var decespugliatore = await Crea("attrezzature", new { nome = "Decespugliatore", tipoCosto = "Orario", costo = 5.00m });
        var terriccio = await Crea("attrezzature", new { nome = "Terriccio", tipoCosto = "Unitario", costo = 8.00m, unitaMisuraId = await _f.UnitaIdAsync(azienda, "sacco") });
        var furgone = await Crea("mezzi", new { nome = "Furgone Ducato", costoKm = 0.45m });

        var r = await admin.PostAsJsonAsync(Admin(azienda, "clienti"), new
        {
            tipo = "Privato", nome = "Giulia Verdi",
            indirizzi = new object[]
            {
                new { etichetta = "Villa", via = "Via Roma 12", cap = "20900", comune = "Monza", provincia = "MB", predefinito = true },
                new { etichetta = "Rustico", via = "Strada vicinale 4", cap = "20900", comune = "Monza", provincia = "MB" },
            },
        });
        var cliente = await Leggi<ClienteDto>(r);
        var villa = cliente.Indirizzi.Single(i => i.Etichetta == "Villa").Id;
        var rustico = cliente.Indirizzi.Single(i => i.Etichetta == "Rustico").Id;
        // Distanze deterministiche: 12,4 km per la villa, nessuna per il rustico (sede non impostata).
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Admin(azienda, $"indirizzi/{villa}/distanza"), new { distanzaKm = 12.4m })).StatusCode);

        r = await admin.PostAsJsonAsync(Admin(azienda, "clienti"), new
        {
            tipo = "Condominio", nome = "Condominio Le Rose",
            indirizzi = new object[] { new { via = "Via Milano 2", cap = "20900", comune = "Monza", provincia = "MB" } },
        });
        var altro = await Leggi<ClienteDto>(r);

        var ids = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == azienda)
            .ToDictionaryAsync(x => x.Email, x => x.Id));
        return new Azienda(azienda, admin, op, ids[emailAdmin], ids[emailOp], tosatura, potatura, progettazione,
            decespugliatore, terriccio, furgone, cliente.Id, villa, rustico, altro.Id, altro.Indirizzi[0].Id);
    }

    /// <summary>Richiesta di intervento; i valori di default sono quelli dello scenario "Intervento completo".</summary>
    private static Dictionary<string, object?> Intervento(Azienda a, DateOnly? data = null, int? mezzo = -1,
        object[]? attivita = null, object[]? attrezzature = null, int? cliente = null, int? indirizzo = null,
        decimal? kmManuali = null, int? dipendenteId = null) => new()
    {
        ["data"] = (data ?? Ieri).ToString("yyyy-MM-dd"),
        ["clienteId"] = cliente ?? a.Cliente,
        ["indirizzoClienteId"] = indirizzo ?? a.Villa,
        ["mezzoId"] = mezzo == -1 ? a.Furgone : mezzo,
        ["kmManuali"] = kmManuali,
        ["note"] = "Siepe lato strada",
        ["dipendenteId"] = dipendenteId,
        ["attivita"] = attivita ?? [new { tipoAttivitaId = a.Tosatura, minuti = 120 }, new { tipoAttivitaId = a.Potatura, minuti = 90, descrizione = "lauro" }],
        ["attrezzature"] = attrezzature ?? [new { attrezzaturaId = a.Decespugliatore, quantita = 2m }, new { attrezzaturaId = a.Terriccio, quantita = 6m }],
    };

    private static async Task<InterventoDto> Registra(HttpClient c, int azienda, object corpo)
    {
        var r = await c.PostAsJsonAsync(Op(azienda, "interventi"), corpo);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<InterventoDto>(r);
    }

    private static Task<InterventoAdminDto> LeggiAdmin(Azienda a, int id)
        => a.Admin.GetFromJsonAsync<InterventoAdminDto>(Admin(a.Id, $"interventi/{id}"), Json)!;

    private static async Task<JsonElement> Errori(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        return (await Leggi<JsonElement>(r)).GetProperty("errors");
    }

    // --- future-timesheets: gli interventi restano vietati nel futuro, anche con ferie registrate ---

    [Fact]
    public async Task Intervento_in_un_giorno_con_ferie_future_e_copia_verso_il_futuro_rifiutati()
    {
        var (_, a, _) = await PreparaAsync();
        var domani = Oggi.AddDays(1);
        await Registra(a.Operatore, a.Id, Intervento(a, Ieri));
        var r = await a.Operatore.PostAsJsonAsync(Op(a.Id, "assenze"), new { dal = domani.ToString("yyyy-MM-dd"), tipo = "Ferie", giornataIntera = true });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        var prima = await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().CountAsync(i => i.DipendenteId == a.OperatoreId));

        // Intervento nel giorno delle ferie future: 400.
        r = await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"), Intervento(a, domani));
        var e = await Errori(r);
        Assert.Equal("Non puoi registrare lavori futuri", e.GetProperty("data")[0].GetString());

        // Copia di ieri su domani: 400 e nulla di creato.
        r = await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi/copia-giornata"),
            new { daData = Ieri.ToString("yyyy-MM-dd"), aData = domani.ToString("yyyy-MM-dd") });
        e = await Errori(r);
        Assert.Equal("Non puoi registrare lavori futuri", e.GetProperty("aData")[0].GetString());
        Assert.Equal(prima, await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().CountAsync(i => i.DipendenteId == a.OperatoreId)));
    }

    // --- Registrazione e calcolo ---

    [Fact]
    public async Task Intervento_completo_salvato_valorizzato_e_nella_giornata()
    {
        var (_, a, _) = await PreparaAsync();
        var i = await Registra(a.Operatore, a.Id, Intervento(a));

        Assert.Equal(210, i.MinutiTotali);
        Assert.Equal("Giulia Verdi", i.ClienteNome);
        Assert.Equal(["Tosatura prato", "Potatura siepi"], i.Attivita.Select(x => x.Nome));
        Assert.Equal("lauro", i.Attivita[1].Descrizione);
        Assert.Empty(i.Avvisi);

        var adm = await LeggiAdmin(a, i.Id);
        Assert.Equal(a.OperatoreId, adm.DipendenteId);
        Assert.Equal(a.OperatoreId, adm.CreatoDaId);
        Assert.Equal(112.00m, adm.ImportoManodopera);
        Assert.Equal(58.00m, adm.ImportoAttrezzature);
        Assert.Equal(24.8m, adm.KmTrasferta);
        Assert.Equal(0.45m, adm.CostoKmApplicato);
        Assert.Equal(11.16m, adm.ImportoTrasferta);
        Assert.Equal(181.16m, adm.ImportoTotale);
        Assert.All(adm.Attivita, r => Assert.Equal(32.00m, r.TariffaApplicata));

        // Secondo intervento nello stesso giorno da un altro cliente: la giornata li elenca entrambi.
        await Registra(a.Operatore, a.Id, Intervento(a, cliente: a.AltroCliente, indirizzo: a.AltroIndirizzo, mezzo: null,
            attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 60 }], attrezzature: []));
        var giorno = (await a.Operatore.GetFromJsonAsync<List<InterventoDto>>(Op(a.Id, $"interventi?dal={Ieri:yyyy-MM-dd}&al={Ieri:yyyy-MM-dd}"), Json))!;
        Assert.Equal(2, giorno.Count);
        Assert.Equal(270, giorno.Sum(x => x.MinutiTotali));
    }

    [Fact]
    public async Task Sigla_rinominata_si_vede_in_interventi_e_report_senza_cambiare_gli_importi()
    {
        var (_, a, _) = await PreparaAsync();
        var i = await Registra(a.Operatore, a.Id, Intervento(a));
        var prima = await LeggiAdmin(a, i.Id);
        Assert.Equal(["h", "sacco"], i.Attrezzature.Select(u => u.UnitaMisura));

        var sacco = await _f.UnitaIdAsync(a.Id, "sacco");
        Assert.Equal(HttpStatusCode.OK,
            (await a.Admin.PutAsJsonAsync(Admin(a.Id, $"unita-misura/{sacco}"), new { sigla = "sacchi" })).StatusCode);

        var dopo = await LeggiAdmin(a, i.Id);
        Assert.Equal(["h", "sacchi"], dopo.Attrezzature.Select(u => u.UnitaMisura));
        Assert.Equal(prima.Attrezzature.Select(u => (u.Quantita, u.Importo)), dopo.Attrezzature.Select(u => (u.Quantita, u.Importo)));
        Assert.Equal(prima.ImportoTotale, dopo.ImportoTotale);
        var operatore = await a.Operatore.GetFromJsonAsync<InterventoDto>(Op(a.Id, $"interventi/{i.Id}"), Json);
        Assert.Equal("sacchi", operatore!.Attrezzature[1].UnitaMisura);

        var report = await a.Admin.GetFromJsonAsync<ReportCliente>(
            Admin(a.Id, $"periodi/{Ieri.Year}/{Ieri.Month}/clienti/{a.Cliente}"), Json);
        var righe = report!.Indirizzi.SelectMany(s => s.Interventi).SelectMany(x => x.Attrezzature).ToList();
        Assert.Equal(["h", "sacchi"], righe.Select(u => u.Unita));
        Assert.Equal(prima.Attrezzature.Select(u => u.Importo), righe.Select(u => u.Importo));
    }

    [Fact]
    public async Task Distanza_mancante_salvata_con_flag_e_segnalata_all_amministratore()
    {
        var (_, a, _) = await PreparaAsync();
        var i = await Registra(a.Operatore, a.Id, Intervento(a, indirizzo: a.Rustico));
        var adm = await LeggiAdmin(a, i.Id);
        Assert.True(adm.DistanzaMancante);
        Assert.Null(adm.KmTrasferta);
        Assert.Equal(0m, adm.ImportoTrasferta);

        await Registra(a.Operatore, a.Id, Intervento(a));
        var pagina = (await a.Admin.GetFromJsonAsync<PaginaInterventiDto>(
            Admin(a.Id, $"interventi?anno={Ieri.Year}&mese={Ieri.Month}&anomalie=true"), Json))!;
        Assert.Equal(i.Id, Assert.Single(pagina.Elementi).Id);
        Assert.Equal(1, pagina.Totali.Anomalie);
    }

    [Fact]
    public async Task Modifica_ricalcola_con_i_prezzi_in_vigore_e_aggiorna_l_audit()
    {
        var (_, a, _) = await PreparaAsync();
        var i = await Registra(a.Operatore, a.Id, Intervento(a));

        // Il costo dell'attrezzatura cambia: l'intervento salvato tiene quello applicato.
        await a.Admin.PutAsJsonAsync(Admin(a.Id, $"attrezzature/{a.Decespugliatore}"), new { nome = "Decespugliatore", tipoCosto = "Orario", costo = 7.00m });
        Assert.Equal(5.00m, (await LeggiAdmin(a, i.Id)).Attrezzature.Single(u => u.AttrezzaturaId == a.Decespugliatore).CostoApplicato);

        // Tosatura da 2 h a 2 h 30: si ricalcola tutto con i prezzi attuali.
        var corpo = Intervento(a, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 150 }, new { tipoAttivitaId = a.Potatura, minuti = 90 }]);
        var r = await a.Operatore.PutAsJsonAsync(Op(a.Id, $"interventi/{i.Id}"), corpo);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(240, (await Leggi<InterventoDto>(r)).MinutiTotali);

        var adm = await LeggiAdmin(a, i.Id);
        Assert.Equal(128.00m, adm.ImportoManodopera);
        Assert.Equal(7.00m, adm.Attrezzature.Single(u => u.AttrezzaturaId == a.Decespugliatore).CostoApplicato);
        Assert.Equal(62.00m, adm.ImportoAttrezzature);
        Assert.Equal(a.OperatoreId, adm.ModificatoDaId);

        // L'amministratore corregge: ModificatoDaId diventa il suo.
        r = await a.Admin.PutAsJsonAsync(Admin(a.Id, $"interventi/{i.Id}"), Intervento(a, attrezzature: []));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        adm = await Leggi<InterventoAdminDto>(r);
        Assert.Equal(a.AdminId, adm.ModificatoDaId);
        Assert.Equal(a.OperatoreId, adm.DipendenteId);
        Assert.Empty(adm.Attrezzature);

        Assert.Equal(HttpStatusCode.NoContent, (await a.Operatore.DeleteAsync(Op(a.Id, $"interventi/{i.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Operatore.GetAsync(Op(a.Id, $"interventi/{i.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Riepilogo_del_mese_con_ore_per_giorno_e_clienti()
    {
        var (_, a, _) = await PreparaAsync();
        await Registra(a.Operatore, a.Id, Intervento(a));
        await Registra(a.Operatore, a.Id, Intervento(a, cliente: a.AltroCliente, indirizzo: a.AltroIndirizzo,
            attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 30 }]));

        var r = (await a.Operatore.GetFromJsonAsync<RiepilogoMeseDto>(Op(a.Id, $"interventi/riepilogo-mese?anno={Ieri.Year}&mese={Ieri.Month}"), Json))!;
        var g = Assert.Single(r.Giorni);
        Assert.Equal(Ieri, g.Data);
        Assert.Equal(240, g.Minuti);
        Assert.Equal(["Giulia Verdi", "Condominio Le Rose"], g.Clienti);
        Assert.Equal(240, r.MinutiTotali);
    }

    // --- 4.2 / 4.3 Solo i propri interventi, senza importi ---

    [Fact]
    public async Task Operatore_non_vede_interventi_altrui_e_non_registra_per_un_collega()
    {
        var (_, a, _) = await PreparaAsync();
        var dellAdmin = await Registra(a.Admin, a.Id, Intervento(a));

        Assert.Equal(HttpStatusCode.NotFound, (await a.Operatore.GetAsync(Op(a.Id, $"interventi/{dellAdmin.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Operatore.PutAsJsonAsync(Op(a.Id, $"interventi/{dellAdmin.Id}"), Intervento(a))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Operatore.DeleteAsync(Op(a.Id, $"interventi/{dellAdmin.Id}"))).StatusCode);
        Assert.Empty((await a.Operatore.GetFromJsonAsync<List<InterventoDto>>(Op(a.Id, $"interventi?dal={Ieri:yyyy-MM-dd}"), Json))!);

        var mio = await Registra(a.Operatore, a.Id, Intervento(a, dipendenteId: a.AdminId));
        Assert.Equal(a.OperatoreId, (await LeggiAdmin(a, mio.Id)).DipendenteId);
        Assert.Equal(HttpStatusCode.Forbidden, (await a.Operatore.GetAsync(Admin(a.Id, $"interventi/{mio.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Json_operatore_senza_prezzi_ne_importi()
    {
        var (_, a, _) = await PreparaAsync();
        var r = await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"), Intervento(a));
        var testi = new List<string> { await r.Content.ReadAsStringAsync() };
        testi.Add(await a.Operatore.GetStringAsync(Op(a.Id, $"interventi?dal={Ieri:yyyy-MM-dd}")));
        testi.Add(await a.Operatore.GetStringAsync(Op(a.Id, $"interventi/{(await Leggi<InterventoDto>(r)).Id}")));
        testi.Add(await a.Operatore.GetStringAsync(Op(a.Id, $"interventi/riepilogo-mese?anno={Ieri.Year}&mese={Ieri.Month}")));

        foreach (var testo in testi)
            foreach (var vietato in new[] { "importo", "tariffa", "costo", "kmTrasferta", "distanzaMancante" })
                Assert.DoesNotContain(vietato, testo, StringComparison.OrdinalIgnoreCase);
    }

    // --- 4.4 Validazioni ---

    [Fact]
    public async Task Validazioni_400()
    {
        var (_, a, _) = await PreparaAsync();
        var op = a.Operatore;
        async Task<JsonElement> Post(object corpo) => await Errori(await op.PostAsJsonAsync(Op(a.Id, "interventi"), corpo));

        var e = await Post(Intervento(a, attivita: []));
        Assert.Equal("Indica almeno un'attività", e.GetProperty("attivita")[0].GetString());

        e = await Post(Intervento(a, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 50 }]));
        Assert.True(e.TryGetProperty("attivita[0].minuti", out _));

        e = await Post(Intervento(a, attrezzature: [new { attrezzaturaId = a.Terriccio, quantita = 0m }]));
        Assert.True(e.TryGetProperty("attrezzature[0].quantita", out _));

        e = await Post(Intervento(a, indirizzo: a.AltroIndirizzo));
        Assert.Equal("L'indirizzo non appartiene al cliente", e.GetProperty("indirizzoClienteId")[0].GetString());

        e = await Post(Intervento(a, data: Oggi.AddDays(1)));
        Assert.Equal("Non puoi registrare lavori futuri", e.GetProperty("data")[0].GetString());

        // Anagrafiche disattivate: mezzo, attività, attrezzatura, cliente, indirizzo.
        await a.Admin.PutAsJsonAsync(Admin(a.Id, $"mezzi/{a.Furgone}"), new { nome = "Furgone Ducato", costoKm = 0.45m, attivo = false });
        await a.Admin.PutAsJsonAsync(Admin(a.Id, $"tipi-attivita/{a.Potatura}"), new { nome = "Potatura siepi", attivo = false });
        await a.Admin.PutAsJsonAsync(Admin(a.Id, $"attrezzature/{a.Terriccio}"), new { nome = "Terriccio", tipoCosto = "Unitario", costo = 8m, unitaMisuraId = await _f.UnitaIdAsync(a.Id, "sacco"), attivo = false });
        e = await Post(Intervento(a));
        Assert.Equal("Mezzo disattivato", e.GetProperty("mezzoId")[0].GetString());
        Assert.Equal("Attività disattivata", e.GetProperty("attivita[1].tipoAttivitaId")[0].GetString());
        Assert.Equal("Attrezzatura disattivata", e.GetProperty("attrezzature[1].attrezzaturaId")[0].GetString());

        await a.Admin.PutAsJsonAsync(Admin(a.Id, $"indirizzi/{a.Rustico}"),
            new { etichetta = "Rustico", via = "Strada vicinale 4", cap = "20900", comune = "Monza", provincia = "MB", attivo = false });
        e = await Post(Intervento(a, mezzo: null, indirizzo: a.Rustico, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 60 }], attrezzature: []));
        Assert.Equal("Indirizzo disattivato", e.GetProperty("indirizzoClienteId")[0].GetString());

        await a.Admin.PutAsJsonAsync(Admin(a.Id, $"clienti/{a.AltroCliente}"), new { tipo = "Condominio", nome = "Condominio Le Rose", attivo = false });
        e = await Post(Intervento(a, mezzo: null, cliente: a.AltroCliente, indirizzo: a.AltroIndirizzo, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 60 }], attrezzature: []));
        Assert.Equal("Cliente disattivato", e.GetProperty("clienteId")[0].GetString());
    }

    [Fact]
    public async Task Anagrafica_disattivata_dopo_il_salvataggio_non_blocca_la_modifica()
    {
        var (_, a, _) = await PreparaAsync();
        var i = await Registra(a.Operatore, a.Id, Intervento(a));
        await a.Admin.PutAsJsonAsync(Admin(a.Id, $"mezzi/{a.Furgone}"), new { nome = "Furgone Ducato", costoKm = 0.45m, attivo = false });
        Assert.Equal(HttpStatusCode.OK, (await a.Operatore.PutAsJsonAsync(Op(a.Id, $"interventi/{i.Id}"), Intervento(a))).StatusCode);
    }

    [Fact]
    public async Task Oltre_10_ore_avviso_e_oltre_16_ore_400()
    {
        var (_, a, _) = await PreparaAsync();
        var primo = await Registra(a.Operatore, a.Id, Intervento(a, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 540 }]));
        Assert.Empty(primo.Avvisi);

        var secondo = await Registra(a.Operatore, a.Id, Intervento(a, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 90 }]));
        Assert.Equal(["oltre-10-ore"], secondo.Avvisi);

        var e = await Errori(await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"),
            Intervento(a, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 345 }])));
        Assert.True(e.TryGetProperty("attivita", out _));

        // Esattamente 16 ore si possono registrare; la modifica di un intervento non conta sé stesso due volte.
        await Registra(a.Operatore, a.Id, Intervento(a, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 330 }]));
        Assert.Equal(HttpStatusCode.OK, (await a.Operatore.PutAsJsonAsync(Op(a.Id, $"interventi/{secondo.Id}"),
            Intervento(a, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 90 }]))).StatusCode);
    }

    // --- 4.5 Importi del client ignorati ---

    [Fact]
    public async Task Importi_e_tariffe_inviati_dal_client_ignorati()
    {
        var (_, a, _) = await PreparaAsync();
        var corpo = Intervento(a, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 60, tariffaApplicata = 999m, importo = 999m }],
            attrezzature: [new { attrezzaturaId = a.Terriccio, quantita = 1m, costoApplicato = 999m, importo = 999m }]);
        corpo["importoTotale"] = 9999m;
        corpo["importoTrasferta"] = 9999m;
        corpo["kmTrasferta"] = 999m;
        var i = await Registra(a.Operatore, a.Id, corpo);

        var adm = await LeggiAdmin(a, i.Id);
        Assert.Equal(32.00m, adm.Attivita[0].TariffaApplicata);
        Assert.Equal(8.00m, adm.Attrezzature[0].Importo);
        Assert.Equal(24.8m, adm.KmTrasferta);
        Assert.Equal(32.00m + 8.00m + 11.16m, adm.ImportoTotale);
    }

    // --- 4.6 Anagrafiche usate → disattivazione ---

    [Fact]
    public async Task Cancellazione_di_anagrafiche_usate_le_disattiva()
    {
        var (_, a, _) = await PreparaAsync();
        var i = await Registra(a.Operatore, a.Id, Intervento(a));
        var prima = await LeggiAdmin(a, i.Id);

        foreach (var percorso in new[]
        {
            $"attrezzature/{a.Decespugliatore}", $"tipi-attivita/{a.Tosatura}", $"mezzi/{a.Furgone}",
            $"clienti/{a.Cliente}",
        })
        {
            var r = await a.Admin.DeleteAsync(Admin(a.Id, percorso));
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.True((await Leggi<JsonElement>(r)).GetProperty("disattivato").GetBoolean(), percorso);
        }
        // Indirizzo: si può togliere solo con un altro indirizzo attivo (il cliente ora è disattivato, quindi va bene).
        var ri = await a.Admin.DeleteAsync(Admin(a.Id, $"indirizzi/{a.Villa}"));
        Assert.True((await Leggi<JsonElement>(ri)).GetProperty("disattivato").GetBoolean());

        // Non usata → cancellata davvero.
        Assert.Equal(HttpStatusCode.NoContent, (await a.Admin.DeleteAsync(Admin(a.Id, $"tipi-attivita/{a.Progettazione}"))).StatusCode);

        var dopo = await LeggiAdmin(a, i.Id);
        Assert.Equal(prima.ImportoTotale, dopo.ImportoTotale);
        Assert.Equal(prima.Attivita.Select(x => x.Nome), dopo.Attivita.Select(x => x.Nome));
        Assert.Equal(prima.MezzoNome, dopo.MezzoNome);
    }

    // --- 4.7 Inserimento per conto di un dipendente ---

    [Fact]
    public async Task Admin_registra_per_un_dipendente_che_lo_vede_nel_suo_storico()
    {
        var (_, a, _) = await PreparaAsync();
        var r = await a.Admin.PostAsJsonAsync(Admin(a.Id, "interventi"), Intervento(a, dipendenteId: a.OperatoreId));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var i = await Leggi<InterventoAdminDto>(r);
        Assert.Equal(a.OperatoreId, i.DipendenteId);
        Assert.Equal(a.AdminId, i.CreatoDaId);
        Assert.Equal(181.16m, i.ImportoTotale);

        var storico = (await a.Operatore.GetFromJsonAsync<RiepilogoMeseDto>(Op(a.Id, $"interventi/riepilogo-mese?anno={Ieri.Year}&mese={Ieri.Month}"), Json))!;
        Assert.Equal(210, storico.MinutiTotali);
        Assert.Equal(i.Id, (await a.Operatore.GetFromJsonAsync<InterventoDto>(Op(a.Id, $"interventi/{i.Id}"), Json))!.Id);

        var senza = await a.Admin.PostAsJsonAsync(Admin(a.Id, "interventi"), Intervento(a));
        Assert.True((await Errori(senza)).TryGetProperty("dipendenteId", out _));
    }

    // --- Giornata di un dipendente (area amministrativa) ---

    [Fact]
    public async Task Giornata_admin_solo_interventi_del_dipendente_e_della_data_con_avvisi()
    {
        var (d, a, b) = await PreparaAsync();
        var perLuca = await Registra(a.Operatore, a.Id, Intervento(a, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 540 }]));
        var secondo = await Registra(a.Operatore, a.Id, Intervento(a, attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 90 }]));
        await Registra(a.Operatore, a.Id, Intervento(a, data: Ieri.AddDays(-1)));
        await Registra(a.Admin, a.Id, Intervento(a));

        var elenco = (await a.Admin.GetFromJsonAsync<List<InterventoAdminDto>>(
            Admin(a.Id, $"interventi/giornata?dipendenteId={a.OperatoreId}&data={Ieri:yyyy-MM-dd}"), Json))!;
        Assert.Equal([perLuca.Id, secondo.Id], elenco.Select(i => i.Id));
        Assert.All(elenco, i => Assert.Equal(a.OperatoreId, i.DipendenteId));
        Assert.All(elenco, i => Assert.Equal(["oltre-10-ore"], i.Avvisi));
        Assert.True(elenco[0].ImportoTotale > 0);

        var soloAdmin = (await a.Admin.GetFromJsonAsync<List<InterventoAdminDto>>(
            Admin(a.Id, $"interventi/giornata?dipendenteId={a.AdminId}&data={Ieri:yyyy-MM-dd}"), Json))!;
        Assert.Single(soloAdmin);
        Assert.Empty(soloAdmin[0].Avvisi);

        // Dipendente di un'altra azienda o inesistente: 400 sul campo; senza dipendenteId: 400.
        foreach (var id in new[] { b.OperatoreId, 0 })
            Assert.True((await Errori(await a.Admin.GetAsync(
                Admin(a.Id, $"interventi/giornata?dipendenteId={id}&data={Ieri:yyyy-MM-dd}")))).TryGetProperty("dipendenteId", out _));
        Assert.True((await Errori(await a.Admin.GetAsync(Admin(a.Id, $"interventi/giornata?data={Ieri:yyyy-MM-dd}")))).TryGetProperty("dipendenteId", out _));

        // Operatore: 403. Admin di un'altra azienda (non dipendente di A): 404.
        var url = Admin(a.Id, $"interventi/giornata?dipendenteId={a.OperatoreId}&data={Ieri:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.Forbidden, (await a.Operatore.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Admin.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Vista_amministrativa_filtrata_per_mese_dipendente_e_cliente_con_totali()
    {
        var (_, a, _) = await PreparaAsync();
        await Registra(a.Operatore, a.Id, Intervento(a));
        await Registra(a.Admin, a.Id, Intervento(a, mezzo: null, attivita: [new { tipoAttivitaId = a.Progettazione, minuti = 75 }], attrezzature: []));
        await Registra(a.Operatore, a.Id, Intervento(a, cliente: a.AltroCliente, indirizzo: a.AltroIndirizzo, mezzo: null,
            attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 60 }], attrezzature: []));

        async Task<PaginaInterventiDto> Pagina(string filtro) => (await a.Admin.GetFromJsonAsync<PaginaInterventiDto>(
            Admin(a.Id, $"interventi?anno={Ieri.Year}&mese={Ieri.Month}{filtro}"), Json))!;

        var verdi = await Pagina($"&clienteId={a.Cliente}");
        Assert.Equal(2, verdi.Elementi.Count);
        Assert.Equal(181.16m + 75.00m, verdi.Totali.Totale);
        Assert.Equal(285, verdi.Totali.Minuti);
        Assert.Equal(2, verdi.Totali.Interventi);

        var luca = await Pagina($"&dipendenteId={a.OperatoreId}");
        Assert.Equal(2, luca.Totali.Interventi);
        Assert.All(luca.Elementi, i => Assert.Equal(a.OperatoreId, i.DipendenteId));

        var p1 = await Pagina("&perPagina=2&pagina=1");
        var p2 = await Pagina("&perPagina=2&pagina=2");
        Assert.Equal(2, p1.Elementi.Count);
        Assert.Single(p2.Elementi);
        Assert.Equal(3, p2.Totali.Interventi);

        Assert.DoesNotContain((await Pagina("")).Elementi, i => i.Data != Ieri);
        var altroMese = Ieri.AddMonths(-1);
        Assert.Empty((await a.Admin.GetFromJsonAsync<PaginaInterventiDto>(
            Admin(a.Id, $"interventi?anno={altroMese.Year}&mese={altroMese.Month}"), Json))!.Elementi);
    }

    [Fact]
    public async Task Unione_clienti_sposta_gli_interventi()
    {
        var (_, a, _) = await PreparaAsync();
        var i = await Registra(a.Operatore, a.Id, Intervento(a, cliente: a.AltroCliente, indirizzo: a.AltroIndirizzo, mezzo: null,
            attivita: [new { tipoAttivitaId = a.Tosatura, minuti = 60 }], attrezzature: []));

        var r = await a.Admin.PostAsync(Admin(a.Id, $"clienti/{a.AltroCliente}/unisci-a/{a.Cliente}"), null);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);

        var dopo = await LeggiAdmin(a, i.Id);
        Assert.Equal(a.Cliente, dopo.ClienteId);
        Assert.Equal(a.AltroIndirizzo, dopo.IndirizzoClienteId);
        Assert.Equal("Giulia Verdi", dopo.ClienteNome);
    }

    // --- 4.9 Isolamento tra aziende ---

    [Fact]
    public async Task Interventi_e_riferimenti_di_un_altra_azienda()
    {
        var (d, a, b) = await PreparaAsync();
        var diB = await Registra(b.Operatore, b.Id, Intervento(b));

        Assert.Equal(HttpStatusCode.NotFound, (await a.Admin.GetAsync(Admin(a.Id, $"interventi/{diB.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Admin.PutAsJsonAsync(Admin(a.Id, $"interventi/{diB.Id}"), Intervento(a))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Admin.DeleteAsync(Admin(a.Id, $"interventi/{diB.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Operatore.GetAsync(Op(a.Id, $"interventi/{diB.Id}"))).StatusCode);
        // L'azienda B nella rotta, per chi non ne fa parte → 404.
        Assert.Equal(HttpStatusCode.NotFound, (await a.Operatore.PostAsJsonAsync(Op(b.Id, "interventi"), Intervento(b))).StatusCode);

        async Task<JsonElement> Post(object corpo) => await Errori(await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"), corpo));
        Assert.Equal("Cliente non trovato", (await Post(Intervento(a, cliente: b.Cliente, indirizzo: b.Villa))).GetProperty("clienteId")[0].GetString());
        Assert.True((await Post(Intervento(a, indirizzo: b.Villa))).TryGetProperty("indirizzoClienteId", out _));
        Assert.Equal("Mezzo non trovato", (await Post(Intervento(a, mezzo: b.Furgone))).GetProperty("mezzoId")[0].GetString());
        Assert.Equal("Attività non trovata", (await Post(Intervento(a, attivita: [new { tipoAttivitaId = b.Tosatura, minuti = 60 }])))
            .GetProperty("attivita[0].tipoAttivitaId")[0].GetString());
        Assert.Equal("Attrezzatura non trovata", (await Post(Intervento(a, attrezzature: [new { attrezzaturaId = b.Terriccio, quantita = 1m }])))
            .GetProperty("attrezzature[0].attrezzaturaId")[0].GetString());

        var r = await a.Admin.PostAsJsonAsync(Admin(a.Id, "interventi"), Intervento(a, dipendenteId: b.OperatoreId));
        Assert.Equal("Dipendente non trovato", (await Errori(r)).GetProperty("dipendenteId")[0].GetString());

        // Listini separati: Progettazione costa 60 €/h in A e 90 €/h in B.
        var i = await Registra(a.Operatore, a.Id, Intervento(a, mezzo: null, attivita: [new { tipoAttivitaId = a.Progettazione, minuti = 60 }], attrezzature: []));
        Assert.Equal(60.00m, (await LeggiAdmin(a, i.Id)).ImportoTotale);
        Assert.Single((await a.Admin.GetFromJsonAsync<PaginaInterventiDto>(Admin(a.Id, $"interventi?anno={Ieri.Year}&mese={Ieri.Month}"), Json))!.Elementi);
        Assert.NotEqual(d.AziendaA, d.AziendaB);
    }

    // --- Creazione idempotente (coda offline) ---

    [Fact]
    public async Task Invio_ripetuto_con_la_stessa_chiave_non_crea_doppioni()
    {
        var (_, a, _) = await PreparaAsync();
        var chiave = Guid.NewGuid();
        var corpo = Intervento(a);
        corpo["chiaveClient"] = chiave;

        var primo = await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"), corpo);
        Assert.Equal(HttpStatusCode.Created, primo.StatusCode);
        var secondo = await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"), corpo);
        Assert.Equal(HttpStatusCode.OK, secondo.StatusCode);

        var id = (await Leggi<InterventoDto>(primo)).Id;
        Assert.Equal(id, (await Leggi<InterventoDto>(secondo)).Id);
        Assert.Equal(1, await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().CountAsync(i => i.ChiaveClient == chiave)));

        // Senza chiave la creazione resta quella di sempre: due invii, due interventi.
        await Registra(a.Operatore, a.Id, Intervento(a));
        await Registra(a.Operatore, a.Id, Intervento(a));
        Assert.Equal(3, await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().CountAsync(i => i.DipendenteId == a.OperatoreId)));
    }

    [Fact]
    public async Task Reinvio_riesce_anche_se_ora_la_validazione_fallirebbe()
    {
        var (_, a, _) = await PreparaAsync();
        var corpo = Intervento(a);
        corpo["chiaveClient"] = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Created, (await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"), corpo)).StatusCode);

        // Il cliente viene disattivato dopo il primo invio (la risposta era andata persa): il reinvio restituisce l'intervento.
        await _f.SeedAsync(db => db.Clienti.IgnoreQueryFilters().Where(c => c.Id == a.Cliente)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Attivo, false)));
        Assert.Equal(HttpStatusCode.OK, (await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"), corpo)).StatusCode);
    }

    [Fact]
    public async Task Chiave_di_un_collega_o_di_un_altra_azienda_da_409_senza_rivelare_l_intervento()
    {
        var (_, a, b) = await PreparaAsync();
        var chiave = Guid.NewGuid();
        var corpo = Intervento(a);
        corpo["chiaveClient"] = chiave;
        var diLuca = await Registra(a.Operatore, a.Id, corpo);

        // Un collega della stessa azienda (l'amministratore registra le proprie ore) con la stessa chiave.
        var r = await a.Admin.PostAsJsonAsync(Op(a.Id, "interventi"), corpo);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        var testo = await r.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Giulia Verdi", testo);
        Assert.DoesNotContain($"\"id\":{diLuca.Id}", testo);

        // Un dipendente di un'altra azienda: la chiave non si vede (query filtrata), il vincolo UNIQUE dà 409.
        var corpoB = Intervento(b);
        corpoB["chiaveClient"] = chiave;
        Assert.Equal(HttpStatusCode.Conflict, (await b.Operatore.PostAsJsonAsync(Op(b.Id, "interventi"), corpoB)).StatusCode);

        Assert.Equal(1, await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().CountAsync(i => i.ChiaveClient == chiave)));
    }
}
