using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Calendario;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

/// <summary>Chiusura mensile: stati, modifiche per stato e ruolo, anomalie, ricalcolo, chiusura, report e fatturazione.</summary>
[Collection("pg")]
public class PeriodiTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    // Novembre 2025: lun 3, mer 12; sabato 1 è Ognissanti.
    private const int Anno = 2025;
    private const int Mese = 11;
    private static readonly DateOnly Lun3 = new(2025, 11, 3);
    private static readonly DateOnly Mer12 = new(2025, 11, 12);
    private static readonly DateOnly Dicembre = new(2025, 12, 10);

    private static string Admin(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/admin/{percorso}";
    private static string Op(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/{percorso}";
    private static string Periodo(int azienda, string resto = "", int anno = Anno, int mese = Mese)
        => Admin(azienda, $"periodi/{anno}/{mese}{resto}");
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private sealed record Azienda(int Id, HttpClient Admin, HttpClient Operatore, int AdminId, int OperatoreId,
        int Tosatura, int Potatura, int Decespugliatore, int Furgone, int Cliente, int Villa, int Rustico, int Bar, int BarInd);

    private async Task<(DueAziende D, Azienda A, Azienda B)> PreparaAsync()
    {
        var d = await _f.CreaDueAziendeAsync();
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CostoOrario, 32.00m)));
        return (d, await AnagraficheAsync(d.AziendaA, d.AdminA(), d.OperatoreA(), d.EmailAdminA, d.EmailOperatoreA),
            await AnagraficheAsync(d.AziendaB, d.AdminB(), d.OperatoreB(), d.EmailAdminB, d.EmailOperatoreB));
    }

    private async Task<Azienda> AnagraficheAsync(int azienda, HttpClient admin, HttpClient op, string emailAdmin, string emailOp)
    {
        async Task<JsonElement> Crea(string percorso, object corpo)
        {
            var r = await admin.PostAsJsonAsync(Admin(azienda, percorso), corpo);
            Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
            return await Leggi<JsonElement>(r);
        }
        var tosatura = (await Crea("tipi-attivita", new { nome = "Tosatura prato" })).GetProperty("id").GetInt32();
        var potatura = (await Crea("tipi-attivita", new { nome = "Potatura siepi" })).GetProperty("id").GetInt32();
        var decespugliatore = (await Crea("attrezzature", new { nome = "Decespugliatore", tipoCosto = "Orario", costo = 5.00m })).GetProperty("id").GetInt32();
        var furgone = (await Crea("mezzi", new { nome = "Furgone Ducato", costoKm = 0.45m })).GetProperty("id").GetInt32();
        var cliente = (await Crea("clienti", new
        {
            tipo = "Privato", nome = "Giulia Verdi",
            indirizzi = new object[]
            {
                new { etichetta = "Villa", via = "Via Roma 12", cap = "20900", comune = "Monza", provincia = "MB", predefinito = true },
                new { etichetta = "Rustico", via = "Strada vicinale 4", cap = "20900", comune = "Monza", provincia = "MB" },
            },
        })).Deserialize<ClienteDto>(Json)!;
        var villa = cliente.Indirizzi.Single(i => i.Etichetta == "Villa").Id;
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Admin(azienda, $"indirizzi/{villa}/distanza"), new { distanzaKm = 12.4m })).StatusCode);
        var bar = (await Crea("clienti", new
        {
            tipo = "Azienda", nome = "Bar Centrale",
            indirizzi = new object[] { new { via = "Piazza Duomo 1", cap = "20900", comune = "Monza", provincia = "MB" } },
        })).Deserialize<ClienteDto>(Json)!;
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(Admin(azienda, $"indirizzi/{bar.Indirizzi[0].Id}/distanza"), new { distanzaKm = 2m })).StatusCode);

        var ids = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == azienda)
            .ToDictionaryAsync(x => x.Email, x => x.Id));
        return new Azienda(azienda, admin, op, ids[emailAdmin], ids[emailOp], tosatura, potatura, decespugliatore, furgone,
            cliente.Id, villa, cliente.Indirizzi.Single(i => i.Etichetta == "Rustico").Id, bar.Id, bar.Indirizzi[0].Id);
    }

    private static object Corpo(Azienda a, DateOnly data, int? cliente = null, int? indirizzo = null, int? mezzo = -1,
        int minuti = 120, int? dipendenteId = null) => new
    {
        data = data.ToString("yyyy-MM-dd"),
        clienteId = cliente ?? a.Cliente,
        indirizzoClienteId = indirizzo ?? a.Villa,
        mezzoId = mezzo == -1 ? a.Furgone : mezzo,
        dipendenteId,
        attivita = new object[] { new { tipoAttivitaId = a.Tosatura, minuti } },
        attrezzature = new object[] { new { attrezzaturaId = a.Decespugliatore, quantita = 2m } },
    };

    /// <summary>Intervento dell'operatore (via API operatore) o, con <paramref name="dipendenteId"/>, registrato dall'amministratore.</summary>
    private static async Task<int> Registra(Azienda a, DateOnly data, int? cliente = null, int? indirizzo = null, int? mezzo = -1,
        int minuti = 120, int? dipendenteId = null)
    {
        var r = dipendenteId is null
            ? await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"), Corpo(a, data, cliente, indirizzo, mezzo, minuti))
            : await a.Admin.PostAsJsonAsync(Admin(a.Id, "interventi"), Corpo(a, data, cliente, indirizzo, mezzo, minuti, dipendenteId));
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return (await Leggi<JsonElement>(r)).GetProperty("id").GetInt32();
    }

    private static Task<HttpResponseMessage> Post(HttpClient c, string url, object? corpo = null)
        => c.PostAsJsonAsync(url, corpo ?? new { });

    private static async Task<string?> Titolo(HttpResponseMessage r) => (await Leggi<JsonElement>(r)).GetProperty("title").GetString();

    private static async Task Avvia(Azienda a) => Assert.Equal(HttpStatusCode.OK, (await Post(a.Admin, Periodo(a.Id, "/avvia-verifica"))).StatusCode);

    private static async Task Chiudi(Azienda a)
    {
        var r = await Post(a.Admin, Periodo(a.Id, "/chiudi"), new { confermaAnomalie = true });
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
    }

    private static Task<PeriodoDto> LeggiPeriodo(Azienda a) => a.Admin.GetFromJsonAsync<PeriodoDto>(Periodo(a.Id), Json)!;

    // --- 5.1 Transizioni ---

    [Fact]
    public async Task Transizioni_ammesse_e_non_ammesse_con_registro()
    {
        var (_, a, _) = await PreparaAsync();
        Assert.Equal(StatoPeriodo.Aperto, (await LeggiPeriodo(a)).Stato);

        var r = await Post(a.Admin, Periodo(a.Id, "/chiudi"), new { confermaAnomalie = true });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(PeriodiEndpoints.AvviaPrimaLaVerifica, await Titolo(r));
        Assert.Equal(HttpStatusCode.Conflict, (await Post(a.Admin, Periodo(a.Id, "/riapri"), new { motivo = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(a.Admin, Periodo(a.Id, "/riapri-modifiche"))).StatusCode);

        await Avvia(a);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(a.Admin, Periodo(a.Id, "/avvia-verifica"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(a.Admin, Periodo(a.Id, "/riapri-modifiche"))).StatusCode);
        await Avvia(a);
        await Chiudi(a);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(a.Admin, Periodo(a.Id, "/avvia-verifica"))).StatusCode);

        // Riapertura: senza motivo 400 (anche vuoto), con motivo torna InVerifica.
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(a.Admin, Periodo(a.Id, "/riapri"), new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(a.Admin, Periodo(a.Id, "/riapri"), new { motivo = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(a.Admin, Periodo(a.Id, "/riapri"), new { motivo = "Ore di Marco mancanti" })).StatusCode);

        var p = await LeggiPeriodo(a);
        Assert.Equal(StatoPeriodo.InVerifica, p.Stato);
        Assert.Equal(
            [(StatoPeriodo.Aperto, StatoPeriodo.InVerifica), (StatoPeriodo.InVerifica, StatoPeriodo.Aperto), (StatoPeriodo.Aperto, StatoPeriodo.InVerifica),
             (StatoPeriodo.InVerifica, StatoPeriodo.Chiuso), (StatoPeriodo.Chiuso, StatoPeriodo.InVerifica)],
            p.Registro.Select(x => (x.DaStato, x.AStato)));
        Assert.Equal("Ore di Marco mancanti", p.Registro[^1].Motivo);
        Assert.Equal("Nome Cognome", p.Registro[^1].Dipendente);
        Assert.All(p.Registro, x => Assert.NotEqual(default, x.Il));
    }

    // --- 5.2 Modifiche per stato e ruolo ---

    [Theory]
    [InlineData(StatoPeriodo.Aperto, true, true)]
    [InlineData(StatoPeriodo.InVerifica, false, true)]
    [InlineData(StatoPeriodo.Chiuso, false, false)]
    public async Task Modifiche_per_stato_e_ruolo(StatoPeriodo stato, bool operatore, bool amministratore)
    {
        var (_, a, _) = await PreparaAsync();
        var dellOperatore = await Registra(a, Lun3);
        var perElimina = await Registra(a, Lun3, minuti: 60);
        if (stato >= StatoPeriodo.InVerifica) await Avvia(a);
        if (stato == StatoPeriodo.Chiuso) await Chiudi(a);

        var atteso = stato == StatoPeriodo.Chiuso ? RegolePeriodo.Chiuso : RegolePeriodo.InVerificaOperatore;
        async Task Verifica(HttpResponseMessage r, bool ammesso, HttpStatusCode ok)
        {
            if (ammesso) Assert.True(r.StatusCode == ok, await r.Content.ReadAsStringAsync());
            else
            {
                Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
                Assert.Equal(atteso, await Titolo(r));
            }
        }

        // Operatore: crea, modifica, elimina i propri.
        await Verifica(await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"), Corpo(a, Mer12)), operatore, HttpStatusCode.Created);
        await Verifica(await a.Operatore.PutAsJsonAsync(Op(a.Id, $"interventi/{dellOperatore}"), Corpo(a, Lun3, minuti: 90)), operatore, HttpStatusCode.OK);
        await Verifica(await a.Operatore.DeleteAsync(Op(a.Id, $"interventi/{perElimina}")), operatore, HttpStatusCode.NoContent);

        // Amministratore: corregge e ricalcola, crea per un dipendente, elimina.
        atteso = RegolePeriodo.Chiuso;
        var r = await a.Admin.PutAsJsonAsync(Admin(a.Id, $"interventi/{dellOperatore}"), Corpo(a, Lun3, minuti: 150));
        await Verifica(r, amministratore, HttpStatusCode.OK);
        if (amministratore) Assert.Equal(80.00m, (await Leggi<InterventoAdminDto>(r)).ImportoManodopera);
        await Verifica(await a.Admin.PostAsJsonAsync(Admin(a.Id, "interventi"), Corpo(a, Mer12, dipendenteId: a.OperatoreId)),
            amministratore, HttpStatusCode.Created);
        await Verifica(await a.Admin.DeleteAsync(Admin(a.Id, $"interventi/{dellOperatore}")), amministratore, HttpStatusCode.NoContent);

        // L'indicazione per l'app segue la stessa regola.
        var s = (await a.Operatore.GetFromJsonAsync<StatoMeseDto>(Op(a.Id, $"periodi/{Anno}/{Mese}"), Json))!;
        Assert.Equal(stato, s.Stato);
        Assert.Equal(operatore, s.Modificabile);
        Assert.Equal(amministratore, (await a.Admin.GetFromJsonAsync<StatoMeseDto>(Op(a.Id, $"periodi/{Anno}/{Mese}"), Json))!.Modificabile);
    }

    [Fact]
    public async Task Spostamento_di_data_verso_un_mese_chiuso_rifiutato()
    {
        var (_, a, _) = await PreparaAsync();
        var i = await Registra(a, Dicembre, dipendenteId: a.OperatoreId);
        await Registra(a, Lun3);
        await Avvia(a);
        await Chiudi(a);

        var r = await a.Admin.PutAsJsonAsync(Admin(a.Id, $"interventi/{i}"), Corpo(a, Lun3));
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(RegolePeriodo.Chiuso, await Titolo(r));
        Assert.Equal(Dicembre, await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().Where(x => x.Id == i).Select(x => x.Data).SingleAsync()));
    }

    // --- 5.3 Anomalie ---

    [Fact]
    public async Task Anomalie_per_tipo_con_chiavi_stabili()
    {
        var (_, a, b) = await PreparaAsync();
        // Trasferta doppia: operatore e amministratore con il furgone alla villa il 3/11.
        var t1 = await Registra(a, Lun3);
        var t2 = await Registra(a, Lun3, dipendenteId: a.AdminId);
        // Distanza mancante: rustico senza distanza.
        var dm = await Registra(a, Mer12.AddDays(1), indirizzo: a.Rustico);
        // Giornata lunga: 11 ore.
        await Registra(a, Mer12.AddDays(2), minuti: 660);
        // Cliente da verificare (bloccante) e prezzi non aggiornati.
        var bar = await Registra(a, Mer12.AddDays(-1), cliente: a.Bar, indirizzo: a.BarInd, mezzo: null);
        await _f.SeedAsync(db => db.Clienti.IgnoreQueryFilters().Where(c => c.Id == a.Bar)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.DaVerificare, true)));
        await _f.SeedAsync(db => db.Attrezzature.IgnoreQueryFilters().Where(x => x.Id == a.Decespugliatore)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Costo, 6.00m)));
        // Interventi dell'azienda B nello stesso mese: non entrano nelle anomalie di A.
        await Registra(b, Lun3, minuti: 660);

        var anomalie = (await LeggiPeriodo(a)).Anomalie;
        var chiavi = anomalie.Select(x => x.Chiave).ToHashSet();

        Assert.Contains($"GiornoSenzaOre:{a.OperatoreId}:2025-11-12", chiavi);
        Assert.Contains($"GiornoSenzaOre:{a.AdminId}:2025-11-12", chiavi);
        Assert.DoesNotContain($"GiornoSenzaOre:{a.OperatoreId}:2025-11-03", chiavi);
        // Festivi e fine settimana esclusi: sabato 1 (Ognissanti), domenica 2.
        Assert.DoesNotContain(anomalie, x => x.Tipo == TipoAnomalia.GiornoSenzaOre && x.Data is { Day: 1 or 2 });

        var doppia = Assert.Single(anomalie, x => x.Tipo == TipoAnomalia.TrasfertaDoppia);
        Assert.Equal($"TrasfertaDoppia:{a.Furgone}:{a.Villa}:2025-11-03", doppia.Chiave);
        Assert.Equal([t1, t2], doppia.InterventiIds.Order());

        Assert.Equal($"DistanzaMancante:{dm}", Assert.Single(anomalie, x => x.Tipo == TipoAnomalia.DistanzaMancante).Chiave);
        Assert.Equal($"GiornataLunga:{a.OperatoreId}:2025-11-14", Assert.Single(anomalie, x => x.Tipo == TipoAnomalia.GiornataLunga).Chiave);

        var daVerificare = Assert.Single(anomalie, x => x.Tipo == TipoAnomalia.ClienteDaVerificare);
        Assert.True(daVerificare.Bloccante);
        Assert.Equal("Completa i dati del cliente Bar Centrale", daVerificare.Descrizione);

        // Il decespugliatore costa ora 6 €: tutti gli interventi che lo usano hanno prezzi non aggiornati, il bar compreso.
        var prezzi = anomalie.Where(x => x.Tipo == TipoAnomalia.PrezziNonAggiornati).SelectMany(x => x.InterventiIds).ToHashSet();
        Assert.Contains(t1, prezzi);
        Assert.Contains(bar, prezzi);

        // Stessi dati → stesse chiavi.
        Assert.Equal(chiavi, (await LeggiPeriodo(a)).Anomalie.Select(x => x.Chiave).ToHashSet());
        // L'azienda B vede solo le proprie (nessun intervento di A).
        var anomalieB = (await LeggiPeriodo(b)).Anomalie;
        Assert.DoesNotContain(anomalieB, x => x.InterventiIds.Intersect([t1, t2, dm, bar]).Any());
        Assert.Single(anomalieB, x => x.Tipo == TipoAnomalia.GiornataLunga);
    }

    [Fact]
    public async Task Ignora_nasconde_l_anomalia_ma_non_quelle_bloccanti()
    {
        var (_, a, _) = await PreparaAsync();
        await Registra(a, Lun3, cliente: a.Bar, indirizzo: a.BarInd);
        await _f.SeedAsync(db => db.Clienti.IgnoreQueryFilters().Where(c => c.Id == a.Bar)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.DaVerificare, true)));

        var chiave = $"GiornoSenzaOre:{a.OperatoreId}:2025-11-12";
        Assert.Equal(HttpStatusCode.NoContent, (await Post(a.Admin, Periodo(a.Id, $"/anomalie/{Uri.EscapeDataString(chiave)}/ignora"))).StatusCode);
        var p = await LeggiPeriodo(a);
        Assert.DoesNotContain(p.Anomalie, x => x.Chiave == chiave);
        Assert.Equal(1, p.AnomalieIgnorate);

        Assert.Equal(HttpStatusCode.NotFound, (await Post(a.Admin, Periodo(a.Id, "/anomalie/Inesistente:1/ignora"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await Post(a.Admin, Periodo(a.Id, $"/anomalie/{Uri.EscapeDataString($"ClienteDaVerificare:{a.Bar}")}/ignora"))).StatusCode);
    }

    [Fact]
    public void Festivita_nazionali_con_Pasqua()
    {
        Assert.Equal(new DateOnly(2025, 4, 20), FestivitaItaliane.Pasqua(2025));
        Assert.Equal(new DateOnly(2026, 4, 5), FestivitaItaliane.Pasqua(2026));
        Assert.Equal(new DateOnly(2024, 3, 31), FestivitaItaliane.Pasqua(2024));
        Assert.False(FestivitaItaliane.ELavorativo(new DateOnly(2026, 4, 6))); // Pasquetta
        Assert.False(FestivitaItaliane.ELavorativo(new DateOnly(2025, 12, 8))); // Immacolata, lunedì
        Assert.False(FestivitaItaliane.ELavorativo(new DateOnly(2026, 6, 2)));
        Assert.False(FestivitaItaliane.ELavorativo(new DateOnly(2025, 11, 15))); // sabato
        Assert.True(FestivitaItaliane.ELavorativo(new DateOnly(2025, 11, 12)));
    }

    // --- 5.4 Ricalcolo ---

    [Fact]
    public async Task Ricalcolo_simulazione_non_salva_applicazione_aggiorna_tutto()
    {
        var (_, a, b) = await PreparaAsync();
        var i1 = await Registra(a, Lun3);
        var i2 = await Registra(a, Mer12, minuti: 60);
        var ib = await Registra(b, Lun3);
        // Tariffa di Luca da 32 a 40 €/h.
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.Id == a.OperatoreId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CostoOrario, 40.00m)));
        Task<decimal> ImportiA() => _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().Where(x => x.AziendaId == a.Id)
            .SumAsync(x => x.ImportoTotale));

        var prima = await ImportiA();
        var r = await Post(a.Admin, Periodo(a.Id, "/ricalcola?simula=true"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var sim = await Leggi<RicalcoloMeseDto>(r);
        Assert.Equal(prima, sim.TotaleAttuale);
        Assert.Equal(prima + 16m + 8m, sim.TotaleNuovo);
        Assert.Equal([i1, i2], sim.Variazioni.Select(v => v.InterventoId).Order());
        var v1 = sim.Variazioni.Single(v => v.InterventoId == i1);
        Assert.Equal(v1.Prima + 16m, v1.Dopo);
        Assert.Equal(prima, await ImportiA());
        Assert.Contains((await LeggiPeriodo(a)).Anomalie, x => x.Tipo == TipoAnomalia.PrezziNonAggiornati);

        var applicato = await Leggi<RicalcoloMeseDto>(await Post(a.Admin, Periodo(a.Id, "/ricalcola")));
        Assert.Equal(sim.TotaleNuovo, applicato.TotaleNuovo);
        Assert.Equal(sim.TotaleNuovo, await ImportiA());
        var adm = (await a.Admin.GetFromJsonAsync<InterventoAdminDto>(Admin(a.Id, $"interventi/{i1}"), Json))!;
        Assert.Equal(40.00m, adm.Attivita.Single().TariffaApplicata);
        Assert.Equal(80.00m, adm.ImportoManodopera);
        Assert.Equal(a.AdminId, adm.ModificatoDaId);
        Assert.DoesNotContain((await LeggiPeriodo(a)).Anomalie, x => x.Tipo == TipoAnomalia.PrezziNonAggiornati);
        Assert.Empty((await Leggi<RicalcoloMeseDto>(await Post(a.Admin, Periodo(a.Id, "/ricalcola?simula=true")))).Variazioni);
        // L'intervento dell'azienda B non cambia.
        Assert.Equal(64.00m, (await b.Admin.GetFromJsonAsync<InterventoAdminDto>(Admin(b.Id, $"interventi/{ib}"), Json))!.ImportoManodopera);

        await Avvia(a);
        await Chiudi(a);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(a.Admin, Periodo(a.Id, "/ricalcola"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(a.Admin, Periodo(a.Id, "/ricalcola?simula=true"))).StatusCode);
    }


    // --- 5.5 Chiusura ---

    [Fact]
    public async Task Chiusura_bloccata_da_cliente_da_verificare_e_con_conferma_delle_anomalie()
    {
        var (_, a, _) = await PreparaAsync();
        await Registra(a, Lun3);
        await Registra(a, Mer12, cliente: a.Bar, indirizzo: a.BarInd);
        await _f.SeedAsync(db => db.Clienti.IgnoreQueryFilters().Where(c => c.Id == a.Bar)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.DaVerificare, true)));
        await Avvia(a);

        var r = await Post(a.Admin, Periodo(a.Id, "/chiudi"), new { confermaAnomalie = true });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("Completa i dati del cliente Bar Centrale", await Titolo(r));

        Assert.Equal(HttpStatusCode.OK, (await Post(a.Admin, Admin(a.Id, $"clienti/{a.Bar}/conferma"))).StatusCode);
        r = await Post(a.Admin, Periodo(a.Id, "/chiudi"), new { confermaAnomalie = false });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        var problema = await Leggi<JsonElement>(r);
        Assert.Equal(PeriodiEndpoints.AnomalieDaConfermare, problema.GetProperty("title").GetString());
        Assert.Contains(problema.GetProperty("anomalie").EnumerateArray(), x => x.GetProperty("tipo").GetString() == "GiornoSenzaOre");
        Assert.Equal(StatoPeriodo.InVerifica, (await LeggiPeriodo(a)).Stato);

        await Chiudi(a);
        var p = await LeggiPeriodo(a);
        Assert.Equal(StatoPeriodo.Chiuso, p.Stato);
        Assert.NotNull(p.ChiusoIl);
        Assert.Empty(p.Anomalie);
        Assert.Equal(2, p.ClientiDaFatturare);

        var salvati = await _f.LeggiAsync(db => db.ReportClientiMese.IgnoreQueryFilters().Where(x => x.AziendaId == a.Id).ToListAsync());
        Assert.Equal(2, salvati.Count);
        var giulia = salvati.Single(x => x.ClienteId == a.Cliente);
        Assert.Equal(120, giulia.Minuti);
        Assert.Equal(64.00m + 10.00m + 11.16m, giulia.Imponibile);
        Assert.Equal(22.00m, giulia.AliquotaIva);
        Assert.Equal(ReportClienteMese.CalcolaIva(giulia.Imponibile, 22m), giulia.Iva);
        Assert.Equal(giulia.Imponibile + giulia.Iva, giulia.Totale);
        Assert.All(salvati, x => Assert.Equal(StatoFatturazione.DaFatturare, x.StatoFatturazione));

        var anno = (await a.Admin.GetFromJsonAsync<List<MeseAnnoDto>>(Admin(a.Id, $"periodi?anno={Anno}"), Json))!;
        Assert.Equal(12, anno.Count);
        Assert.Equal(StatoPeriodo.Chiuso, anno[10].Stato);
        Assert.Equal(2, anno[10].ClientiDaFatturare);
        Assert.Equal(StatoPeriodo.Aperto, anno[9].Stato);
    }

    // --- 5.6 Report: coerenza dei totali e IVA ---

    [Fact]
    public void Iva_arrotondata_a_due_decimali()
    {
        Assert.Equal(271.60m, ReportClienteMese.CalcolaIva(1234.56m, 22m));
        Assert.Equal(1506.16m, 1234.56m + ReportClienteMese.CalcolaIva(1234.56m, 22m));
        Assert.Equal(0.11m, ReportClienteMese.CalcolaIva(0.50m, 22m)); // 0,11 (0,11 esatto)
        Assert.Equal(0.01m, ReportClienteMese.CalcolaIva(0.05m, 10m)); // 0,005 → 0,01
    }

    [Fact]
    public async Task Report_righe_uguali_all_imponibile_e_coerente_con_riepilogo_ed_excel()
    {
        var (_, a, _) = await PreparaAsync();
        await Registra(a, Lun3);
        await Registra(a, Lun3, dipendenteId: a.AdminId, minuti: 90);
        await Registra(a, Mer12, indirizzo: a.Rustico, mezzo: null, minuti: 45);
        await Registra(a, Mer12, cliente: a.Bar, indirizzo: a.BarInd, minuti: 60);

        var riepilogo = (await a.Admin.GetFromJsonAsync<RiepilogoClientiDto>(Periodo(a.Id, "/clienti"), Json))!;
        Assert.Equal(["Giulia Verdi", "Bar Centrale"], riepilogo.Clienti.Select(c => c.Nome));
        Assert.Equal(StatoPeriodo.Aperto, riepilogo.Stato);

        var report = (await a.Admin.GetFromJsonAsync<ReportCliente>(Periodo(a.Id, $"/clienti/{a.Cliente}"), Json))!;
        Assert.True(report.Provvisorio);
        Assert.Equal("Azienda A", report.Azienda.RagioneSociale[..9]);
        Assert.Equal(["Villa", "Rustico"], report.Indirizzi.Select(s => s.Etichetta));
        Assert.Equal(2, report.Indirizzi[0].Interventi.Count);
        var righe = report.Indirizzi.SelectMany(s => s.Interventi).Sum(i =>
            i.Attivita.Sum(x => x.Importo) + i.Attrezzature.Sum(x => x.Importo) + (i.Trasferta?.Importo ?? 0));
        var giulia = riepilogo.Clienti[0];
        Assert.Equal(giulia.Imponibile, righe);
        Assert.Equal(giulia.Imponibile, report.Imponibile);
        Assert.Equal(report.Indirizzi.Sum(s => s.Subtotale), report.Imponibile);
        Assert.Equal(report.Manodopera + report.Attrezzature + report.Trasferte, report.Imponibile);
        Assert.Equal(ReportClienteMese.CalcolaIva(report.Imponibile, 22m), report.Iva);
        Assert.Equal(giulia.Totale, report.Totale);
        Assert.Equal(255, report.PerAttivita.Sum(x => x.Minuti));
        Assert.Equal(2, report.PerDipendente.Count);

        var x = await a.Admin.GetAsync(Periodo(a.Id, "/excel"));
        Assert.Equal(HttpStatusCode.OK, x.StatusCode);
        Assert.Equal($"green-sheets_{Anno}-{Mese}.xlsx", x.Content.Headers.ContentDisposition!.FileNameStar ?? x.Content.Headers.ContentDisposition.FileName);
        using var wb = new XLWorkbook(await x.Content.ReadAsStreamAsync());
        var foglio = wb.Worksheet("Riepilogo");
        Assert.Equal("Giulia Verdi", foglio.Cell(2, 1).GetString());
        Assert.Equal(giulia.Imponibile, foglio.Cell(2, 11).GetValue<decimal>());
        Assert.Equal(giulia.Totale, foglio.Cell(2, 14).GetValue<decimal>());
        Assert.Equal("Totale", foglio.Cell(4, 1).GetString());
        Assert.Equal(riepilogo.Imponibile, foglio.Cell(4, 11).GetValue<decimal>());
        Assert.Equal(riepilogo.Totale, foglio.Cell(4, 14).GetValue<decimal>());
        var dettaglio = wb.Worksheet("Dettaglio");
        var importi = dettaglio.RowsUsed().Skip(1).Sum(row => row.Cell(10).GetValue<decimal>());
        Assert.Equal(riepilogo.Imponibile, importi);
    }

    // --- 5.7 Riapertura e richiusura con fattura emessa ---

    [Fact]
    public async Task Riapertura_conserva_il_fatturato_e_segnala_il_totale_cambiato()
    {
        var (_, a, _) = await PreparaAsync();
        await Registra(a, Lun3);
        await Registra(a, Mer12, cliente: a.Bar, indirizzo: a.BarInd);
        var fattura = Periodo(a.Id, $"/clienti/{a.Cliente}/fatturazione");

        // Mese non chiuso: 409.
        var r = await a.Admin.PutAsJsonAsync(fattura, new { stato = "Fatturato", numeroFattura = "45/2026", dataFattura = "2026-12-05" });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(PeriodiEndpoints.ChiudiPrimaIlMese, await Titolo(r));

        await Avvia(a);
        await Chiudi(a);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.Admin.PutAsJsonAsync(fattura, new { stato = "Fatturato" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.Admin.PutAsJsonAsync(fattura, new { stato = "Fatturato", numeroFattura = "45/2026" })).StatusCode);
        r = await a.Admin.PutAsJsonAsync(fattura, new { stato = "Fatturato", numeroFattura = "45/2026", dataFattura = "2026-12-05" });
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        var riga = await Leggi<RiepilogoClienteDto>(r);
        Assert.Equal(StatoFatturazione.Fatturato, riga.Fatturazione.Stato);
        Assert.Equal("45/2026", riga.Fatturazione.NumeroFattura);
        Assert.Equal(new DateOnly(2026, 12, 5), riga.Fatturazione.DataFattura);
        Assert.Equal(riga.Totale, riga.Fatturazione.TotaleFatturato);
        Assert.False(riga.Fatturazione.TotaleCambiato);
        // Il bar non va fatturato.
        Assert.Equal(HttpStatusCode.OK, (await a.Admin.PutAsJsonAsync(Periodo(a.Id, $"/clienti/{a.Bar}/fatturazione"),
            new { stato = "NonDaFatturare", note = "Garanzia" })).StatusCode);
        Assert.Equal(1, (await LeggiPeriodo(a)).ClientiFatturati);

        // Riapertura, nuovo intervento, richiusura.
        Assert.Equal(HttpStatusCode.OK, (await Post(a.Admin, Periodo(a.Id, "/riapri"), new { motivo = "Intervento dimenticato" })).StatusCode);
        await Registra(a, Mer12, dipendenteId: a.AdminId, minuti: 60);
        // Il bar non ha più interventi: era NonDaFatturare, la sua riga sparisce.
        var barId = await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().Where(x => x.ClienteId == a.Bar).Select(x => x.Id).SingleAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await a.Admin.DeleteAsync(Admin(a.Id, $"interventi/{barId}"))).StatusCode);
        await Chiudi(a);

        var riepilogo = (await a.Admin.GetFromJsonAsync<RiepilogoClientiDto>(Periodo(a.Id, "/clienti"), Json))!;
        var giulia = Assert.Single(riepilogo.Clienti);
        Assert.Equal(StatoFatturazione.Fatturato, giulia.Fatturazione.Stato);
        Assert.Equal("45/2026", giulia.Fatturazione.NumeroFattura);
        Assert.True(giulia.Fatturazione.TotaleCambiato);
        Assert.Equal(riga.Totale, giulia.Fatturazione.TotaleFatturato);
        Assert.True(giulia.Totale > riga.Totale);
        var anno = (await a.Admin.GetFromJsonAsync<List<MeseAnnoDto>>(Admin(a.Id, $"periodi?anno={Anno}"), Json))!;
        Assert.Equal(1, anno[10].ClientiTotaleCambiato);
    }

    // --- 5.8 PDF ---

    [Fact]
    public async Task Pdf_dettagliato_e_sintetico_non_vuoti_con_nome_corretto()
    {
        var (_, a, _) = await PreparaAsync();
        await Registra(a, Lun3);
        await Registra(a, Mer12, indirizzo: a.Rustico);

        foreach (var url in new[] { "/pdf", "/pdf?formato=dettagliato&nascondiTariffe=true", "/pdf?formato=sintetico" })
        {
            var r = await a.Admin.GetAsync(Periodo(a.Id, $"/clienti/{a.Cliente}{url}"));
            Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
            Assert.Equal("application/pdf", r.Content.Headers.ContentType!.MediaType);
            Assert.Equal($"green-sheets_{Anno}-{Mese}_Giulia-Verdi.pdf",
                r.Content.Headers.ContentDisposition!.FileNameStar ?? r.Content.Headers.ContentDisposition.FileName);
            var bytes = await r.Content.ReadAsByteArrayAsync();
            Assert.True(bytes.Length > 1000);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await a.Admin.GetAsync(Periodo(a.Id, $"/clienti/{a.Cliente}/pdf?formato=altro"))).StatusCode);
        // Cliente senza interventi nel mese.
        Assert.Equal(HttpStatusCode.NotFound, (await a.Admin.GetAsync(Periodo(a.Id, $"/clienti/{a.Bar}/pdf"))).StatusCode);
    }

    [Fact]
    public void Nomi_dei_file()
    {
        Assert.Equal("green-sheets_2026-11_Giulia-Verdi.pdf", NomiFile.Pdf(2026, 11, "Giulia Verdi"));
        Assert.Equal("green-sheets_2026-03_Caffe-Nicolo-S-r-l.pdf", NomiFile.Pdf(2026, 3, "Caffè Nicolò S.r.l."));
        Assert.Equal("green-sheets_2026-11.xlsx", NomiFile.Excel(2026, 11));
    }

    // --- 5.9 Ruoli ---

    [Fact]
    public async Task Operatore_su_tutti_gli_endpoint_admin_periodi_riceve_403()
    {
        var (_, a, _) = await PreparaAsync();
        var op = a.Operatore;
        var risposte = new List<HttpResponseMessage>
        {
            await op.GetAsync(Admin(a.Id, $"periodi?anno={Anno}")),
            await op.GetAsync(Periodo(a.Id)),
            await Post(op, Periodo(a.Id, "/avvia-verifica")),
            await Post(op, Periodo(a.Id, "/riapri-modifiche")),
            await Post(op, Periodo(a.Id, "/chiudi"), new { confermaAnomalie = true }),
            await Post(op, Periodo(a.Id, "/riapri"), new { motivo = "x" }),
            await Post(op, Periodo(a.Id, "/anomalie/GiornoSenzaOre:1:2025-11-12/ignora")),
            await Post(op, Periodo(a.Id, "/ricalcola?simula=true")),
            await Post(op, Periodo(a.Id, "/ricalcola")),
            await op.GetAsync(Periodo(a.Id, "/clienti")),
            await op.GetAsync(Periodo(a.Id, $"/clienti/{a.Cliente}")),
            await op.GetAsync(Periodo(a.Id, $"/clienti/{a.Cliente}/pdf")),
            await op.GetAsync(Periodo(a.Id, "/excel")),
            await op.PutAsJsonAsync(Periodo(a.Id, $"/clienti/{a.Cliente}/fatturazione"), new { stato = "NonDaFatturare" }),
        };
        Assert.All(risposte, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal(StatoPeriodo.Aperto, (await LeggiPeriodo(a)).Stato);
    }

    // --- 5.11 Isolamento ---

    [Fact]
    public async Task Stati_report_e_pdf_limitati_all_azienda_corrente()
    {
        var (_, a, b) = await PreparaAsync();
        await Registra(a, Lun3);
        await Registra(b, Lun3, minuti: 60);
        await Avvia(a);
        await Chiudi(a);

        // Novembre di B resta aperto e modificabile.
        Assert.Equal(StatoPeriodo.Aperto, (await LeggiPeriodo(b)).Stato);
        Assert.Equal(HttpStatusCode.Created, (await b.Operatore.PostAsJsonAsync(Op(b.Id, "interventi"), Corpo(b, Mer12))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await a.Operatore.PostAsJsonAsync(Op(a.Id, "interventi"), Corpo(a, Mer12))).StatusCode);

        // Riepilogo: solo i clienti e gli interventi della propria azienda.
        var rb = (await b.Admin.GetFromJsonAsync<RiepilogoClientiDto>(Periodo(b.Id, "/clienti"), Json))!;
        Assert.Equal(180, rb.Minuti);
        Assert.Equal([b.Cliente], rb.Clienti.Select(c => c.ClienteId));
        var ra = (await a.Admin.GetFromJsonAsync<RiepilogoClientiDto>(Periodo(a.Id, "/clienti"), Json))!;
        Assert.Equal([a.Cliente], ra.Clienti.Select(c => c.ClienteId));

        // Report, PDF e fatturazione di un cliente di A chiesti dall'azienda B: 404.
        Assert.Equal(HttpStatusCode.NotFound, (await b.Admin.GetAsync(Periodo(b.Id, $"/clienti/{a.Cliente}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Admin.GetAsync(Periodo(b.Id, $"/clienti/{a.Cliente}/pdf"))).StatusCode);
        // L'amministratore di B non è dipendente di A: 404 sulle rotte di A.
        Assert.Equal(HttpStatusCode.NotFound, (await b.Admin.GetAsync(Periodo(a.Id, $"/clienti/{a.Cliente}"))).StatusCode);

        // Excel di B senza clienti di A.
        using var wb = new XLWorkbook(await (await b.Admin.GetAsync(Periodo(b.Id, "/excel"))).Content.ReadAsStreamAsync());
        Assert.Equal("Giulia Verdi", wb.Worksheet("Riepilogo").Cell(2, 1).GetString());
        Assert.Equal(rb.Imponibile, wb.Worksheet("Riepilogo").Cell(2, 11).GetValue<decimal>());
        Assert.Equal("Totale", wb.Worksheet("Riepilogo").Cell(3, 1).GetString());
    }
}
