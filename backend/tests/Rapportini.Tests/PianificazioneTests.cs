using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

/// <summary>add-planner: lavori pianificati, agenda, collegamento agli interventi, calendario e notifiche.</summary>
[Collection("pg")]
public class PianificazioneTests(PostgresFixture pg) : IAsyncLifetime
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
    private static readonly DateOnly Domani = Oggi.AddDays(1);

    /// <summary>Azienda A con Luca (operatore), Marco, un dipendente senza ore e uno disattivato; B con le sue anagrafiche.</summary>
    private sealed record Scenario(DueAziende D, int AziendaA, int AziendaB, HttpClient Admin, HttpClient Luca, int LucaId,
        HttpClient Marco, int MarcoId, int SenzaOreId, int DisattivatoId, int CollegaBId, int Potatura, int Tosatura,
        int Cliente, int Villa, int Condominio, int CondominioInd, int ClienteB, int IndirizzoB, int AttivitaB,
        string TokenLuca, string TokenMarco);

    private async Task<Scenario> PreparaAsync()
    {
        var d = await _f.CreaDueAziendeAsync();
        var s = Guid.NewGuid().ToString("N")[..8];
        string marco = $"marco-{s}@test.it";
        await _f.SeedAsync(async db =>
        {
            Dipendente Nuovo(int azienda, string email, string nome, bool registraOre = true, bool attivo = true)
            {
                var x = AppFactory.NuovoDipendente(azienda, email, attivo: attivo);
                x.Nome = nome; x.RegistraOre = registraOre;
                return x;
            }
            db.Dipendenti.AddRange(Nuovo(d.AziendaA, marco, "Marco"),
                Nuovo(d.AziendaA, $"ufficio-{s}@test.it", "Paola", registraOre: false),
                Nuovo(d.AziendaA, $"ex-{s}@test.it", "Ex", attivo: false),
                Nuovo(d.AziendaB, $"collega-b-{s}@test.it", "Bruno"));
            await db.SaveChangesAsync();
            await db.Dipendenti.IgnoreQueryFilters().Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.CostoOrario, 32.00m));
            await db.Dipendenti.IgnoreQueryFilters().Where(x => x.Email == d.EmailOperatoreA)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Nome, "Luca"));
        });
        var ids = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(x => x.AziendaId == d.AziendaA || x.AziendaId == d.AziendaB).ToDictionaryAsync(x => x.Email, x => x.Id));

        var admin = d.AdminA();
        var adminB = d.AdminB();
        async Task<JsonElement> Crea(HttpClient c, int azienda, string percorso, object corpo)
        {
            var r = await c.PostAsJsonAsync(Admin(azienda, percorso), corpo);
            Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
            return await Leggi<JsonElement>(r);
        }
        static int Id(JsonElement e) => e.GetProperty("id").GetInt32();
        static object Cliente(string nome, string via) => new
        {
            tipo = "Privato", nome,
            indirizzi = new object[] { new { etichetta = "Villa", via, cap = "20900", comune = "Monza", provincia = "MB" } },
        };
        var potatura = Id(await Crea(admin, d.AziendaA, "tipi-attivita", new { nome = "Potatura siepi" }));
        var tosatura = Id(await Crea(admin, d.AziendaA, "tipi-attivita", new { nome = "Tosatura prato" }));
        var cliente = await Crea(admin, d.AziendaA, "clienti", Cliente("Giulia Verdi", "Via Roma 12"));
        var condominio = await Crea(admin, d.AziendaA, "clienti", Cliente("Condominio Le Rose", "Via Milano 2"));
        var clienteB = await Crea(adminB, d.AziendaB, "clienti", Cliente("Cliente di B", "Via Torino 3"));
        var attivitaB = Id(await Crea(adminB, d.AziendaB, "tipi-attivita", new { nome = "Attività di B" }));
        static int Indirizzo(JsonElement e) => e.GetProperty("indirizzi")[0].GetProperty("id").GetInt32();

        var luca = d.OperatoreA();
        var clientMarco = _f.Client("uid-" + marco, marco);
        // La prima richiesta collega l'utente al dipendente; il dispositivo riceve le notifiche.
        string tokenLuca = "luca-" + s, tokenMarco = "marco-" + s;
        Assert.Equal(HttpStatusCode.NoContent, (await luca.PostAsJsonAsync("/api/v1/dispositivi", new { tokenFcm = tokenLuca })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await clientMarco.PostAsJsonAsync("/api/v1/dispositivi", new { tokenFcm = tokenMarco })).StatusCode);

        return new Scenario(d, d.AziendaA, d.AziendaB, admin, luca, ids[d.EmailOperatoreA], clientMarco, ids[marco],
            ids[$"ufficio-{s}@test.it"], ids[$"ex-{s}@test.it"], ids[$"collega-b-{s}@test.it"], potatura, tosatura,
            Id(cliente), Indirizzo(cliente), Id(condominio), Indirizzo(condominio), Id(clienteB), Indirizzo(clienteB), attivitaB,
            tokenLuca, tokenMarco);
    }

    private static LavoroPianificatoRequest Richiesta(Scenario x, DateOnly data, TimeOnly? ora = null, int[]? dipendenti = null,
        string? note = "Cancello verde", AttivitaPrevistaRequest[]? attivita = null)
        => new(data, ora, x.Cliente, x.Villa, [.. dipendenti ?? [x.LucaId, x.MarcoId]],
            [.. attivita ?? [new AttivitaPrevistaRequest(x.Potatura, 180, null)]], note);

    private static async Task<LavoroPianificatoDto> Pianifica(Scenario x, LavoroPianificatoRequest req)
    {
        var r = await x.Admin.PostAsJsonAsync(Admin(x.AziendaA, "lavori-pianificati"), req);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<LavoroPianificatoDto>(r);
    }

    private static async Task<LavoroPianificatoDto> Lavoro(Scenario x, int id)
        => (await x.Admin.GetFromJsonAsync<LavoroPianificatoDto>(Admin(x.AziendaA, $"lavori-pianificati/{id}"), Json))!;

    private static Task<List<AgendaVoceDto>> Agenda(HttpClient c, int azienda, string query = "")
        => c.GetFromJsonAsync<List<AgendaVoceDto>>(Op(azienda, "agenda" + query), Json)!;

    private static Dictionary<string, object?> Intervento(Scenario x, int? lavoroId, DateOnly? data = null, Guid? chiave = null,
        int? dipendenteId = null) => new()
    {
        ["dipendenteId"] = dipendenteId,
        ["data"] = (data ?? Oggi).ToString("yyyy-MM-dd"),
        ["clienteId"] = x.Cliente,
        ["indirizzoClienteId"] = x.Villa,
        ["attivita"] = new object[] { new { tipoAttivitaId = x.Potatura, minuti = 60 } },
        ["lavoroPianificatoId"] = lavoroId,
        ["chiaveClient"] = chiave,
    };

    private static async Task<int> Registra(HttpClient c, string percorso, object corpo)
    {
        var r = await c.PostAsJsonAsync(percorso, corpo);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return (await Leggi<JsonElement>(r)).GetProperty("id").GetInt32();
    }

    private static StatoAssegnazione Stato(LavoroPianificatoDto l, int dipendenteId) => l.Dipendenti.Single(d => d.DipendenteId == dipendenteId).Stato;

    private static async Task Rifiutata(HttpResponseMessage r, string campo)
    {
        Assert.True(r.StatusCode == HttpStatusCode.BadRequest, await r.Content.ReadAsStringAsync());
        var errori = (await Leggi<JsonElement>(r)).GetProperty("errors");
        Assert.True(errori.TryGetProperty(campo, out _), errori.ToString());
    }

    // --- Migration e anagrafiche ---

    [Fact]
    public async Task Migration_crea_tabelle_con_unicita_dell_assegnazione_e_set_null_sull_intervento()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Oggi));
        var intervento = await Registra(x.Luca, Op(x.AziendaA, "interventi"), Intervento(x, l.Id));

        var tabelle = await _f.LeggiAsync(db => db.Database.SqlQueryRaw<string>(
            "SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_name LIKE 'LavoriPianificati%' ORDER BY 1").ToListAsync());
        Assert.Equal(["LavoriPianificati", "LavoriPianificatiAttivita", "LavoriPianificatiDipendenti"], tabelle);

        await Assert.ThrowsAsync<DbUpdateException>(() => _f.SeedAsync(async db =>
        {
            db.LavoriPianificatiDipendenti.Add(new AssegnazioneLavoro { AziendaId = x.AziendaA, LavoroPianificatoId = l.Id, DipendenteId = x.LucaId });
            await db.SaveChangesAsync();
        }));

        await _f.SeedAsync(db => db.Interventi.IgnoreQueryFilters().Where(i => i.Id == intervento).ExecuteDeleteAsync());
        var collegati = await _f.LeggiAsync(db => db.LavoriPianificatiDipendenti.IgnoreQueryFilters()
            .Where(a => a.LavoroPianificatoId == l.Id).Select(a => a.InterventoId).ToListAsync());
        Assert.Equal([null, null], collegati);
    }

    [Fact]
    public async Task Anagrafiche_usate_solo_da_lavori_pianificati_si_disattivano()
    {
        var x = await PreparaAsync();
        await Pianifica(x, Richiesta(x, Domani));

        foreach (var percorso in new[] { $"clienti/{x.Cliente}", $"tipi-attivita/{x.Potatura}" })
        {
            var r = await x.Admin.DeleteAsync(Admin(x.AziendaA, percorso));
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.True((await Leggi<JsonElement>(r)).GetProperty("disattivato").GetBoolean());
        }
        // L'attività non usata si cancella davvero.
        Assert.Equal(HttpStatusCode.NoContent, (await x.Admin.DeleteAsync(Admin(x.AziendaA, $"tipi-attivita/{x.Tosatura}"))).StatusCode);
    }

    [Fact]
    public async Task Unendo_due_clienti_i_lavori_pianificati_seguono_l_indirizzo()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Domani));

        var r = await x.Admin.PostAsync(Admin(x.AziendaA, $"clienti/{x.Cliente}/unisci-a/{x.Condominio}"), null);

        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var spostato = await Lavoro(x, l.Id);
        Assert.Equal(x.Condominio, spostato.ClienteId);
        Assert.Equal(x.Villa, spostato.IndirizzoClienteId);
    }

    // --- Pianificazione ---

    [Fact]
    public async Task Crea_un_lavoro_di_squadra_e_di_giornata_intera()
    {
        var x = await PreparaAsync();

        var l = await Pianifica(x, Richiesta(x, Domani, new TimeOnly(8, 0)));
        var intera = await Pianifica(x, Richiesta(x, Domani, dipendenti: [x.LucaId], attivita: [new AttivitaPrevistaRequest(x.Potatura, null, null)]));

        Assert.Equal(StatoLavoroPianificato.Pianificato, l.Stato);
        Assert.Equal(new[] { x.LucaId, x.MarcoId }.Order(), l.Dipendenti.Select(d => d.DipendenteId).Order());
        Assert.Equal(180, l.MinutiPrevisti);
        Assert.Null(intera.OraInizio);
        Assert.Null(intera.MinutiPrevisti);
    }

    [Fact]
    public async Task Rifiuta_le_richieste_non_valide()
    {
        var x = await PreparaAsync();
        var buona = Richiesta(x, Domani);
        async Task Prova(LavoroPianificatoRequest req, string campo)
            => await Rifiutata(await x.Admin.PostAsJsonAsync(Admin(x.AziendaA, "lavori-pianificati"), req), campo);

        await Prova(buona with { DipendentiIds = [] }, "dipendentiIds");
        await Prova(buona with { DipendentiIds = null }, "dipendentiIds");
        await Prova(buona with { DipendentiIds = [x.LucaId, x.LucaId] }, "dipendentiIds");
        await Prova(buona with { DipendentiIds = [x.DisattivatoId] }, "dipendentiIds");
        await Prova(buona with { DipendentiIds = [x.SenzaOreId] }, "dipendentiIds");
        await Prova(buona with { DipendentiIds = [x.CollegaBId] }, "dipendentiIds");
        await Prova(buona with { ClienteId = x.ClienteB, IndirizzoClienteId = x.IndirizzoB }, "clienteId");
        await Prova(buona with { IndirizzoClienteId = x.CondominioInd }, "indirizzoClienteId");
        await Prova(buona with { IndirizzoClienteId = x.IndirizzoB }, "indirizzoClienteId");
        await Prova(buona with { Attivita = [new(x.AttivitaB, 60, null)] }, "attivita[0].tipoAttivitaId");
        await Prova(buona with { Attivita = [new(x.Potatura, 20, null)] }, "attivita[0].minuti");
        await Prova(buona with { Attivita = [new(x.Potatura, 0, null)] }, "attivita[0].minuti");
        await Prova(buona with { Attivita = [new(x.Potatura, 900, null), new(x.Tosatura, 600, null)] }, "attivita");
        await Prova(buona with { Note = new string('a', 1001) }, "note");
        await Prova(buona with { Data = default }, "data");
    }

    [Fact]
    public async Task Elenco_con_stati_assenze_filtri_e_limite_dell_intervallo()
    {
        var x = await PreparaAsync();
        var passato = await Pianifica(x, Richiesta(x, Ieri));
        var oggi = await Pianifica(x, Richiesta(x, Oggi, dipendenti: [x.LucaId]));
        await _f.SeedAsync(async db =>
        {
            db.Assenze.Add(new Assenza
            {
                AziendaId = x.AziendaA, DipendenteId = x.MarcoId, Data = Ieri, Tipo = TipoAssenza.Malattia,
                GiornataIntera = true, CreatoDaId = x.MarcoId, ModificatoDaId = x.MarcoId,
            });
            await db.SaveChangesAsync();
        });
        await Registra(x.Luca, Op(x.AziendaA, "interventi"), Intervento(x, passato.Id, Ieri));

        var elenco = await x.Admin.GetFromJsonAsync<List<LavoroPianificatoDto>>(
            Admin(x.AziendaA, $"lavori-pianificati?dal={Ieri:yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}"), Json);
        Assert.Equal([passato.Id, oggi.Id], elenco!.Select(l => l.Id));
        Assert.Equal(StatoAssegnazione.Svolto, Stato(elenco![0], x.LucaId));
        Assert.Equal(StatoAssegnazione.NonSvolto, Stato(elenco[0], x.MarcoId));
        Assert.True(elenco[0].Dipendenti.Single(d => d.DipendenteId == x.MarcoId).Assente);
        Assert.Equal(StatoAssegnazione.DaFare, Stato(elenco[1], x.LucaId));
        Assert.False(elenco[1].Dipendenti[0].Assente);

        var diMarco = await x.Admin.GetFromJsonAsync<List<LavoroPianificatoDto>>(
            Admin(x.AziendaA, $"lavori-pianificati?dal={Ieri:yyyy-MM-dd}&dipendenteId={x.MarcoId}"), Json);
        Assert.Equal([passato.Id], diMarco!.Select(l => l.Id));
        var altroCliente = await x.Admin.GetFromJsonAsync<List<LavoroPianificatoDto>>(
            Admin(x.AziendaA, $"lavori-pianificati?dal={Ieri:yyyy-MM-dd}&clienteId={x.Condominio}"), Json);
        Assert.Empty(altroCliente!);
        // Senza parametri: la settimana corrente, che contiene oggi.
        var settimana = await x.Admin.GetFromJsonAsync<List<LavoroPianificatoDto>>(Admin(x.AziendaA, "lavori-pianificati"), Json);
        Assert.Contains(settimana!, l => l.Id == oggi.Id);

        await Rifiutata(await x.Admin.GetAsync(Admin(x.AziendaA,
            $"lavori-pianificati?dal={Oggi:yyyy-MM-dd}&al={Oggi.AddDays(62):yyyy-MM-dd}")), "al");
    }

    [Fact]
    public async Task Modifica_sposta_toglie_e_protegge_chi_ha_gia_svolto()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Oggi));
        var percorso = Admin(x.AziendaA, $"lavori-pianificati/{l.Id}");

        Assert.Equal(HttpStatusCode.OK, (await x.Admin.PutAsJsonAsync(percorso, Richiesta(x, Domani))).StatusCode);
        Assert.Empty(await Agenda(x.Luca, x.AziendaA, $"?dal={Oggi:yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}"));
        Assert.Equal(l.Id, Assert.Single(await Agenda(x.Marco, x.AziendaA)).LavoroId);

        Assert.Equal(HttpStatusCode.OK, (await x.Admin.PutAsJsonAsync(percorso, Richiesta(x, Domani, dipendenti: [x.LucaId]))).StatusCode);
        Assert.Empty(await Agenda(x.Marco, x.AziendaA));

        await Registra(x.Luca, Op(x.AziendaA, "interventi"), Intervento(x, l.Id));
        var r = await x.Admin.PutAsJsonAsync(percorso, Richiesta(x, Domani, dipendenti: [x.MarcoId]));
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        // Chi ha svolto può restare anche se poi disattivato.
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == x.LucaId)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.Attivo, false)));
        Assert.Equal(HttpStatusCode.OK, (await x.Admin.PutAsJsonAsync(percorso, Richiesta(x, Domani, note: "Altre note"))).StatusCode);
        Assert.Equal(StatoAssegnazione.Svolto, Stato(await Lavoro(x, l.Id), x.LucaId));
    }

    [Fact]
    public async Task Duplica_annulla_ed_elimina()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Oggi, new TimeOnly(8, 0)));
        await Registra(x.Luca, Op(x.AziendaA, "interventi"), Intervento(x, l.Id));
        var percorso = Admin(x.AziendaA, $"lavori-pianificati/{l.Id}");

        var r = await x.Admin.PostAsJsonAsync(percorso + "/duplica", new { data = Oggi.AddDays(5).ToString("yyyy-MM-dd") });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var copia = await Leggi<LavoroPianificatoDto>(r);
        Assert.NotEqual(l.Id, copia.Id);
        Assert.Equal(Oggi.AddDays(5), copia.Data);
        Assert.Equal(l.OraInizio, copia.OraInizio);
        Assert.Equal(l.Note, copia.Note);
        Assert.Equal(l.Attivita, copia.Attivita);
        Assert.Equal(2, copia.Dipendenti.Count);
        Assert.All(copia.Dipendenti, d => Assert.Null(d.InterventoId));

        Assert.Equal(HttpStatusCode.Conflict, (await x.Admin.DeleteAsync(percorso)).StatusCode);

        var annullato = await Leggi<LavoroPianificatoDto>(await x.Admin.PostAsync(percorso + "/annulla", null));
        Assert.Equal(StatoLavoroPianificato.Annullato, annullato.Stato);
        Assert.DoesNotContain(await Agenda(x.Marco, x.AziendaA), v => v.LavoroId == l.Id);
        Assert.Equal(HttpStatusCode.Conflict, (await x.Admin.PutAsJsonAsync(percorso, Richiesta(x, Domani))).StatusCode);

        var daEliminare = Admin(x.AziendaA, $"lavori-pianificati/{copia.Id}");
        Assert.Equal(HttpStatusCode.NoContent, (await x.Admin.DeleteAsync(daEliminare)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await x.Admin.GetAsync(daEliminare)).StatusCode);
    }

    [Fact]
    public async Task Isolamento_tra_aziende_e_permessi()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Domani));
        var adminB = x.D.AdminB();

        Assert.Equal(HttpStatusCode.NotFound, (await adminB.GetAsync(Admin(x.AziendaA, "lavori-pianificati"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminB.PostAsJsonAsync(Admin(x.AziendaA, "lavori-pianificati"), Richiesta(x, Domani))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminB.GetAsync(Op(x.AziendaA, "agenda"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminB.GetAsync(Op(x.AziendaA, "calendario"))).StatusCode);
        // Nella propria azienda il lavoro di A non esiste.
        Assert.Equal(HttpStatusCode.NotFound, (await adminB.GetAsync(Admin(x.AziendaB, $"lavori-pianificati/{l.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminB.DeleteAsync(Admin(x.AziendaB, $"lavori-pianificati/{l.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await adminB.DeleteAsync(Admin(x.AziendaB, $"dipendenti/{x.LucaId}/calendario"))).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await x.Luca.GetAsync(Admin(x.AziendaA, "lavori-pianificati"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await x.Luca.PostAsJsonAsync(Admin(x.AziendaA, "lavori-pianificati"), Richiesta(x, Domani))).StatusCode);
    }

    // --- Occupazione (modify-planner) ---

    /// <summary>Un giorno lontano da oggi, per non dipendere dai default dell'intervallo.</summary>
    private static readonly DateOnly Giorno = Oggi.AddDays(30);

    private static LavoroPianificatoRequest Con(Scenario x, DateOnly data, int[] dipendenti, int? minuti, TimeOnly? ora = null)
        => Richiesta(x, data, ora, dipendenti, attivita: [new AttivitaPrevistaRequest(x.Potatura, minuti, null)]);

    private static async Task<OccupazioneDto> Occupazione(HttpClient c, int azienda, DateOnly dal, DateOnly al, string altro = "")
    {
        var r = await c.GetAsync(Admin(azienda, $"lavori-pianificati/occupazione?dal={dal:yyyy-MM-dd}&al={al:yyyy-MM-dd}{altro}"));
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        return await Leggi<OccupazioneDto>(r);
    }

    private async Task AssenzaAsync(Scenario x, int dipendenteId, DateOnly data, bool giornataIntera, int? minuti = null)
        => await _f.SeedAsync(async db =>
        {
            db.Assenze.Add(new Assenza
            {
                AziendaId = x.AziendaA, DipendenteId = dipendenteId, Data = data,
                Tipo = giornataIntera ? TipoAssenza.Ferie : TipoAssenza.Permesso, GiornataIntera = giornataIntera, Minuti = minuti,
                CreatoDaId = dipendenteId, ModificatoDaId = dipendenteId,
            });
            await db.SaveChangesAsync();
        });

    private static (int Pianificati, int Capienza) Di(GiornoOccupazioneDto g, int dipendenteId)
    {
        var d = g.Dipendenti.Single(x => x.DipendenteId == dipendenteId);
        return (d.MinutiPianificati, d.MinutiCapienza);
    }

    [Fact]
    public async Task Occupazione_per_giorno_e_dipendente_con_ore_del_dipendente()
    {
        var x = await PreparaAsync();
        var adminId = await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(d => d.Email == x.D.EmailAdminA).Select(d => d.Id).SingleAsync());
        await Pianifica(x, Con(x, Giorno, [x.LucaId, x.MarcoId], 180, new TimeOnly(8, 0)));
        await Pianifica(x, Con(x, Giorno, [x.LucaId], 120));
        var annullato = await Pianifica(x, Con(x, Giorno, [x.LucaId], 240));
        await x.Admin.PostAsync(Admin(x.AziendaA, $"lavori-pianificati/{annullato.Id}/annulla"), null);
        await AssenzaAsync(x, x.MarcoId, Giorno, giornataIntera: false, minuti: 120);
        // Un dipendente disattivato dopo l'assegnazione resta tra quelli considerati.
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == x.DisattivatoId)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.Attivo, true)));
        await Pianifica(x, Con(x, Giorno.AddDays(1), [x.DisattivatoId], 60));
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == x.DisattivatoId)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.Attivo, false)));

        var o = await Occupazione(x.Admin, x.AziendaA, Giorno, Giorno.AddDays(2));
        Assert.Equal([Giorno, Giorno.AddDays(1), Giorno.AddDays(2)], o.Giorni.Select(g => g.Data));
        var g = o.Giorni[0];
        // Paola non registra ore: non c'è. In ordine di Id.
        Assert.Equal(new[] { adminId, x.LucaId, x.MarcoId, x.DisattivatoId }.Order(), g.Dipendenti.Select(d => d.DipendenteId));
        Assert.Equal((300, 480), Di(g, x.LucaId));
        Assert.Equal((180, 360), Di(g, x.MarcoId));
        Assert.Equal((0, 480), Di(g, adminId));
        Assert.Equal(120, g.Dipendenti.Single(d => d.DipendenteId == x.MarcoId).MinutiAssenza);
        Assert.Equal((480, 1800), (g.MinutiPianificati, g.MinutiCapienza));
        Assert.False(g.Stima);
        Assert.Equal((60, 480), Di(o.Giorni[1], x.DisattivatoId));
        Assert.Equal((0, 1920), (o.Giorni[2].MinutiPianificati, o.Giorni[2].MinutiCapienza));

        // Le ore di Luca passano a 6: cambia solo la sua capienza.
        var luca = (await x.Admin.GetFromJsonAsync<DipendenteDto>(Admin(x.AziendaA, $"dipendenti/{x.LucaId}"), Json))!;
        Assert.Equal(HttpStatusCode.OK, (await x.Admin.PutAsJsonAsync(Admin(x.AziendaA, $"dipendenti/{x.LucaId}"),
            new DipendenteRequest(luca.Nome, luca.Cognome, luca.Email, luca.Ruolo, luca.RegistraOre, luca.CostoOrario,
                luca.CostoInternoOrario, 6m), Json)).StatusCode);
        // Le ore giornaliere dell'azienda (prospetto ore) non entrano nella capienza.
        await _f.SeedAsync(db => db.Aziende.Where(a => a.Id == x.AziendaA).ExecuteUpdateAsync(u => u.SetProperty(a => a.OreGiornata, 4m)));

        var dopo = (await Occupazione(x.Admin, x.AziendaA, Giorno, Giorno)).Giorni[0];
        Assert.Equal((300, 360), Di(dopo, x.LucaId));
        Assert.Equal(6m, dopo.Dipendenti.Single(d => d.DipendenteId == x.LucaId).OreGiornata);
        Assert.Equal((180, 360), Di(dopo, x.MarcoId));
        Assert.Equal((0, 480), Di(dopo, adminId));
    }

    /// <summary>future-timesheets: le assenze registrate dall'app per date future riducono la capienza e si ripristinano eliminandole.</summary>
    [Fact]
    public async Task Assenze_future_registrate_dal_dipendente_riducono_la_capienza()
    {
        var x = await PreparaAsync();
        var giovedi = Giorno; while (giovedi.DayOfWeek != DayOfWeek.Thursday) giovedi = giovedi.AddDays(1);
        var mercoledi = giovedi.AddDays(-1);

        // Permesso di 3 h futuro registrato da Marco: capienza 8 - 3 = 5 h.
        var r = await x.Marco.PostAsJsonAsync(Op(x.AziendaA, "assenze"), new
        {
            dal = giovedi.ToString("yyyy-MM-dd"), tipo = "Permesso", giornataIntera = false, minuti = 180,
        });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        var permesso = (await Leggi<List<AssenzaDto>>(r)).Single();
        var g = (await Occupazione(x.Admin, x.AziendaA, giovedi, giovedi)).Giorni[0];
        Assert.Equal((0, 300), Di(g, x.MarcoId));
        Assert.Equal(180, g.Dipendenti.Single(d => d.DipendenteId == x.MarcoId).MinutiAssenza);

        // Ferie a giornata intera su un giorno con lavoro: assente, occupazione oltre la capienza.
        await Pianifica(x, Con(x, mercoledi, [x.MarcoId], 180, new TimeOnly(8, 0)));
        r = await x.Marco.PostAsJsonAsync(Op(x.AziendaA, "assenze"), new { dal = mercoledi.ToString("yyyy-MM-dd"), tipo = "Ferie", giornataIntera = true });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        var ferie = (await Leggi<List<AssenzaDto>>(r)).Single();
        var m = (await Occupazione(x.Admin, x.AziendaA, mercoledi, mercoledi)).Giorni[0].Dipendenti.Single(d => d.DipendenteId == x.MarcoId);
        Assert.True(m.AssenteGiornata);
        Assert.Equal((180, 0), (m.MinutiPianificati, m.MinutiCapienza));
        Assert.True(m.MinutiPianificati > m.MinutiCapienza);

        // Eliminazione: capienza ripristinata.
        Assert.Equal(HttpStatusCode.NoContent, (await x.Marco.DeleteAsync(Op(x.AziendaA, $"assenze/{permesso.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await x.Marco.DeleteAsync(Op(x.AziendaA, $"assenze/{ferie.Id}"))).StatusCode);
        var dopo = await Occupazione(x.Admin, x.AziendaA, mercoledi, giovedi);
        Assert.Equal((180, 480), Di(dopo.Giorni[0], x.MarcoId));
        Assert.Equal((0, 480), Di(dopo.Giorni[1], x.MarcoId));
    }

    [Fact]
    public async Task Occupazione_della_squadra_con_un_dipendente_in_ferie()
    {
        var x = await PreparaAsync();
        await _f.SeedAsync(async db =>
        {
            var ahmed = AppFactory.NuovoDipendente(x.AziendaA, $"ahmed-{Guid.NewGuid():N}@test.it");
            db.Dipendenti.Add(ahmed);
            await db.SaveChangesAsync();
        });
        await AssenzaAsync(x, x.MarcoId, Giorno, giornataIntera: true);
        await Pianifica(x, Con(x, Giorno, [x.MarcoId], null));
        await Pianifica(x, Con(x, Giorno, [x.LucaId], null, new TimeOnly(8, 0)));

        var g = (await Occupazione(x.Admin, x.AziendaA, Giorno, Giorno)).Giorni[0];
        Assert.Equal(4, g.Dipendenti.Count);
        Assert.Equal(24 * 60, g.MinutiCapienza);
        var marco = g.Dipendenti.Single(d => d.DipendenteId == x.MarcoId);
        Assert.True(marco.AssenteGiornata);
        // Assente ma con un lavoro di giornata intera senza durate: vale la giornata piena, oltre la capienza.
        Assert.Equal((480, 0), (marco.MinutiPianificati, marco.MinutiCapienza));
        Assert.Equal((60, 480), Di(g, x.LucaId));
        Assert.True(g.Stima);
        Assert.Equal(540, g.MinutiPianificati);
    }

    [Fact]
    public async Task Occupazione_isolata_tra_aziende_senza_importi_e_solo_per_l_amministratore()
    {
        var x = await PreparaAsync();
        await Pianifica(x, Con(x, Giorno, [x.LucaId], 180));
        var adminB = x.D.AdminB();
        var r = await adminB.PostAsJsonAsync(Admin(x.AziendaB, "lavori-pianificati"), new LavoroPianificatoRequest(Giorno, null,
            x.ClienteB, x.IndirizzoB, [x.CollegaBId], [new AttivitaPrevistaRequest(x.AttivitaB, 300, null)], null));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var percorso = Admin(x.AziendaA, $"lavori-pianificati/occupazione?dal={Giorno:yyyy-MM-dd}&al={Giorno:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.Forbidden, (await x.Luca.GetAsync(percorso)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminB.GetAsync(percorso)).StatusCode);

        // Il dipendente di B non esiste per A: nessun dato, né suo né dei lavori di B.
        var altra = (await Occupazione(x.Admin, x.AziendaA, Giorno, Giorno, $"&dipendenteId={x.CollegaBId}")).Giorni[0];
        Assert.Empty(altra.Dipendenti);
        Assert.Equal((0, 0), (altra.MinutiPianificati, altra.MinutiCapienza));
        var tutti = (await Occupazione(x.Admin, x.AziendaA, Giorno, Giorno)).Giorni[0];
        Assert.DoesNotContain(tutti.Dipendenti, d => d.DipendenteId == x.CollegaBId);
        Assert.Equal(180, tutti.MinutiPianificati);

        var soloLuca = (await Occupazione(x.Admin, x.AziendaA, Giorno, Giorno, $"&dipendenteId={x.LucaId}")).Giorni[0];
        Assert.Equal((180, 480), Di(soloLuca, x.LucaId));
        Assert.Single(soloLuca.Dipendenti);

        var testo = (await x.Admin.GetStringAsync(percorso)).ToLowerInvariant();
        foreach (var vietata in new[] { "tariffa", "costo", "importo", "prezzo" }) Assert.DoesNotContain(vietata, testo);

        await Rifiutata(await x.Admin.GetAsync(Admin(x.AziendaA,
            $"lavori-pianificati/occupazione?dal={Giorno:yyyy-MM-dd}&al={Giorno.AddDays(89):yyyy-MM-dd}")), "al");
        await Rifiutata(await x.Admin.GetAsync(Admin(x.AziendaA,
            $"lavori-pianificati/occupazione?dal={Giorno:yyyy-MM-dd}&al={Giorno.AddDays(-1):yyyy-MM-dd}")), "al");
        // Senza parametri: la settimana corrente, da lunedì.
        var settimana = await x.Admin.GetFromJsonAsync<OccupazioneDto>(Admin(x.AziendaA, "lavori-pianificati/occupazione"), Json);
        Assert.Equal(7, settimana!.Giorni.Count);
        Assert.Equal(DayOfWeek.Monday, settimana.Giorni[0].Data.DayOfWeek);
        Assert.Contains(settimana.Giorni, g => g.Data == Oggi);
    }

    // --- Agenda e collegamento agli interventi ---

    [Fact]
    public async Task Agenda_con_i_soli_lavori_propri_e_senza_importi()
    {
        var x = await PreparaAsync();
        var squadra = await Pianifica(x, Richiesta(x, Oggi, new TimeOnly(8, 0)));
        var soloMarco = await Pianifica(x, Richiesta(x, Oggi, dipendenti: [x.MarcoId]));
        var lontano = await Pianifica(x, Richiesta(x, Oggi.AddDays(15)));
        var annullato = await Pianifica(x, Richiesta(x, Domani));
        await x.Admin.PostAsync(Admin(x.AziendaA, $"lavori-pianificati/{annullato.Id}/annulla"), null);

        var voce = Assert.Single(await Agenda(x.Luca, x.AziendaA));
        Assert.Equal(squadra.Id, voce.LavoroId);
        Assert.Equal(["Marco"], voce.Colleghi);
        Assert.Equal("Giulia Verdi", voce.ClienteNome);
        Assert.Equal("Potatura siepi", Assert.Single(voce.Attivita).Nome);
        Assert.Equal(StatoAssegnazione.DaFare, voce.Stato);
        // Giornata intera prima dei lavori con ora; oltre i 14 giorni niente.
        Assert.Equal([soloMarco.Id, squadra.Id], (await Agenda(x.Marco, x.AziendaA)).Select(v => v.LavoroId));
        Assert.DoesNotContain(await Agenda(x.Luca, x.AziendaA), v => v.LavoroId == lontano.Id);

        var testo = (await x.Luca.GetStringAsync(Op(x.AziendaA, "agenda"))).ToLowerInvariant();
        foreach (var vietata in new[] { "tariffa", "costo", "importo", "prezzo", "oregiornata" }) Assert.DoesNotContain(vietata, testo);
    }

    [Fact]
    public async Task Agenda_admin_dei_lavori_di_un_dipendente()
    {
        var x = await PreparaAsync();
        var squadra = await Pianifica(x, Richiesta(x, Oggi, new TimeOnly(8, 0)));
        var soloMarco = await Pianifica(x, Richiesta(x, Oggi, dipendenti: [x.MarcoId]));
        var annullato = await Pianifica(x, Richiesta(x, Domani, dipendenti: [x.MarcoId]));
        await x.Admin.PostAsync(Admin(x.AziendaA, $"lavori-pianificati/{annullato.Id}/annulla"), null);
        var lontano = await Pianifica(x, Richiesta(x, Oggi.AddDays(3), dipendenti: [x.LucaId]));

        string Url(int dip, string resto = "") => Admin(x.AziendaA, $"agenda?dipendenteId={dip}{resto}");
        var marco = (await x.Admin.GetFromJsonAsync<List<AgendaVoceDto>>(Url(x.MarcoId), Json))!;
        Assert.Equal([soloMarco.Id, squadra.Id], marco.Select(v => v.LavoroId));
        Assert.DoesNotContain(marco, v => v.LavoroId == annullato.Id);

        var luca = (await x.Admin.GetFromJsonAsync<List<AgendaVoceDto>>(Url(x.LucaId, $"&dal={Oggi:yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}"), Json))!;
        Assert.Equal(squadra.Id, Assert.Single(luca).LavoroId);
        Assert.Equal(["Marco"], luca[0].Colleghi);

        // Dipendente di un'altra azienda, inesistente o assente: 400; intervallo troppo lungo: 400.
        foreach (var id in new[] { x.CollegaBId, 0 })
            Assert.Equal(HttpStatusCode.BadRequest, (await x.Admin.GetAsync(Url(id))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await x.Admin.GetAsync(Admin(x.AziendaA, "agenda"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await x.Admin.GetAsync(Url(x.LucaId, $"&dal={Oggi:yyyy-MM-dd}&al={Oggi.AddDays(400):yyyy-MM-dd}"))).StatusCode);

        // Operatore: 403. Admin di un'altra azienda (non dipendente di A): 404.
        Assert.Equal(HttpStatusCode.Forbidden, (await x.Luca.GetAsync(Url(x.LucaId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await x.D.AdminB().GetAsync(Url(x.LucaId))).StatusCode);
        Assert.DoesNotContain(lontano.Id, marco.Select(v => v.LavoroId));
    }

    [Fact]
    public async Task Admin_registra_per_conto_di_un_dipendente_il_lavoro_assegnato_a_lui()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Ieri, dipendenti: [x.MarcoId]));

        // Luca non è assegnato al lavoro: 400 sul lavoro.
        await Rifiutata(await x.Admin.PostAsJsonAsync(Admin(x.AziendaA, "interventi"), Intervento(x, l.Id, Ieri, dipendenteId: x.LucaId)),
            "lavoroPianificatoId");

        var id = await Registra(x.Admin, Admin(x.AziendaA, "interventi"), Intervento(x, l.Id, Ieri, dipendenteId: x.MarcoId));
        Assert.Equal(StatoAssegnazione.Svolto, Stato(await Lavoro(x, l.Id), x.MarcoId));

        // Una modifica senza dipendenteId mantiene il dipendente.
        var r = await x.Admin.PutAsJsonAsync(Admin(x.AziendaA, $"interventi/{id}"), Intervento(x, l.Id, Ieri));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(x.MarcoId, (await Leggi<InterventoAdminDto>(r)).DipendenteId);
    }

    [Fact]
    public async Task L_intervento_registrato_dal_lavoro_resta_collegato()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Oggi));
        var soloMarco = await Pianifica(x, Richiesta(x, Oggi, dipendenti: [x.MarcoId]));
        var interventi = Op(x.AziendaA, "interventi");

        await Rifiutata(await x.Luca.PostAsJsonAsync(interventi, Intervento(x, soloMarco.Id)), "lavoroPianificatoId");
        await Rifiutata(await x.Luca.PostAsJsonAsync(interventi, Intervento(x, 999_999)), "lavoroPianificatoId");

        var chiave = Guid.NewGuid();
        var id = await Registra(x.Luca, interventi, Intervento(x, l.Id, chiave: chiave));
        Assert.Equal(StatoAssegnazione.Svolto, Stato(await Lavoro(x, l.Id), x.LucaId));
        Assert.Equal(StatoAssegnazione.DaFare, Stato(await Lavoro(x, l.Id), x.MarcoId));

        // Reinvio dalla coda offline: stesso intervento, senza ricontrollare il lavoro.
        var reinvio = await x.Luca.PostAsJsonAsync(interventi, Intervento(x, l.Id, chiave: chiave));
        Assert.Equal(HttpStatusCode.OK, reinvio.StatusCode);
        Assert.Equal(id, (await Leggi<JsonElement>(reinvio)).GetProperty("id").GetInt32());

        var secondo = await x.Luca.PostAsJsonAsync(interventi, Intervento(x, l.Id));
        Assert.Equal(HttpStatusCode.Conflict, secondo.StatusCode);
        Assert.Equal(1, await _f.LeggiAsync(db => db.Interventi.IgnoreQueryFilters().CountAsync(i => i.DipendenteId == x.LucaId)));

        Assert.Equal(HttpStatusCode.NoContent, (await x.Luca.DeleteAsync($"{interventi}/{id}")).StatusCode);
        Assert.Equal(StatoAssegnazione.DaFare, Stato(await Lavoro(x, l.Id), x.LucaId));

        // Anche l'Amministratore collega, registrando per un dipendente; in modifica il campo è ignorato.
        var admin = await Registra(x.Admin, Admin(x.AziendaA, "interventi"), Intervento(x, l.Id, dipendenteId: x.MarcoId));
        Assert.Equal(StatoAssegnazione.Svolto, Stato(await Lavoro(x, l.Id), x.MarcoId));
        var r = await x.Admin.PutAsJsonAsync(Admin(x.AziendaA, $"interventi/{admin}"), Intervento(x, soloMarco.Id, dipendenteId: x.MarcoId));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(StatoAssegnazione.DaFare, Stato(await Lavoro(x, soloMarco.Id), x.MarcoId));
    }

    [Fact]
    public async Task Il_collegamento_vale_solo_per_il_cliente_del_lavoro_e_si_scioglie_in_modifica()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Oggi));
        var interventi = Op(x.AziendaA, "interventi");
        var altrove = Intervento(x, l.Id);
        altrove["clienteId"] = x.Condominio;
        altrove["indirizzoClienteId"] = x.CondominioInd;

        await Rifiutata(await x.Luca.PostAsJsonAsync(interventi, altrove), "lavoroPianificatoId");

        var id = await Registra(x.Luca, interventi, Intervento(x, l.Id));
        Assert.Equal(HttpStatusCode.OK, (await x.Luca.PutAsJsonAsync($"{interventi}/{id}", Intervento(x, null))).StatusCode);
        Assert.Equal(StatoAssegnazione.Svolto, Stato(await Lavoro(x, l.Id), x.LucaId));
        Assert.Equal(HttpStatusCode.OK, (await x.Luca.PutAsJsonAsync($"{interventi}/{id}", altrove)).StatusCode);
        Assert.Equal(StatoAssegnazione.DaFare, Stato(await Lavoro(x, l.Id), x.LucaId));

        // Spostato dall'Amministratore a un altro dipendente: il lavoro di Luca torna da fare.
        var secondo = await Registra(x.Luca, interventi, Intervento(x, l.Id));
        var r = await x.Admin.PutAsJsonAsync(Admin(x.AziendaA, $"interventi/{secondo}"), Intervento(x, null, dipendenteId: x.MarcoId));
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync());
        var dopo = await Lavoro(x, l.Id);
        Assert.Equal(StatoAssegnazione.DaFare, Stato(dopo, x.LucaId));
        Assert.Equal(StatoAssegnazione.DaFare, Stato(dopo, x.MarcoId));
    }

    [Fact]
    public async Task La_conferma_di_una_proposta_collega_lo_stesso_lavoro()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Oggi));
        var corpo = Intervento(x, l.Id);
        corpo["colleghiIds"] = new[] { x.MarcoId };
        await Registra(x.Luca, Op(x.AziendaA, "interventi"), corpo);
        var proposta = (await x.Marco.GetFromJsonAsync<List<PropostaDto>>(Op(x.AziendaA, "proposte"), Json))!.Single();

        var r = await x.Marco.PostAsync(Op(x.AziendaA, $"proposte/{proposta.Id}/conferma"), null);

        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        Assert.Equal(StatoAssegnazione.Svolto, Stato(await Lavoro(x, l.Id), x.MarcoId));
    }

    /// <summary>
    /// Avvia la richiesta mentre un'altra transazione tiene bloccato il lavoro, applica le modifiche concorrenti e
    /// conferma: la richiesta deve aspettare e decidere sui dati nuovi.
    /// </summary>
    private async Task<HttpResponseMessage> Concorrente(int lavoroId, string blocco, Func<Task<HttpResponseMessage>> richiesta,
        Func<Rapportini.Infrastructure.Persistenza.RapportiniDbContext, Task> modifiche)
    {
        Task<HttpResponseMessage> inCorso = null!;
        await _f.SeedAsync(async db =>
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var sql = "SELECT 1 FROM \"LavoriPianificati\" WHERE \"Id\" = {0} " + blocco;
            await db.Database.ExecuteSqlRawAsync(sql, lavoroId);
            await modifiche(db);
            inCorso = richiesta();
            await Task.Delay(1000);
            Assert.False(inCorso.IsCompleted);
            await tx.CommitAsync();
        });
        return await inCorso;
    }

    [Fact]
    public async Task Registrazione_e_annullamento_concorrenti_non_si_sovrappongono()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Oggi));

        var r = await Concorrente(l.Id, "FOR UPDATE", () => x.Luca.PostAsJsonAsync(Op(x.AziendaA, "interventi"), Intervento(x, l.Id)),
            db => db.LavoriPianificati.IgnoreQueryFilters().Where(v => v.Id == l.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(v => v.Stato, StatoLavoroPianificato.Annullato)));

        await Rifiutata(r, "lavoroPianificatoId");
    }

    [Fact]
    public async Task Chi_registra_durante_la_modifica_non_viene_tolto_dal_lavoro()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Oggi));
        var intervento = await Registra(x.Marco, Op(x.AziendaA, "interventi"), Intervento(x, null));

        var r = await Concorrente(l.Id, "FOR SHARE",
            () => x.Admin.PutAsJsonAsync(Admin(x.AziendaA, $"lavori-pianificati/{l.Id}"), Richiesta(x, Oggi, dipendenti: [x.LucaId])),
            db => db.LavoriPianificatiDipendenti.IgnoreQueryFilters()
                .Where(a => a.LavoroPianificatoId == l.Id && a.DipendenteId == x.MarcoId)
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.InterventoId, intervento)));

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(StatoAssegnazione.Svolto, Stato(await Lavoro(x, l.Id), x.MarcoId));
    }

    [Fact]
    public async Task Reinvio_arrivato_durante_il_primo_invio_restituisce_l_intervento_salvato()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Oggi));
        var primo = await Registra(x.Luca, Op(x.AziendaA, "interventi"), Intervento(x, null));
        var chiave = Guid.NewGuid();

        var r = await Concorrente(l.Id, "FOR UPDATE",
            () => x.Luca.PostAsJsonAsync(Op(x.AziendaA, "interventi"), Intervento(x, l.Id, chiave: chiave)),
            async db =>
            {
                await db.Interventi.IgnoreQueryFilters().Where(i => i.Id == primo)
                    .ExecuteUpdateAsync(u => u.SetProperty(i => i.ChiaveClient, chiave));
                await db.LavoriPianificatiDipendenti.IgnoreQueryFilters()
                    .Where(a => a.LavoroPianificatoId == l.Id && a.DipendenteId == x.LucaId)
                    .ExecuteUpdateAsync(u => u.SetProperty(a => a.InterventoId, primo));
            });

        // La richiesta ha già superato il primo controllo della chiave quando il "primo invio" si completa.
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(primo, (await Leggi<JsonElement>(r)).GetProperty("id").GetInt32());
    }

    // --- Calendario ---

    private static async Task<LinkCalendarioDto> Link(HttpClient c, int azienda)
        => (await c.GetFromJsonAsync<LinkCalendarioDto>(Op(azienda, "calendario"), Json))!;

    private Task<HttpResponseMessage> Feed(LinkCalendarioDto link) => _f.CreateClient().GetAsync(new Uri(link.Url).PathAndQuery);

    [Fact]
    public async Task Link_personale_creato_alla_prima_richiesta_rigenerabile_e_revocabile()
    {
        var x = await PreparaAsync();
        var link = await Link(x.Luca, x.AziendaA);

        Assert.Equal(link, await Link(x.Luca, x.AziendaA));
        Assert.NotEqual(link.Url, (await Link(x.Marco, x.AziendaA)).Url);
        Assert.Matches("/calendario/[A-Za-z0-9_-]{43}\\.ics$", link.Url);
        Assert.StartsWith("webcal://", link.WebcalUrl);
        Assert.Equal("https://calendar.google.com/calendar/r?cid=" + Uri.EscapeDataString(link.WebcalUrl), link.GoogleUrl);
        Assert.Equal(HttpStatusCode.OK, (await Feed(link)).StatusCode);

        var r = await x.Luca.PostAsync(Op(x.AziendaA, "calendario/rigenera"), null);
        var nuovo = await Leggi<LinkCalendarioDto>(r);
        Assert.NotEqual(link.Url, nuovo.Url);
        Assert.Equal(HttpStatusCode.NotFound, (await Feed(link)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Feed(nuovo)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await x.Admin.DeleteAsync(Admin(x.AziendaA, $"dipendenti/{x.LucaId}/calendario"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Feed(nuovo)).StatusCode);
        var rifatto = await Link(x.Luca, x.AziendaA);
        Assert.Equal(HttpStatusCode.OK, (await Feed(rifatto)).StatusCode);

        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Id == x.LucaId)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.Attivo, false)));
        Assert.Equal(HttpStatusCode.NotFound, (await Feed(rifatto)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _f.CreateClient().GetAsync("/calendario/inesistente.ics")).StatusCode);
    }

    [Fact]
    public async Task Chi_non_registra_ore_non_ha_un_link()
    {
        var x = await PreparaAsync();
        await _f.SeedAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(d => d.Email == x.D.EmailAdminA)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.RegistraOre, false)));

        Assert.Equal(HttpStatusCode.NotFound, (await x.Admin.GetAsync(Op(x.AziendaA, "calendario"))).StatusCode);
    }

    [Fact]
    public async Task Feed_con_i_lavori_non_annullati_del_dipendente_senza_importi()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Domani, new TimeOnly(8, 0)));
        var soloMarco = await Pianifica(x, Richiesta(x, Domani, dipendenti: [x.MarcoId]));
        var annullato = await Pianifica(x, Richiesta(x, Domani));
        await x.Admin.PostAsync(Admin(x.AziendaA, $"lavori-pianificati/{annullato.Id}/annulla"), null);
        var vecchio = await Pianifica(x, Richiesta(x, Oggi.AddDays(-31)));
        var lontano = await Pianifica(x, Richiesta(x, Oggi.AddDays(91)));

        var r = await Feed(await Link(x.Luca, x.AziendaA));

        Assert.Equal("text/calendar", r.Content.Headers.ContentType!.MediaType);
        Assert.Equal("utf-8", r.Content.Headers.ContentType.CharSet);
        Assert.True(r.Headers.CacheControl!.Private);
        Assert.Equal(TimeSpan.FromMinutes(15), r.Headers.CacheControl.MaxAge);
        var ics = (await r.Content.ReadAsStringAsync()).Replace("\r\n ", "");
        Assert.Contains($"UID:lavoro-{l.Id}@rapportini", ics);
        foreach (var escluso in new[] { soloMarco, annullato, vecchio, lontano })
            Assert.DoesNotContain($"UID:lavoro-{escluso.Id}@", ics);
        Assert.Contains("X-WR-CALNAME:Lavori · Azienda A", ics);
        Assert.Contains("SUMMARY:Giulia Verdi · Villa", ics);
        Assert.Contains("LOCATION:Via Roma 12", ics);
        Assert.Contains(@"DESCRIPTION:Potatura siepi 3 h\nCancello verde\nCon: Marco", ics);
        foreach (var vietata in new[] { "tariffa", "costo", "importo", "32,00", "32.00" })
            Assert.DoesNotContain(vietata, ics.ToLowerInvariant());
    }

    [Fact]
    public async Task File_del_singolo_lavoro()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Domani));
        var soloMarco = await Pianifica(x, Richiesta(x, Domani, dipendenti: [x.MarcoId]));

        var r = await x.Luca.GetAsync(Op(x.AziendaA, $"agenda/{l.Id}/ics"));

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("text/calendar", r.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", r.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal($"lavoro-{l.Id}.ics", r.Content.Headers.ContentDisposition.FileName);
        Assert.Contains($"UID:lavoro-{l.Id}@rapportini", await r.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await x.Luca.GetAsync(Op(x.AziendaA, $"agenda/{soloMarco.Id}/ics"))).StatusCode);
        await x.Admin.PostAsync(Admin(x.AziendaA, $"lavori-pianificati/{l.Id}/annulla"), null);
        Assert.Equal(HttpStatusCode.NotFound, (await x.Luca.GetAsync(Op(x.AziendaA, $"agenda/{l.Id}/ics"))).StatusCode);
    }

    // --- Notifiche ---

    [Fact]
    public async Task Notifiche_di_assegnazione_spostamento_rimozione_e_annullamento()
    {
        var x = await PreparaAsync();
        var it = System.Globalization.CultureInfo.GetCultureInfo("it-IT");
        var g1 = Domani.ToString("ddd dd/MM", it);
        var g2 = Oggi.AddDays(2).ToString("ddd dd/MM", it);
        string[] Testi(string token) => _f.Fcm.A(token).Select(m => m.Testo).ToArray();

        var l = await Pianifica(x, Richiesta(x, Domani, new TimeOnly(8, 0)));
        Assert.Equal([$"Nuovo lavoro: Giulia Verdi · {g1} 8:00"], Testi(x.TokenLuca));
        Assert.Equal([$"Nuovo lavoro: Giulia Verdi · {g1} 8:00"], Testi(x.TokenMarco));
        Assert.Equal($"/oggi?azienda={x.AziendaA}&data={Domani:yyyy-MM-dd}", _f.Fcm.A(x.TokenLuca)[0].Link);

        var percorso = Admin(x.AziendaA, $"lavori-pianificati/{l.Id}");
        _f.Fcm.Svuota();
        await x.Admin.PutAsJsonAsync(percorso, Richiesta(x, Domani, new TimeOnly(8, 0), note: "Solo le note",
            attivita: [new AttivitaPrevistaRequest(x.Tosatura, 60, null)]));
        Assert.Empty(_f.Fcm.Inviati);

        await x.Admin.PutAsJsonAsync(percorso, Richiesta(x, Oggi.AddDays(2), new TimeOnly(8, 0)));
        Assert.Equal([$"Lavoro spostato: Giulia Verdi · {g2} 8:00"], Testi(x.TokenLuca));
        Assert.Equal([$"Lavoro spostato: Giulia Verdi · {g2} 8:00"], Testi(x.TokenMarco));

        _f.Fcm.Svuota();
        await x.Admin.PutAsJsonAsync(percorso, Richiesta(x, Oggi.AddDays(2), new TimeOnly(8, 0), dipendenti: [x.LucaId]));
        Assert.Empty(_f.Fcm.A(x.TokenLuca));
        Assert.Equal([$"Lavoro annullato: Giulia Verdi · {g2}"], Testi(x.TokenMarco));

        _f.Fcm.Svuota();
        await x.Admin.PostAsync(percorso + "/annulla", null);
        await x.Admin.PostAsync(percorso + "/annulla", null);
        Assert.Equal([$"Lavoro annullato: Giulia Verdi · {g2}"], Testi(x.TokenLuca));
        Assert.Empty(_f.Fcm.A(x.TokenMarco));

        // Eliminare un lavoro annullato non avvisa di nuovo.
        _f.Fcm.Svuota();
        await x.Admin.DeleteAsync(percorso);
        Assert.Empty(_f.Fcm.Inviati);
    }

    [Fact]
    public async Task Nessuna_notifica_per_il_passato_e_salvataggio_riuscito_con_fcm_in_errore()
    {
        var x = await PreparaAsync();

        var passato = await Pianifica(x, Richiesta(x, Ieri));
        await x.Admin.PostAsync(Admin(x.AziendaA, $"lavori-pianificati/{passato.Id}/annulla"), null);
        Assert.Empty(_f.Fcm.Inviati);

        _f.Fcm.Guasto = true;
        var l = await Pianifica(x, Richiesta(x, Domani));
        Assert.Equal(2, (await Lavoro(x, l.Id)).Dipendenti.Count);
        Assert.Empty(_f.Fcm.Inviati);
    }

    // --- Spostamento (trascinamento) ---

    private static string Sposta(Scenario x, int id) => Admin(x.AziendaA, $"lavori-pianificati/{id}/sposta");
    private static object Spostamento(DateOnly data, int? da = null, int? a = null)
        => new { data = data.ToString("yyyy-MM-dd"), daDipendenteId = da, aDipendenteId = a };

    private async Task<int> AnnaAsync(Scenario x)
        => await _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
            .Where(d => d.Email == x.D.EmailAdminA).Select(d => d.Id).SingleAsync());

    [Fact]
    public async Task Sposta_cambia_giorno_persona_o_entrambi_e_notifica()
    {
        var x = await PreparaAsync();
        var anna = await AnnaAsync(x);
        var it = System.Globalization.CultureInfo.GetCultureInfo("it-IT");
        var g1 = Domani.ToString("ddd dd/MM", it);
        var g2 = Oggi.AddDays(2).ToString("ddd dd/MM", it);
        string[] Testi(string token) => _f.Fcm.A(token).Select(m => m.Testo).ToArray();
        var l = await Pianifica(x, Richiesta(x, Domani, new TimeOnly(8, 0)));

        // Cambio di giorno: per tutti gli assegnati, stessa ora e stesse attività.
        _f.Fcm.Svuota();
        var r = await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Oggi.AddDays(2)));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var giorno = await Leggi<LavoroPianificatoDto>(r);
        Assert.Equal((Oggi.AddDays(2), new TimeOnly(8, 0), 2), (giorno.Data, giorno.OraInizio!.Value, giorno.Dipendenti.Count));
        Assert.Equal(l.Attivita.Select(a => a.TipoAttivitaId), giorno.Attivita.Select(a => a.TipoAttivitaId));
        Assert.Equal([$"Lavoro spostato: Giulia Verdi · {g2} 8:00"], Testi(x.TokenLuca));
        Assert.Equal([$"Lavoro spostato: Giulia Verdi · {g2} 8:00"], Testi(x.TokenMarco));

        // Cambio di dipendente: Luca → Anna, Marco resta.
        _f.Fcm.Svuota();
        var persona = await Leggi<LavoroPianificatoDto>(
            await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Oggi.AddDays(2), x.LucaId, anna)));
        Assert.Equal(new[] { anna, x.MarcoId }.Order(), persona.Dipendenti.Select(d => d.DipendenteId).Order());
        Assert.Equal([$"Lavoro annullato: Giulia Verdi · {g2}"], Testi(x.TokenLuca));
        Assert.Empty(_f.Fcm.A(x.TokenMarco));

        // Giorno e persona insieme: Anna → Luca, a domani; Marco riceve "spostato".
        _f.Fcm.Svuota();
        var entrambi = await Leggi<LavoroPianificatoDto>(
            await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Domani, anna, x.LucaId)));
        Assert.Equal(Domani, entrambi.Data);
        Assert.Equal(new[] { x.LucaId, x.MarcoId }.Order(), entrambi.Dipendenti.Select(d => d.DipendenteId).Order());
        Assert.Equal([$"Nuovo lavoro: Giulia Verdi · {g1} 8:00"], Testi(x.TokenLuca));
        Assert.Equal([$"Lavoro spostato: Giulia Verdi · {g1} 8:00"], Testi(x.TokenMarco));

        // Destinazione uguale all'origine: nessun cambiamento e nessuna notifica.
        _f.Fcm.Svuota();
        var uguale = await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Domani, x.LucaId, x.LucaId));
        Assert.Equal(HttpStatusCode.OK, uguale.StatusCode);
        Assert.Equal(Domani, (await Leggi<LavoroPianificatoDto>(uguale)).Data);
        Assert.Empty(_f.Fcm.Inviati);
    }

    [Fact]
    public async Task Sposta_un_lavoro_della_lista_lavori_lascia_invariato_il_residuo()
    {
        var x = await PreparaAsync();
        var r = await x.Admin.PostAsJsonAsync(Admin(x.AziendaA, "lista-lavori"),
            new LavoroDaFareRequest(x.Potatura, "Rifacimento prato", x.Cliente, x.Villa, null, 600, null, null, null));
        var voce = await Leggi<LavoroDaFareDto>(r);
        var l = await Pianifica(x, Richiesta(x, Domani) with { LavoroDaFareId = voce.Id });
        Task<LavoroDaFareDto> Voce() => x.Admin.GetFromJsonAsync<LavoroDaFareDto>(Admin(x.AziendaA, $"lista-lavori/{voce.Id}"), Json)!;
        var prima = await Voce();

        var spostato = await Leggi<LavoroPianificatoDto>(await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Oggi.AddDays(3))));
        Assert.Equal((voce.Id, "Rifacimento prato"), (spostato.LavoroDaFareId, spostato.LavoroDaFareDescrizione));
        var dopo = await Voce();
        Assert.Equal((prima.MinutiPianificati, prima.MinutiResidui), (dopo.MinutiPianificati, dopo.MinutiResidui));
    }

    [Fact]
    public async Task Sposta_rifiuta_lavori_e_destinazioni_non_ammessi()
    {
        var x = await PreparaAsync();
        var anna = await AnnaAsync(x);
        var l = await Pianifica(x, Richiesta(x, Domani));

        // Validazione: data mancante, un solo id.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), new { daDipendenteId = x.LucaId, aDipendenteId = anna })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Domani, da: x.LucaId))).StatusCode);

        // 409: destinazione già assegnata, origine non assegnata.
        Assert.Equal(HttpStatusCode.Conflict,
            (await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Domani, x.LucaId, x.MarcoId))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Domani, anna, x.LucaId))).StatusCode);

        // 400: destinazione disattivata, senza ore, di un'altra azienda, inesistente.
        await Rifiutata(await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Domani, x.LucaId, x.DisattivatoId)), "aDipendenteId");
        await Rifiutata(await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Domani, x.LucaId, x.SenzaOreId)), "aDipendenteId");
        await Rifiutata(await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Domani, x.LucaId, x.CollegaBId)), "aDipendenteId");
        await Rifiutata(await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Domani, x.LucaId, 999999)), "aDipendenteId");
        Assert.Equal(Domani, (await Lavoro(x, l.Id)).Data);

        // 409: lavoro già registrato da qualcuno.
        var registrato = await Pianifica(x, Richiesta(x, Oggi));
        await Registra(x.Luca, Op(x.AziendaA, "interventi"), Intervento(x, registrato.Id));
        Assert.Equal(HttpStatusCode.Conflict,
            (await x.Admin.PostAsJsonAsync(Sposta(x, registrato.Id), Spostamento(Domani))).StatusCode);
        Assert.Equal(Oggi, (await Lavoro(x, registrato.Id)).Data);

        // 409: lavoro annullato.
        await x.Admin.PostAsync(Admin(x.AziendaA, $"lavori-pianificati/{l.Id}/annulla"), null);
        Assert.Equal(HttpStatusCode.Conflict, (await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Oggi.AddDays(2)))).StatusCode);
    }

    [Fact]
    public async Task Sposta_rispetta_permessi_e_isolamento_e_non_espone_prezzi()
    {
        var x = await PreparaAsync();
        var l = await Pianifica(x, Richiesta(x, Domani));

        Assert.Equal(HttpStatusCode.Forbidden, (await x.Luca.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Oggi.AddDays(2)))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _f.Client("uid-estraneo", "estraneo@test.it").PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Oggi.AddDays(2)))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await x.D.AdminB().PostAsJsonAsync(Admin(x.AziendaB, $"lavori-pianificati/{l.Id}/sposta"), Spostamento(Oggi.AddDays(2)))).StatusCode);
        Assert.Equal(Domani, (await Lavoro(x, l.Id)).Data);

        var json = await (await x.Admin.PostAsJsonAsync(Sposta(x, l.Id), Spostamento(Oggi.AddDays(2)))).Content.ReadAsStringAsync();
        Assert.DoesNotContain("tariffa", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("importo", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("costo", json, StringComparison.OrdinalIgnoreCase);
    }
}
