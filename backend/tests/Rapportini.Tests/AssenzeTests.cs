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

/// <summary>add-assenze-ore-paghe: assenze, avvisi sugli interventi, GiornoSenzaOre e prospetto ore per le paghe.</summary>
[Collection("pg")]
public class AssenzeTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    public async Task InitializeAsync() => _f = await AppFactory.CreaAsync(pg);
    public async Task DisposeAsync() => await _f.DisposeAsync();

    // Novembre 2025: lun 3 … ven 7, mer 12, gio 13; sabato 1 è Ognissanti.
    private const int Anno = 2025;
    private const int Mese = 11;
    private static readonly DateOnly Lun3 = new(2025, 11, 3);

    private static string Admin(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/admin/{percorso}";
    private static string Op(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;
    private static async Task<string?> Titolo(HttpResponseMessage r) => (await Leggi<JsonElement>(r)).GetProperty("title").GetString();

    /// <summary>Azienda A: amministratore, Luca (operatore) e il collega Marco; azienda B con i suoi due dipendenti.</summary>
    private sealed record Scenario(DueAziende D, int A, int B, HttpClient AdminA, HttpClient Luca, int LucaId, HttpClient Marco,
        int MarcoId, int AdminAId, HttpClient AdminB, int OperatoreBId, int Tosatura, int Cliente, int Villa);

    private async Task<Scenario> PreparaAsync()
    {
        var d = await _f.CreaDueAziendeAsync();
        var marco = $"marco-{Guid.NewGuid():N}@test.it";
        await _f.SeedAsync(async db =>
        {
            var m = AppFactory.NuovoDipendente(d.AziendaA, marco);
            m.Nome = "Marco";
            db.Dipendenti.Add(m);
            await db.SaveChangesAsync();
            await db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CostoOrario, 32.00m));
        });
        var ids = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB).ToDictionaryAsync(x => x.Email, x => x.Id));

        var admin = d.AdminA();
        var r = await admin.PostAsJsonAsync(Admin(d.AziendaA, "tipi-attivita"), new { nome = "Tosatura prato" });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        var tosatura = (await Leggi<JsonElement>(r)).GetProperty("id").GetInt32();
        r = await admin.PostAsJsonAsync(Admin(d.AziendaA, "clienti"), new
        {
            tipo = "Privato", nome = "Giulia Verdi",
            indirizzi = new object[] { new { etichetta = "Villa", via = "Via Roma 12", cap = "20900", comune = "Monza", provincia = "MB", predefinito = true } },
        });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        var cliente = await Leggi<ClienteDto>(r);

        return new Scenario(d, d.AziendaA, d.AziendaB, admin, d.OperatoreA(), ids[d.EmailOperatoreA],
            _f.Client("uid-" + marco, marco), ids[marco], ids[d.EmailAdminA], d.AdminB(), ids[d.EmailOperatoreB],
            tosatura, cliente.Id, cliente.Indirizzi[0].Id);
    }

    private static object Assenza(DateOnly dal, string tipo = "Ferie", bool giornataIntera = true, int? minuti = null,
        DateOnly? al = null, int? dipendenteId = null, string? note = null) => new
    {
        dipendenteId, dal = dal.ToString("yyyy-MM-dd"), al = al?.ToString("yyyy-MM-dd"), tipo, giornataIntera, minuti, note,
    };

    private static async Task<List<AssenzaDto>> Crea(HttpClient c, string url, object corpo)
    {
        var r = await c.PostAsJsonAsync(url, corpo);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<List<AssenzaDto>>(r);
    }

    private static object Intervento(Scenario s, DateOnly data, int minuti, int? dipendenteId = null) => new
    {
        dipendenteId, data = data.ToString("yyyy-MM-dd"), clienteId = s.Cliente, indirizzoClienteId = s.Villa, mezzoId = (int?)null,
        attivita = new object[] { new { tipoAttivitaId = s.Tosatura, minuti } },
    };

    private static async Task<InterventoDto> Registra(Scenario s, HttpClient c, DateOnly data, int minuti)
    {
        var r = await c.PostAsJsonAsync(Op(s.A, "interventi"), Intervento(s, data, minuti));
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<InterventoDto>(r);
    }

    private static Task<HttpResponseMessage> Periodo(Scenario s, string azione, object? corpo = null)
        => s.AdminA.PostAsJsonAsync(Admin(s.A, $"periodi/{Anno}/{Mese}/{azione}"), corpo ?? new { });

    // --- 3.1 Assenza altrui e regole di stato del mese ---

    [Fact]
    public async Task Operatore_registra_le_proprie_assenze_e_non_vede_quelle_altrui()
    {
        var s = await PreparaAsync();
        // Il dipendenteId inviato dall'operatore è ignorato: l'assenza è sempre sua.
        var maltempo = Assert.Single(await Crea(s.Luca, Op(s.A, "assenze"), Assenza(Lun3, "Maltempo", dipendenteId: s.MarcoId)));
        Assert.Equal(s.LucaId, maltempo.DipendenteId);
        Assert.Equal(TipoAssenza.Maltempo, maltempo.Tipo);
        Assert.True(maltempo.GiornataIntera);
        Assert.Null(maltempo.Minuti);

        var mie = await s.Luca.GetFromJsonAsync<List<AssenzaDto>>(Op(s.A, "assenze?dal=2025-11-01&al=2025-11-30"), Json);
        Assert.Equal([maltempo.Id], mie!.Select(x => x.Id));

        // Il collega: non la vede né la tocca.
        Assert.Empty((await s.Marco.GetFromJsonAsync<List<AssenzaDto>>(Op(s.A, "assenze?dal=2025-11-01&al=2025-11-30"), Json))!);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Marco.GetAsync(Op(s.A, $"assenze/{maltempo.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.Marco.PutAsJsonAsync(Op(s.A, $"assenze/{maltempo.Id}"), Assenza(Lun3, "Malattia"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Marco.DeleteAsync(Op(s.A, $"assenze/{maltempo.Id}"))).StatusCode);

        // Validazioni: a ore senza minuti, minuti fuori passo, tipo sconosciuto; giornata intera già presente.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await s.Luca.PostAsJsonAsync(Op(s.A, "assenze"), Assenza(Lun3.AddDays(1), "Permesso", giornataIntera: false))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await s.Luca.PostAsJsonAsync(Op(s.A, "assenze"), Assenza(Lun3.AddDays(1), "Permesso", giornataIntera: false, minuti: 50))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await s.Luca.PostAsJsonAsync(Op(s.A, "assenze"), Assenza(Lun3.AddDays(1), "Vacanza"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await s.Luca.PostAsJsonAsync(Op(s.A, "assenze"), Assenza(Lun3, "Permesso", giornataIntera: false, minuti: 120))).StatusCode);

        // Modifica ed eliminazione delle proprie.
        var r = await s.Luca.PutAsJsonAsync(Op(s.A, $"assenze/{maltempo.Id}"), Assenza(Lun3, "Permesso", giornataIntera: false, minuti: 120, note: " dentista "));
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        var permesso = await Leggi<AssenzaDto>(r);
        Assert.Equal((TipoAssenza.Permesso, false, (int?)120, "dentista"), (permesso.Tipo, permesso.GiornataIntera, permesso.Minuti, permesso.Note));
        Assert.Equal(HttpStatusCode.NoContent, (await s.Luca.DeleteAsync(Op(s.A, $"assenze/{maltempo.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Luca.GetAsync(Op(s.A, $"assenze/{maltempo.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Amministratore_registra_per_un_dipendente_della_propria_azienda()
    {
        var s = await PreparaAsync();
        var a = Assert.Single(await Crea(s.AdminA, Admin(s.A, "assenze"), Assenza(Lun3, "Malattia", dipendenteId: s.LucaId)));
        Assert.Equal(s.LucaId, a.DipendenteId);
        Assert.Equal(HttpStatusCode.BadRequest, (await s.AdminA.PostAsJsonAsync(Admin(s.A, "assenze"), Assenza(Lun3.AddDays(1)))).StatusCode);

        // Dipendente di un'altra azienda: 400.
        var r = await s.AdminA.PostAsJsonAsync(Admin(s.A, "assenze"), Assenza(Lun3, dipendenteId: s.OperatoreBId));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True((await Leggi<JsonElement>(r)).GetProperty("errors").TryGetProperty("dipendenteId", out _));

        // L'operatore non usa l'area amministrativa.
        Assert.Equal(HttpStatusCode.Forbidden, (await s.Luca.PostAsJsonAsync(Admin(s.A, "assenze"), Assenza(Lun3, dipendenteId: s.LucaId))).StatusCode);
    }

    [Theory]
    [InlineData(StatoPeriodo.Aperto, true, true)]
    [InlineData(StatoPeriodo.InVerifica, false, true)]
    [InlineData(StatoPeriodo.Chiuso, false, false)]
    public async Task Modifiche_per_stato_del_mese_e_ruolo(StatoPeriodo stato, bool operatore, bool amministratore)
    {
        var s = await PreparaAsync();
        var propria = Assert.Single(await Crea(s.Luca, Op(s.A, "assenze"), Assenza(Lun3)));
        var perElimina = Assert.Single(await Crea(s.Luca, Op(s.A, "assenze"), Assenza(Lun3.AddDays(1))));
        if (stato >= StatoPeriodo.InVerifica) Assert.Equal(HttpStatusCode.OK, (await Periodo(s, "avvia-verifica")).StatusCode);
        if (stato == StatoPeriodo.Chiuso) Assert.Equal(HttpStatusCode.OK, (await Periodo(s, "chiudi", new { confermaAnomalie = true })).StatusCode);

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

        await Verifica(await s.Luca.PostAsJsonAsync(Op(s.A, "assenze"), Assenza(Lun3.AddDays(2))), operatore, HttpStatusCode.Created);
        await Verifica(await s.Luca.PutAsJsonAsync(Op(s.A, $"assenze/{propria.Id}"), Assenza(Lun3, "Malattia")), operatore, HttpStatusCode.OK);
        await Verifica(await s.Luca.DeleteAsync(Op(s.A, $"assenze/{perElimina.Id}")), operatore, HttpStatusCode.NoContent);

        atteso = RegolePeriodo.Chiuso;
        await Verifica(await s.AdminA.PostAsJsonAsync(Admin(s.A, "assenze"), Assenza(Lun3.AddDays(3), dipendenteId: s.MarcoId)),
            amministratore, HttpStatusCode.Created);
        await Verifica(await s.AdminA.PutAsJsonAsync(Admin(s.A, $"assenze/{propria.Id}"), Assenza(Lun3, "Maltempo")), amministratore, HttpStatusCode.OK);
        await Verifica(await s.AdminA.DeleteAsync(Admin(s.A, $"assenze/{propria.Id}")), amministratore, HttpStatusCode.NoContent);
    }

    // --- 3.2 Intervallo ---

    [Fact]
    public async Task Intervallo_di_ferie_salta_fine_settimana_e_festivi()
    {
        var s = await PreparaAsync();
        // 22-31/12/2025: 25 e 26 festivi, 27 e 28 fine settimana.
        var ferie = await Crea(s.AdminA, Admin(s.A, "assenze"),
            Assenza(new DateOnly(2025, 12, 22), al: new DateOnly(2025, 12, 31), dipendenteId: s.LucaId));
        Assert.Equal([22, 23, 24, 29, 30, 31], ferie.Select(x => x.Data.Day));
        Assert.All(ferie, x => Assert.True(x.GiornataIntera && x.Tipo == TipoAssenza.Ferie && x.DipendenteId == s.LucaId));

        // Sovrapposizione: tutto o niente.
        var r = await s.AdminA.PostAsJsonAsync(Admin(s.A, "assenze"),
            Assenza(new DateOnly(2025, 12, 19), al: new DateOnly(2025, 12, 23), dipendenteId: s.LucaId));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(6, await _f.LeggiAsync(db => db.Assenze.IgnoreQueryFilters().CountAsync(x => x.DipendenteId == s.LucaId)));

        // Solo fine settimana: nessun giorno da registrare. Un giorno singolo festivo invece si registra.
        Assert.Equal(HttpStatusCode.BadRequest, (await s.Luca.PostAsJsonAsync(Op(s.A, "assenze"),
            Assenza(new DateOnly(2025, 12, 27), al: new DateOnly(2025, 12, 28)))).StatusCode);
        Assert.Single(await Crea(s.Luca, Op(s.A, "assenze"), Assenza(new DateOnly(2025, 12, 27), "Altro")));

        // In modifica si cambia un giorno alla volta.
        Assert.Equal(HttpStatusCode.BadRequest, (await s.AdminA.PutAsJsonAsync(Admin(s.A, $"assenze/{ferie[0].Id}"),
            Assenza(new DateOnly(2025, 12, 22), al: new DateOnly(2025, 12, 23)))).StatusCode);
    }

    // --- Interventi e assenze nello stesso giorno ---

    [Fact]
    public async Task Intervento_in_un_giorno_di_assenza_avvisa_ma_salva()
    {
        var s = await PreparaAsync();
        await Crea(s.Luca, Op(s.A, "assenze"), Assenza(Lun3, "Maltempo"));
        var i = await Registra(s, s.Luca, Lun3, 60);
        Assert.Contains(InterventiEndpoints.AvvisoAssenza, i.Avvisi);
        var elenco = await s.Luca.GetFromJsonAsync<List<InterventoDto>>(Op(s.A, "interventi?dal=2025-11-03&al=2025-11-04"), Json);
        Assert.Contains(InterventiEndpoints.AvvisoAssenza, Assert.Single(elenco!).Avvisi);
        var pagina = await s.AdminA.GetFromJsonAsync<PaginaInterventiDto>(Admin(s.A, $"interventi?anno={Anno}&mese={Mese}"), Json);
        Assert.Contains(InterventiEndpoints.AvvisoAssenza, Assert.Single(pagina!.Elementi).Avvisi);

        // Permesso di 2 h e 6 h di lavoro: entrambi salvati, nessun avviso di assenza.
        await Crea(s.Luca, Op(s.A, "assenze"), Assenza(Lun3.AddDays(1), "Permesso", giornataIntera: false, minuti: 120));
        var lavoro = await Registra(s, s.Luca, Lun3.AddDays(1), 360);
        Assert.DoesNotContain(InterventiEndpoints.AvvisoAssenza, lavoro.Avvisi);
    }

    // --- future-timesheets: assenze pianificate nel futuro ---

    private static readonly DateOnly OggiIt =
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome")).DateTime);

    /// <summary>Primo lunedì del mese successivo la cui settimana lavorativa (lun-ven) non ha festivi.</summary>
    private static DateOnly LunediFuturo()
    {
        var d = new DateOnly(OggiIt.Year, OggiIt.Month, 1).AddMonths(1);
        while (d.DayOfWeek != DayOfWeek.Monday) d = d.AddDays(1);
        while (Enumerable.Range(0, 5).Any(i => FestivitaItaliane.EFestivo(d.AddDays(i)))) d = d.AddDays(7);
        return d;
    }

    private static string Intervallo(DateOnly dal, DateOnly al) => $"assenze?dal={dal:yyyy-MM-dd}&al={al:yyyy-MM-dd}";

    [Fact]
    public async Task Assenze_future_senza_limite_modificabili_ed_eliminabili()
    {
        var s = await PreparaAsync();
        var lun = LunediFuturo();
        var ven = lun.AddDays(4);

        // Ferie lunedì-venerdì del mese successivo: una assenza per giorno lavorativo.
        var ferie = await Crea(s.Luca, Op(s.A, "assenze"), Assenza(lun, al: ven));
        Assert.Equal(Enumerable.Range(0, 5).Select(i => lun.AddDays(i)), ferie.Select(x => x.Data));
        Assert.All(ferie, x => Assert.True(x.GiornataIntera && x.Tipo == TipoAssenza.Ferie && x.DipendenteId == s.LucaId));

        // Permesso di 2 h fra 14 mesi (primo giorno lavorativo utile).
        var lontano = OggiIt.AddMonths(14);
        while (!FestivitaItaliane.ELavorativo(lontano)) lontano = lontano.AddDays(1);
        var permesso = Assert.Single(await Crea(s.Luca, Op(s.A, "assenze"), Assenza(lontano, "Permesso", giornataIntera: false, minuti: 120)));
        Assert.Equal((lontano, 120), (permesso.Data, permesso.Minuti));

        // Lettura con intervallo futuro: solo le proprie.
        var lette = await s.Luca.GetFromJsonAsync<List<AssenzaDto>>(Op(s.A, Intervallo(lun, ven)), Json);
        Assert.Equal(ferie.Select(x => x.Id).Order(), lette!.Select(x => x.Id).Order());
        Assert.Empty((await s.Marco.GetFromJsonAsync<List<AssenzaDto>>(Op(s.A, Intervallo(lun, ven)), Json))!);

        // Modifica (permesso a 3 h) ed eliminazione.
        var r = await s.Luca.PutAsJsonAsync(Op(s.A, $"assenze/{permesso.Id}"), Assenza(lontano, "Permesso", giornataIntera: false, minuti: 180));
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        Assert.Equal(180, (await Leggi<AssenzaDto>(r)).Minuti);
        Assert.Equal(HttpStatusCode.NoContent, (await s.Luca.DeleteAsync(Op(s.A, $"assenze/{ferie[0].Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Luca.GetAsync(Op(s.A, $"assenze/{ferie[0].Id}"))).StatusCode);
        var dopo = await s.Luca.GetFromJsonAsync<List<AssenzaDto>>(Op(s.A, Intervallo(lun, ven)), Json);
        Assert.Equal(4, dopo!.Count);
    }

    [Fact]
    public async Task Assenze_future_isolate_per_collega_azienda_e_utente_estraneo()
    {
        var s = await PreparaAsync();
        var lun = LunediFuturo();
        var a = Assert.Single(await Crea(s.Luca, Op(s.A, "assenze"), Assenza(lun)));

        // Operatore su assenza futura di un collega: 404.
        Assert.Equal(HttpStatusCode.NotFound, (await s.Marco.GetAsync(Op(s.A, $"assenze/{a.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.Marco.PutAsJsonAsync(Op(s.A, $"assenze/{a.Id}"), Assenza(lun, "Malattia"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Marco.DeleteAsync(Op(s.A, $"assenze/{a.Id}"))).StatusCode);

        // Amministratore A con un dipendente dell'azienda B: 400.
        var r = await s.AdminA.PostAsJsonAsync(Admin(s.A, "assenze"), Assenza(lun.AddDays(1), dipendenteId: s.OperatoreBId));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True((await Leggi<JsonElement>(r)).GetProperty("errors").TryGetProperty("dipendenteId", out _));

        // Utente non dipendente dell'azienda A: 404.
        var estraneo = s.D.OperatoreB();
        Assert.Equal(HttpStatusCode.NotFound, (await estraneo.GetAsync(Op(s.A, Intervallo(lun, lun)))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await estraneo.PostAsJsonAsync(Op(s.A, "assenze"), Assenza(lun.AddDays(2)))).StatusCode);
    }

    [Fact]
    public async Task Mese_futuro_senza_periodo_e_modificabile_e_in_verifica_blocca_l_operatore()
    {
        var s = await PreparaAsync();
        var lun = LunediFuturo();
        var (anno, mese) = (lun.Year, lun.Month);

        var stato = await s.Luca.GetFromJsonAsync<StatoMeseDto>(Op(s.A, $"periodi/{anno}/{mese}"), Json);
        Assert.Equal((StatoPeriodo.Aperto, true), (stato!.Stato, stato.Modificabile));

        var r = await s.AdminA.PostAsJsonAsync(Admin(s.A, $"periodi/{anno}/{mese}/avvia-verifica"), new { });
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        stato = await s.Luca.GetFromJsonAsync<StatoMeseDto>(Op(s.A, $"periodi/{anno}/{mese}"), Json);
        Assert.Equal((StatoPeriodo.InVerifica, false), (stato!.Stato, stato.Modificabile));

        r = await s.Luca.PostAsJsonAsync(Op(s.A, "assenze"), Assenza(lun));
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(RegolePeriodo.InVerificaOperatore, await Titolo(r));
    }

    // --- 3.3 GiornoSenzaOre ---

    [Fact]
    public async Task Giorno_senza_ore_escluso_con_ferie_ma_non_con_solo_permesso()
    {
        var s = await PreparaAsync();
        await Crea(s.AdminA, Admin(s.A, "assenze"), Assenza(new DateOnly(2025, 11, 12), dipendenteId: s.MarcoId));
        await Crea(s.AdminA, Admin(s.A, "assenze"), Assenza(new DateOnly(2025, 11, 13), "Permesso", false, 120, dipendenteId: s.MarcoId));

        var p = await s.AdminA.GetFromJsonAsync<PeriodoDto>(Admin(s.A, $"periodi/{Anno}/{Mese}"), Json);
        var chiavi = p!.Anomalie.Select(x => x.Chiave).ToHashSet();
        Assert.DoesNotContain($"GiornoSenzaOre:{s.MarcoId}:2025-11-12", chiavi);
        Assert.Contains($"GiornoSenzaOre:{s.MarcoId}:2025-11-13", chiavi);
        Assert.Contains($"GiornoSenzaOre:{s.LucaId}:2025-11-12", chiavi);
    }

    // --- 3.5 Isolamento ---

    [Fact]
    public async Task Assenze_e_prospetto_limitati_all_azienda_corrente()
    {
        var s = await PreparaAsync();
        var a = Assert.Single(await Crea(s.Luca, Op(s.A, "assenze"), Assenza(Lun3)));
        var b = Assert.Single(await Crea(s.D.OperatoreB(), Op(s.B, "assenze"), Assenza(Lun3, "Malattia")));

        var elencoB = await s.AdminB.GetFromJsonAsync<List<AssenzaDto>>(Admin(s.B, "assenze?dal=2025-11-01&al=2025-11-30"), Json);
        Assert.Equal([b.Id], elencoB!.Select(x => x.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await s.AdminB.GetAsync(Admin(s.B, $"assenze/{a.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.AdminB.DeleteAsync(Admin(s.B, $"assenze/{a.Id}"))).StatusCode);
        // Rotte di un'azienda di cui non si è dipendenti: 404.
        Assert.Equal(HttpStatusCode.NotFound, (await s.Luca.GetAsync(Op(s.B, "assenze"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.AdminA.GetAsync(Admin(s.B, $"prospetto-ore?anno={Anno}&mese={Mese}"))).StatusCode);

        var prospettoB = await s.AdminB.GetFromJsonAsync<ProspettoOreDto>(Admin(s.B, $"prospetto-ore?anno={Anno}&mese={Mese}"), Json);
        Assert.DoesNotContain(prospettoB!.Dipendenti, d => d.Id == s.LucaId || d.Id == s.MarcoId);
        Assert.Equal(8 * 60, prospettoB.Totali.Assenze.Single(x => x.Tipo == TipoAssenza.Malattia).Minuti);
        Assert.Equal(0, prospettoB.Totali.Assenze.Single(x => x.Tipo == TipoAssenza.Ferie).Minuti);

        // Il prospetto è solo per l'amministratore.
        Assert.Equal(HttpStatusCode.Forbidden, (await s.Luca.GetAsync(Admin(s.A, $"prospetto-ore?anno={Anno}&mese={Mese}"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.Luca.GetAsync(Admin(s.A, $"prospetto-ore/excel?anno={Anno}&mese={Mese}"))).StatusCode);
    }

    // --- 3.4 Prospetto ---

    [Fact]
    public async Task Prospetto_con_totali_coerenti_ed_export_senza_importi()
    {
        var s = await PreparaAsync();
        // Giornata di 7,5 ore: un'assenza a giornata intera vale 450 minuti.
        var imp = (await s.AdminA.GetFromJsonAsync<ImpostazioniDto>(Admin(s.A, "impostazioni"), Json))!;
        Assert.Equal(8m, imp.OreGiornata);
        Assert.Equal(HttpStatusCode.BadRequest, (await s.AdminA.PutAsJsonAsync(Admin(s.A, "impostazioni"), imp with { OreGiornata = 25m })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await s.AdminA.PutAsJsonAsync(Admin(s.A, "impostazioni"), imp with { OreGiornata = 7.5m })).StatusCode);

        await Registra(s, s.Luca, Lun3, 120);
        await Registra(s, s.Luca, Lun3, 90);
        await Crea(s.Luca, Op(s.A, "assenze"), Assenza(Lun3.AddDays(1), "Permesso", false, 120));
        await Registra(s, s.Luca, Lun3.AddDays(1), 360);
        await Crea(s.Luca, Op(s.A, "assenze"), Assenza(Lun3.AddDays(2), "Ferie"));
        await Crea(s.Luca, Op(s.A, "assenze"), Assenza(Lun3.AddDays(3), "Maltempo"));
        await Registra(s, s.Marco, Lun3, 240);
        await Crea(s.Marco, Op(s.A, "assenze"), Assenza(Lun3.AddDays(4), "Malattia"));

        var p = (await s.AdminA.GetFromJsonAsync<ProspettoOreDto>(Admin(s.A, $"prospetto-ore?anno={Anno}&mese={Mese}"), Json))!;
        Assert.Equal(30, p.Giorni.Count);
        Assert.False(p.Giorni[0].Lavorativo); // Ognissanti
        Assert.True(p.Giorni[2].Lavorativo);
        // Una riga per chi registra le ore (amministratore compreso), ognuna con una cella per giorno.
        Assert.Equal(new[] { s.AdminAId, s.LucaId, s.MarcoId }.Order(), p.Dipendenti.Select(d => d.Id).Order());
        Assert.All(p.Dipendenti, d => Assert.Equal(30, d.Celle.Count));

        var luca = p.Dipendenti.Single(d => d.Id == s.LucaId);
        Assert.Equal(210, luca.Celle[2].MinutiLavorati);
        Assert.Equal((360, TipoAssenza.Permesso, 120), (luca.Celle[3].MinutiLavorati, luca.Celle[3].Assenze.Single().Tipo, luca.Celle[3].Assenze.Single().Minuti));
        Assert.Equal(new AssenzaOreDto(TipoAssenza.Ferie, 450), luca.Celle[4].Assenze.Single());
        Assert.Equal(new AssenzaOreDto(TipoAssenza.Maltempo, 450), luca.Celle[5].Assenze.Single());
        Assert.Equal(570, luca.Totali.MinutiLavorati);
        int Tipo(TotaliOreDto t, TipoAssenza x) => t.Assenze.Single(a => a.Tipo == x).Minuti;
        Assert.Equal((120, 450, 450, 0), (Tipo(luca.Totali, TipoAssenza.Permesso), Tipo(luca.Totali, TipoAssenza.Ferie),
            Tipo(luca.Totali, TipoAssenza.Maltempo), Tipo(luca.Totali, TipoAssenza.Malattia)));
        Assert.Equal(570 + 120 + 450 + 450, luca.Totali.MinutiTotali);
        Assert.Equal(Enum.GetValues<TipoAssenza>(), luca.Totali.Assenze.Select(a => a.Tipo));

        // Totali per colonna e del mese coerenti con le righe.
        Assert.Equal(210 + 240, p.TotaliGiorni[2].MinutiLavorati);
        Assert.Equal(p.Dipendenti.Sum(d => d.Totali.MinutiLavorati), p.Totali.MinutiLavorati);
        Assert.Equal(570 + 240, p.Totali.MinutiLavorati);
        Assert.Equal(450, Tipo(p.Totali, TipoAssenza.Malattia));
        Assert.Equal(p.TotaliGiorni.Sum(t => t.MinutiTotali), p.Totali.MinutiTotali);
        // Nessun dato economico nella risposta.
        var json = await s.AdminA.GetStringAsync(Admin(s.A, $"prospetto-ore?anno={Anno}&mese={Mese}"));
        Assert.DoesNotContain("importo", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("costo", json, StringComparison.OrdinalIgnoreCase);

        // Export.
        var r = await s.AdminA.GetAsync(Admin(s.A, $"prospetto-ore/excel?anno={Anno}&mese={Mese}"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("Ore_2025-11.xlsx", r.Content.Headers.ContentDisposition?.FileNameStar ?? r.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        using var wb = new XLWorkbook(new MemoryStream(await r.Content.ReadAsByteArrayAsync()));
        var ws = Assert.Single(wb.Worksheets);
        var colTotale = 3 + 30;
        Assert.Equal("Totale", ws.Cell(1, colTotale).GetString());
        decimal Valore(string dipendente, string voce, int colonna)
        {
            var c = ws.RowsUsed().Single(x => x.Cell(1).GetString() == dipendente && x.Cell(2).GetString() == voce).Cell(colonna);
            return c.IsEmpty() ? 0m : (decimal)c.GetDouble();
        }
        // Blocco "Tutti": 9,5 h di Luca + 4 h di Marco; lunedì 3 (colonna 5) 3,5 + 4 h; le ferie di Luca valgono 7,5 h.
        Assert.Equal(13.5m, Valore("Tutti", "Lavorate", colTotale));
        Assert.Equal(7.5m, Valore("Tutti", "Lavorate", 5));
        Assert.Equal(7.5m, Valore("Tutti", "Ferie", colTotale));
        Assert.Equal(2m, Valore("Tutti", "Permesso", 6));
        Assert.Equal(p.Totali.MinutiTotali / 60m, Valore("Tutti", "Totale", colTotale));
        // Il blocco di Marco ha solo le voci presenti: lavorate, malattia, totale.
        Assert.Equal(["Lavorate", "Malattia", "Totale"],
            ws.RowsUsed().Where(x => x.Cell(1).GetString() == "Marco Cognome").Select(x => x.Cell(2).GetString()));
        Assert.Equal(4m, Valore("Marco Cognome", "Lavorate", colTotale));
        // Nessun importo: nessuna intestazione economica, nessun formato valuta.
        Assert.DoesNotContain(ws.CellsUsed(), c => c.GetString().Contains("Importo", StringComparison.OrdinalIgnoreCase)
            || c.GetString().Contains('€') || c.Style.NumberFormat.Format.Contains('€'));
    }
}
