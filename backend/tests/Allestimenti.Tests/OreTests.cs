using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

/// <summary>Ore, assenze, mesi e prospetto. Oggi è mercoledì 10 marzo 2027.</summary>
[Collection("pg")]
public class OreTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly DateOnly Oggi = new(2027, 3, 10);
    private readonly FakeTimeProvider _orologio = new(new DateTimeOffset(2027, 3, 10, 9, 0, 0, TimeSpan.Zero));
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private int _admin, _operatore, _ufficio, _operatoreB, _soggetto, _commessa, _fase1, _fase2;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg, orologio: _orologio);
        _d = await _f.CreaDueAziendeAsync();
        _admin = await DipendenteAsync(_d.EmailAdminA);
        _operatore = await DipendenteAsync(_d.EmailOperatoreA);
        _ufficio = await DipendenteAsync(_d.EmailUfficioA);
        _operatoreB = await DipendenteAsync(_d.EmailOperatoreB);
        var s = new Soggetto { AziendaId = _d.AziendaA, Cognome = "Rossi", StatoCliente = StatoCliente.Cliente };
        await _f.SeedAsync(async db => { db.Soggetti.Add(s); await db.SaveChangesAsync(); });
        _soggetto = s.Id;
        (_commessa, _fase1, _fase2) = await CreaCommessaAsync(_d.AziendaA);
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    // --- Utilità ---

    private Task<int> DipendenteAsync(string email) => _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters()
        .Where(x => x.Email == email).Select(x => x.Id).SingleAsync());

    private async Task<(int Commessa, int Fase1, int Fase2)> CreaCommessaAsync(int azienda, StatoCommessa stato = StatoCommessa.DaIniziare,
        bool conVeicolo = true)
    {
        var soggetto = azienda == _d.AziendaA ? _soggetto : await _f.LeggiAsync(async db =>
        {
            var x = new Soggetto { AziendaId = azienda, Cognome = "Bianchi", StatoCliente = StatoCliente.Cliente };
            db.Soggetti.Add(x);
            await db.SaveChangesAsync();
            return x.Id;
        });
        int? veicolo = null;
        if (conVeicolo)
            veicolo = await _f.LeggiAsync(async db =>
            {
                var v = new Veicolo { AziendaId = azienda, Targa = "T" + Guid.NewGuid().ToString("N")[..6], Marca = "Fiat", Modello = "Ducato", ProprietarioId = soggetto };
                db.Veicoli.Add(v);
                await db.SaveChangesAsync();
                return v.Id;
            });
        return await _f.LeggiAsync(async db =>
        {
            var c = new Commessa
            {
                AziendaId = azienda, Anno = 2027, Numero = Random.Shared.Next(1, 100000), Tipo = TipoCommessa.Intervento, Stato = stato,
                SoggettoId = soggetto, VeicoloId = veicolo, Titolo = "Camper",
                Fasi =
                [
                    new FaseCommessa { Descrizione = "Impianto elettrico", MinutiPrevisti = 180, Ordine = 0 },
                    new FaseCommessa { Descrizione = "Arredi", MinutiPrevisti = 240, Ordine = 1 },
                ],
            };
            db.Commesse.Add(c);
            await db.SaveChangesAsync();
            return (c.Id, c.Fasi[0].Id, c.Fasi[1].Id);
        });
    }

    private string B(string p) => $"/api/v1/aziende/{_d.AziendaA}/{p}";
    private string A(string p) => B("admin/" + p);
    private string G(string p) => B("gestione/" + p);
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private static object Ore(DateOnly data, int minuti = 60, int? commessa = null, int? fase = null, string? note = null,
        Guid? chiave = null, int? dipendente = null, int? tipo = null)
        => new { dipendenteId = dipendente, data, commessaId = commessa, faseId = fase, tipoLavorazioneId = tipo, minuti, note, chiaveClient = chiave };

    private async Task<OreDto> RegistraAsync(HttpClient c, object corpo, string percorso = "ore")
    {
        var r = await c.PostAsJsonAsync(percorso.StartsWith("admin") ? A(percorso[6..]) : B(percorso), corpo);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<OreDto>(r);
    }

    private async Task<HttpResponseMessage> InviaAsync(HttpClient c, object corpo, string percorso = "ore")
        => await c.PostAsJsonAsync(B(percorso), corpo);

    private async Task<string> ProblemaAsync(HttpResponseMessage r) => await r.Content.ReadAsStringAsync();

    private async Task SeedOreAsync(int dipendente, DateOnly data, int minuti = 60, int? commessa = null, string? note = null)
        => await _f.SeedAsync(async db =>
        {
            db.RegistrazioniOre.Add(new RegistrazioneOre
            {
                AziendaId = _d.AziendaA, DipendenteId = dipendente, Data = data, Minuti = minuti, CommessaId = commessa,
                Note = commessa is null ? note ?? "Pulizia" : note,
            });
            await db.SaveChangesAsync();
        });

    private async Task SeedCostoAsync(int dipendente, DateOnly dal, decimal costo)
        => await _f.SeedAsync(async db =>
        {
            db.CostiDipendenti.Add(new CostoDipendente { AziendaId = _d.AziendaA, DipendenteId = dipendente, Dal = dal, CostoOrario = costo });
            await db.SaveChangesAsync();
        });

    private async Task<HttpResponseMessage> PeriodoAsync(string azione, int anno = 2027, int mese = 3, object? corpo = null, HttpClient? c = null)
        => await (c ?? _d.AdminA()).PostAsJsonAsync(A($"periodi/{anno}/{mese}/{azione}"), corpo ?? new { });

    private async Task ChiudiMeseAsync(int anno = 2027, int mese = 3)
    {
        Assert.True((await PeriodoAsync("avvia-verifica", anno, mese)).IsSuccessStatusCode);
        var r = await PeriodoAsync("chiudi", anno, mese, new { confermaAnomalie = true });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
    }

    // --- 3.1 Limiti giornalieri, data futura, passo delle durate ---

    [Fact]
    public async Task Ore_su_una_fase_mettono_in_lavorazione_commessa_e_fase()
    {
        var c = _d.OperatoreA();
        var ore = await RegistraAsync(c, Ore(Oggi, 180, _commessa, _fase1));

        Assert.Equal(_operatore, ore.DipendenteId);
        Assert.Equal("Impianto elettrico", ore.FaseDescrizione);
        var commessa = await _f.LeggiAsync(db => db.Commesse.IgnoreQueryFilters().Where(x => x.Id == _commessa).Select(x => new { x.Stato, x.ArrivatoIl }).SingleAsync());
        Assert.Equal((StatoCommessa.InLavorazione, (DateOnly?)Oggi), (commessa.Stato, commessa.ArrivatoIl));
        var fasi = await _f.LeggiAsync(db => db.FasiCommessa.Where(x => x.CommessaId == _commessa).OrderBy(x => x.Ordine).Select(x => x.Stato).ToListAsync());
        Assert.Equal([StatoFase.InCorso, StatoFase.DaFare], fasi);
    }

    [Fact]
    public async Task La_risposta_non_contiene_costi()
    {
        await SeedCostoAsync(_operatore, new DateOnly(2027, 1, 1), 24m);
        var r = await _d.OperatoreA().PostAsJsonAsync(B("ore"), Ore(Oggi, 60, _commessa));
        var testo = await r.Content.ReadAsStringAsync();
        Assert.DoesNotContain("costo", testo, StringComparison.OrdinalIgnoreCase);
        var lista = await _d.OperatoreA().GetStringAsync(B($"ore?dal={Oggi:yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}"));
        Assert.DoesNotContain("costo", lista, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Commessa_senza_veicolo_non_cambia_stato()
    {
        var (senza, _, _) = await CreaCommessaAsync(_d.AziendaA, conVeicolo: false);
        await RegistraAsync(_d.OperatoreA(), Ore(Oggi, 60, senza));
        Assert.Equal(StatoCommessa.DaIniziare, await _f.LeggiAsync(db => db.Commesse.IgnoreQueryFilters().Where(x => x.Id == senza).Select(x => x.Stato).SingleAsync()));
    }

    [Fact]
    public async Task Fase_gia_in_corso_o_fatta_non_cambia()
    {
        await _f.SeedAsync(async db =>
        {
            (await db.FasiCommessa.FirstAsync(f => f.Id == _fase2)).Stato = StatoFase.Fatta;
            await db.SaveChangesAsync();
        });
        await RegistraAsync(_d.OperatoreA(), Ore(Oggi, 60, _commessa, _fase2));
        Assert.Equal(StatoFase.Fatta, await _f.LeggiAsync(db => db.FasiCommessa.Where(x => x.Id == _fase2).Select(x => x.Stato).SingleAsync()));
    }

    [Fact]
    public async Task Attivita_interna_vuole_la_nota()
    {
        var c = _d.OperatoreA();
        var senza = await InviaAsync(c, Ore(Oggi, 60));
        Assert.Equal(HttpStatusCode.BadRequest, senza.StatusCode);

        var con = await RegistraAsync(c, Ore(Oggi, 60, note: "Pulizia officina"));
        Assert.Null(con.CommessaId);
        Assert.Equal("Pulizia officina", con.Note);
    }

    [Fact]
    public async Task Data_futura_e_rifiutata()
    {
        var r = await InviaAsync(_d.OperatoreA(), Ore(Oggi.AddDays(1), 60, _commessa));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("Non puoi registrare ore future", await ProblemaAsync(r));
    }

    [Fact]
    public async Task Durata_non_multipla_del_passo()
    {
        var r = await InviaAsync(_d.OperatoreA(), Ore(Oggi, 50, _commessa));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("multiplo di 15", await ProblemaAsync(r));
    }

    [Fact]
    public async Task Oltre_16_ore_rifiuta_oltre_10_avvisa()
    {
        var c = _d.OperatoreA();
        var lunga = await RegistraAsync(c, Ore(Oggi, 11 * 60, _commessa));
        Assert.Contains(OreEndpoints.AvvisoGiornataLunga, lunga.Avvisi);

        var troppo = await InviaAsync(c, Ore(Oggi, 6 * 60, _commessa));
        Assert.Equal(HttpStatusCode.BadRequest, troppo.StatusCode);
        var ancora = await RegistraAsync(c, Ore(Oggi, 5 * 60, _commessa));
        Assert.Contains(OreEndpoints.AvvisoGiornataLunga, ancora.Avvisi);
    }

    [Fact]
    public async Task Commessa_o_fase_non_valida()
    {
        var c = _d.OperatoreA();
        await _f.SeedAsync(async db =>
        {
            (await db.Commesse.IgnoreQueryFilters().FirstAsync(x => x.Id == _commessa)).Stato = StatoCommessa.Annullata;
            await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.Conflict, (await InviaAsync(c, Ore(Oggi, 60, _commessa))).StatusCode);

        var (altra, faseAltra, _) = await CreaCommessaAsync(_d.AziendaA);
        Assert.Equal(HttpStatusCode.BadRequest, (await InviaAsync(c, Ore(Oggi, 60, altra, _fase1))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await InviaAsync(c, Ore(Oggi, 60, altra, faseAltra))).StatusCode);

        var (dellAltraAzienda, _, _) = await CreaCommessaAsync(_d.AziendaB);
        Assert.Equal(HttpStatusCode.BadRequest, (await InviaAsync(c, Ore(Oggi, 60, dellAltraAzienda))).StatusCode);
    }

    [Fact]
    public async Task Commessa_consegnata_solo_amministratore()
    {
        var (c, _, _) = await CreaCommessaAsync(_d.AziendaA, StatoCommessa.Consegnata);
        Assert.Equal(HttpStatusCode.Conflict, (await InviaAsync(_d.OperatoreA(), Ore(Oggi, 60, c))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await InviaAsync(_d.AdminA(), Ore(Oggi, 60, c))).StatusCode);
    }

    [Fact]
    public async Task La_lavorazione_viene_dalla_fase()
    {
        var tipo = await _f.LeggiAsync(db => db.TipiLavorazione.IgnoreQueryFilters()
            .Where(t => t.AziendaId == _d.AziendaA).OrderBy(t => t.Id).Select(t => t.Id).FirstAsync());
        await _f.SeedAsync(async db =>
        {
            (await db.FasiCommessa.FirstAsync(f => f.Id == _fase1)).TipoLavorazioneId = tipo;
            await db.SaveChangesAsync();
        });
        var ore = await RegistraAsync(_d.OperatoreA(), Ore(Oggi, 60, _commessa, _fase1));
        Assert.Equal(tipo, ore.TipoLavorazioneId);

        var estranea = await _f.LeggiAsync(db => db.TipiLavorazione.IgnoreQueryFilters()
            .Where(t => t.AziendaId == _d.AziendaB).Select(t => t.Id).FirstAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await InviaAsync(_d.OperatoreA(), Ore(Oggi, 60, _commessa, tipo: estranea))).StatusCode);
    }

    [Fact]
    public async Task Modifica_ed_eliminazione_delle_proprie_ore()
    {
        var c = _d.OperatoreA();
        var ore = await RegistraAsync(c, Ore(Oggi, 60, _commessa));
        var put = await c.PutAsJsonAsync(B($"ore/{ore.Id}"), Ore(Oggi.AddDays(-1), 120, _commessa, _fase2));
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync());
        var aggiornata = await Leggi<OreDto>(put);
        Assert.Equal((120, Oggi.AddDays(-1), _fase2), (aggiornata.Minuti, aggiornata.Data, aggiornata.FaseId));

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync(B($"ore/{ore.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync(B($"ore/{ore.Id}"))).StatusCode);
    }

    // --- 3.2 Operatore: solo le proprie ore; campo dipendente ignorato ---

    [Fact]
    public async Task Operatore_non_vede_ne_modifica_le_ore_di_un_collega()
    {
        var altro = await DipendenteAsync(_d.EmailUfficioA);
        await SeedOreAsync(altro, Oggi, 60, _commessa);
        var id = await _f.LeggiAsync(db => db.RegistrazioniOre.IgnoreQueryFilters().Where(x => x.DipendenteId == altro).Select(x => x.Id).SingleAsync());
        var c = _d.OperatoreA();

        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync(B($"ore/{id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.PutAsJsonAsync(B($"ore/{id}"), Ore(Oggi, 60, _commessa))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.DeleteAsync(B($"ore/{id}"))).StatusCode);
        Assert.Empty(await Leggi<List<OreDto>>(await c.GetAsync(B($"ore?dal={Oggi:yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}"))));
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync(A($"ore?dal={Oggi:yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}"))).StatusCode);
    }

    [Fact]
    public async Task Il_dipendente_inviato_da_un_operatore_e_ignorato()
    {
        var ore = await RegistraAsync(_d.OperatoreA(), Ore(Oggi, 60, _commessa, dipendente: _admin));
        Assert.Equal(_operatore, ore.DipendenteId);
    }

    [Fact]
    public async Task Ore_dimenticate_registrate_dall_amministratore()
    {
        var ore = await RegistraAsync(_d.AdminA(), Ore(Oggi.AddDays(-2), 120, _commessa, dipendente: _operatore), "admin/ore");
        Assert.Equal(_operatore, ore.DipendenteId);
        var autore = await _f.LeggiAsync(db => db.RegistrazioniOre.IgnoreQueryFilters().Where(x => x.Id == ore.Id).Select(x => x.CreatoDaId).SingleAsync());
        Assert.Equal(_admin, autore);

        var senza = await _d.AdminA().PostAsJsonAsync(A("ore"), Ore(Oggi, 60, _commessa));
        Assert.Equal(HttpStatusCode.BadRequest, senza.StatusCode);
        var altraAzienda = await _d.AdminA().PostAsJsonAsync(A("ore"), Ore(Oggi, 60, _commessa, dipendente: _operatoreB));
        Assert.Equal(HttpStatusCode.BadRequest, altraAzienda.StatusCode);

        var elenco = await Leggi<List<OreDto>>(await _d.AdminA().GetAsync(A($"ore?dal={Oggi.AddDays(-5):yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}&dipendenteId={_operatore}")));
        Assert.Single(elenco);
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.UfficioA().GetAsync(A($"ore?dal={Oggi:yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}"))).StatusCode);
    }

    [Fact]
    public async Task L_ufficio_vede_le_ore_della_commessa_senza_costi()
    {
        await SeedCostoAsync(_operatore, new DateOnly(2027, 1, 1), 24m);
        await RegistraAsync(_d.OperatoreA(), Ore(Oggi, 120, _commessa, _fase1));
        await RegistraAsync(_d.OperatoreA(), Ore(Oggi.AddDays(-1), 60, _commessa));

        var r = await _d.UfficioA().GetAsync(G($"commesse/{_commessa}/ore"));
        var testo = await r.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.DoesNotContain("costo", testo, StringComparison.OrdinalIgnoreCase);
        var dto = JsonSerializer.Deserialize<OreCommessaDto>(testo, Json)!;
        Assert.Equal(180, dto.Minuti);
        Assert.Equal([120, 0, 60], dto.Fasi.Select(f => f.Minuti));
        Assert.Equal("Impianto elettrico", dto.Fasi[0].Descrizione);
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().GetAsync(G($"commesse/{_commessa}/ore"))).StatusCode);
    }

    [Fact]
    public async Task Commesse_per_le_ore_con_fasi_passo_e_senza_altre_aziende()
    {
        await CreaCommessaAsync(_d.AziendaB);
        await CreaCommessaAsync(_d.AziendaA, StatoCommessa.Annullata);
        var r = await _d.OperatoreA().GetAsync(B("ore/commesse"));
        var testo = await r.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.DoesNotContain("costo", testo, StringComparison.OrdinalIgnoreCase);
        var elenco = JsonSerializer.Deserialize<ElencoPerOreDto>(testo, Json)!;
        Assert.Equal(15, elenco.PassoMinuti);
        var c = Assert.Single(elenco.Commesse);
        Assert.Equal(_commessa, c.Id);
        Assert.Equal(["Impianto elettrico", "Arredi"], c.Fasi.Select(f => f.Descrizione));
    }

    // --- 3.6 Invio ripetuto con la stessa chiave ---

    [Fact]
    public async Task Stessa_chiave_non_duplica()
    {
        var c = _d.OperatoreA();
        var chiave = Guid.NewGuid();
        var prima = await InviaAsync(c, Ore(Oggi, 60, _commessa, chiave: chiave));
        var seconda = await InviaAsync(c, Ore(Oggi, 60, _commessa, chiave: chiave));
        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.OK), (prima.StatusCode, seconda.StatusCode));
        Assert.Equal((await Leggi<OreDto>(prima)).Id, (await Leggi<OreDto>(seconda)).Id);
        Assert.Equal(1, await _f.LeggiAsync(db => db.RegistrazioniOre.IgnoreQueryFilters().CountAsync(x => x.ChiaveClient == chiave)));

        // Un altro dipendente con la stessa chiave non si prende la registrazione.
        var altro = await InviaAsync(_d.AdminA(), Ore(Oggi, 60, _commessa, chiave: chiave));
        Assert.Equal(HttpStatusCode.Conflict, altro.StatusCode);
    }

    [Fact]
    public async Task Il_reinvio_funziona_anche_se_il_mese_e_cambiato()
    {
        var c = _d.OperatoreA();
        var chiave = Guid.NewGuid();
        await RegistraAsync(c, Ore(Oggi, 60, _commessa, chiave: chiave));
        Assert.True((await PeriodoAsync("avvia-verifica")).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await InviaAsync(c, Ore(Oggi, 60, _commessa, chiave: chiave))).StatusCode);
    }

    // --- 3.3 Mese: matrice stato × ruolo × operazione ---

    [Fact]
    public async Task Chiusura_diretta_di_un_mese_aperto()
    {
        var r = await PeriodoAsync("chiudi");
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Contains("Avvia prima la verifica", await ProblemaAsync(r));
    }

    [Fact]
    public async Task Riapertura_senza_motivo()
    {
        await ChiudiMeseAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await PeriodoAsync("riapri", corpo: new { motivo = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PeriodoAsync("riapri", corpo: new { })).StatusCode);
        var ok = await PeriodoAsync("riapri", corpo: new { motivo = "Ore dimenticate" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(StatoPeriodo.InVerifica, (await Leggi<StatoMeseDto>(ok)).Stato);
    }

    [Fact]
    public async Task Ufficio_e_operatore_non_cambiano_lo_stato()
    {
        foreach (var c in new[] { _d.UfficioA(), _d.OperatoreA() })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await PeriodoAsync("avvia-verifica", c: c)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await PeriodoAsync("chiudi", c: c)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await PeriodoAsync("riapri", corpo: new { motivo = "x" }, c: c)).StatusCode);
        }
    }

    [Fact]
    public async Task Aziende_indipendenti()
    {
        Assert.True((await PeriodoAsync("avvia-verifica")).IsSuccessStatusCode);
        var b = await _d.AdminB().GetAsync($"/api/v1/aziende/{_d.AziendaB}/admin/periodi/2027/3");
        Assert.Equal(StatoPeriodo.Aperto, (await Leggi<PeriodoDto>(b)).Stato);
        // Un amministratore dell'altra azienda non raggiunge le rotte di questa.
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().PostAsJsonAsync(A("periodi/2027/3/avvia-verifica"), new { })).StatusCode);
    }

    [Fact]
    public async Task Modifiche_in_base_allo_stato()
    {
        await SeedCostoAsync(_operatore, new DateOnly(2027, 1, 1), 24m);
        await SeedCostoAsync(_admin, new DateOnly(2027, 1, 1), 40m);
        var operatore = _d.OperatoreA();
        var admin = _d.AdminA();
        var mia = await RegistraAsync(operatore, Ore(Oggi, 60, _commessa));
        var sua = await RegistraAsync(admin, Ore(Oggi, 60, _commessa));

        Assert.True((await PeriodoAsync("avvia-verifica")).IsSuccessStatusCode);
        var inVerifica = await operatore.PutAsJsonAsync(B($"ore/{mia.Id}"), Ore(Oggi, 120, _commessa));
        Assert.Equal(HttpStatusCode.Conflict, inVerifica.StatusCode);
        Assert.Contains("Il mese è in verifica: chiedi all'amministratore", await ProblemaAsync(inVerifica));
        Assert.Equal(HttpStatusCode.Conflict, (await InviaAsync(operatore, Ore(Oggi, 60, _commessa))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await operatore.DeleteAsync(B($"ore/{mia.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(B($"ore/{sua.Id}"), Ore(Oggi, 120, _commessa))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(A($"ore/{mia.Id}"), Ore(Oggi, 120, _commessa, dipendente: _operatore))).StatusCode);

        var r = await PeriodoAsync("chiudi", corpo: new { confermaAnomalie = true });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        // Chiuso: nessuno, nemmeno l'amministratore.
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(B($"ore/{sua.Id}"), Ore(Oggi, 60, _commessa))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync(A($"ore/{mia.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await operatore.DeleteAsync(B($"ore/{mia.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Spostamento_verso_un_mese_chiuso()
    {
        var c = _d.OperatoreA();
        var ore = await RegistraAsync(c, Ore(Oggi, 60, _commessa));
        await ChiudiMeseAsync(2027, 2);
        var r = await c.PutAsJsonAsync(B($"ore/{ore.Id}"), Ore(new DateOnly(2027, 2, 26), 60, _commessa));
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await InviaAsync(c, Ore(new DateOnly(2027, 2, 26), 60, _commessa))).StatusCode);
    }

    // --- 3.4 Costo congelato alla chiusura, svuotato alla riapertura ---

    [Fact]
    public async Task Costo_mancante_blocca_la_chiusura()
    {
        await _f.SeedAsync(async db =>
        {
            (await db.Dipendenti.IgnoreQueryFilters().FirstAsync(x => x.Id == _operatore)).Nome = "Marco";
            await db.SaveChangesAsync();
        });
        await SeedOreAsync(_operatore, new DateOnly(2027, 3, 2), 60, _commessa);
        Assert.True((await PeriodoAsync("avvia-verifica")).IsSuccessStatusCode);

        var r = await PeriodoAsync("chiudi", corpo: new { confermaAnomalie = true });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Contains("Marco", await ProblemaAsync(r));

        var p = await Leggi<PeriodoDto>(await _d.AdminA().GetAsync(A("periodi/2027/3")));
        var anomalia = Assert.Single(p.Anomalie, a => a.Tipo == TipoAnomalia.CostoMancante);
        Assert.True(anomalia.Bloccante);
        var ignora = await _d.AdminA().PostAsJsonAsync(A($"periodi/2027/3/anomalie/{anomalia.Chiave}/ignora"), new { });
        Assert.Equal(HttpStatusCode.Conflict, ignora.StatusCode);
    }

    [Fact]
    public async Task Il_costo_si_congela_alla_chiusura_e_si_svuota_alla_riapertura()
    {
        await SeedCostoAsync(_operatore, new DateOnly(2027, 1, 1), 24m);
        await SeedOreAsync(_operatore, new DateOnly(2027, 3, 2), 120, _commessa);
        Assert.Null(await Costo());

        await ChiudiMeseAsync();
        Assert.Equal(24m, await Costo());

        // Aumento inserito in ritardo, con decorrenza dentro il mese chiuso: le ore restano a 24.
        await SeedCostoAsync(_operatore, new DateOnly(2027, 3, 1), 25.5m);
        Assert.Equal(24m, await Costo());

        Assert.True((await PeriodoAsync("riapri", corpo: new { motivo = "Aumento" })).IsSuccessStatusCode);
        Assert.Null(await Costo());
        var r = await PeriodoAsync("chiudi", corpo: new { confermaAnomalie = true });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        Assert.Equal(25.5m, await Costo());

        var registro = (await Leggi<PeriodoDto>(await _d.AdminA().GetAsync(A("periodi/2027/3")))).Registro;
        Assert.Equal(["Aperto→InVerifica", "InVerifica→Chiuso", "Chiuso→InVerifica", "InVerifica→Chiuso"],
            registro.Select(x => $"{x.DaStato}→{x.AStato}"));
        Assert.Equal("Aumento", registro[2].Motivo);

        async Task<decimal?> Costo() => await _f.LeggiAsync(db => db.RegistrazioniOre.IgnoreQueryFilters().Where(x => x.DipendenteId == _operatore)
            .Select(x => x.CostoOrarioApplicato).SingleAsync());
    }

    [Fact]
    public async Task Anomalie_del_mese()
    {
        await SeedCostoAsync(_operatore, new DateOnly(2027, 1, 1), 24m);
        await SeedCostoAsync(_admin, new DateOnly(2027, 1, 1), 40m);
        // Operatore: un lunedì lungo, ore interne elevate; un giorno coperto da ferie, un giorno con ore su assenza.
        await SeedOreAsync(_operatore, new DateOnly(2027, 3, 1), 11 * 60, _commessa);
        await SeedOreAsync(_operatore, new DateOnly(2027, 3, 2), 4 * 60, null, "Pulizia");
        await SeedOreAsync(_operatore, new DateOnly(2027, 3, 3), 60, _commessa);
        await _f.SeedAsync(async db =>
        {
            db.Assenze.AddRange(
                new Assenza { AziendaId = _d.AziendaA, DipendenteId = _operatore, Data = new DateOnly(2027, 3, 4), Tipo = TipoAssenza.Ferie, GiornataIntera = true },
                new Assenza { AziendaId = _d.AziendaA, DipendenteId = _operatore, Data = new DateOnly(2027, 3, 3), Tipo = TipoAssenza.Ferie, GiornataIntera = true });
            await db.SaveChangesAsync();
        });

        var p = await Leggi<PeriodoDto>(await _d.AdminA().GetAsync(A("periodi/2027/3")));
        var tipi = p.Anomalie.Where(a => a.DipendenteId == _operatore).Select(a => a.Tipo).ToHashSet();
        Assert.Contains(TipoAnomalia.GiornataLunga, tipi);
        Assert.Contains(TipoAnomalia.OreSuAssenza, tipi);
        Assert.Contains(TipoAnomalia.AttivitaInterneElevate, tipi);
        // 4 marzo: ferie a giornata intera, nessuna ora, nessuna anomalia. 5 marzo: giorno senza ore.
        Assert.DoesNotContain(p.Anomalie, a => a.Tipo == TipoAnomalia.GiornoSenzaOre && a.DipendenteId == _operatore && a.Data == new DateOnly(2027, 3, 4));
        Assert.Contains(p.Anomalie, a => a.Tipo == TipoAnomalia.GiornoSenzaOre && a.DipendenteId == _operatore && a.Data == new DateOnly(2027, 3, 5));
        // Weekend e oggi non sono giorni da segnalare.
        Assert.DoesNotContain(p.Anomalie, a => a.Tipo == TipoAnomalia.GiornoSenzaOre && a.Data is { } d && (d.DayOfWeek == DayOfWeek.Saturday || d >= Oggi));

        // Si ignora una per una: poi sparisce.
        var gl = p.Anomalie.First(a => a.Tipo == TipoAnomalia.GiornataLunga);
        Assert.Equal(HttpStatusCode.NoContent, (await _d.AdminA().PostAsJsonAsync(A($"periodi/2027/3/anomalie/{gl.Chiave}/ignora"), new { })).StatusCode);
        var dopo = await Leggi<PeriodoDto>(await _d.AdminA().GetAsync(A("periodi/2027/3")));
        Assert.DoesNotContain(dopo.Anomalie, a => a.Chiave == gl.Chiave);
        Assert.Equal(1, dopo.AnomalieIgnorate);
    }

    [Fact]
    public async Task Anomalie_non_bloccanti_richiedono_conferma()
    {
        await SeedCostoAsync(_operatore, new DateOnly(2027, 3, 1), 24m);
        await SeedOreAsync(_operatore, new DateOnly(2027, 3, 1), 60, _commessa);
        Assert.True((await PeriodoAsync("avvia-verifica")).IsSuccessStatusCode);
        var r = await PeriodoAsync("chiudi");
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Contains("anomalie da confermare", await ProblemaAsync(r));
    }

    // --- Assenze ---

    [Fact]
    public async Task Ferie_di_piu_giorni_escludono_festivi_e_weekend()
    {
        var r = await _d.OperatoreA().PostAsJsonAsync(B("assenze"), new { dal = new DateOnly(2027, 12, 22), al = new DateOnly(2027, 12, 31), tipo = "Ferie", giornataIntera = true });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var giorni = (await Leggi<List<AssenzaDto>>(r)).Select(a => a.Data.Day).ToList();
        Assert.Equal([22, 23, 24, 27, 28, 29, 30, 31], giorni);
    }

    [Fact]
    public async Task Permesso_a_ore_e_lavoro_nello_stesso_giorno()
    {
        var c = _d.OperatoreA();
        var r = await c.PostAsJsonAsync(B("assenze"), new { dal = Oggi, tipo = "Permesso", giornataIntera = false, minuti = 120 });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var ore = await RegistraAsync(c, Ore(Oggi, 360, _commessa));
        Assert.Empty(ore.Avvisi);
        // Una giornata intera esclude un permesso già registrato.
        var intera = await c.PostAsJsonAsync(B("assenze"), new { dal = Oggi, tipo = "Ferie", giornataIntera = true });
        Assert.Equal(HttpStatusCode.BadRequest, intera.StatusCode);
    }

    [Fact]
    public async Task Ore_in_un_giorno_di_assenza_intera_salvano_e_avvisano()
    {
        var c = _d.OperatoreA();
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync(B("assenze"), new { dal = Oggi, tipo = "Malattia", giornataIntera = true })).StatusCode);
        var ore = await RegistraAsync(c, Ore(Oggi, 60, _commessa));
        Assert.Contains(OreEndpoints.AvvisoAssenza, ore.Avvisi);
    }

    [Fact]
    public async Task Assenza_di_un_collega_o_di_un_altra_azienda()
    {
        var mia = await _f.LeggiAsync(async db =>
        {
            var a = new Assenza { AziendaId = _d.AziendaA, DipendenteId = _ufficio, Data = Oggi, Tipo = TipoAssenza.Malattia, GiornataIntera = true };
            db.Assenze.Add(a);
            await db.SaveChangesAsync();
            return a.Id;
        });
        var op = _d.OperatoreA();
        Assert.Equal(HttpStatusCode.NotFound, (await op.GetAsync(B($"assenze/{mia}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await op.DeleteAsync(B($"assenze/{mia}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await op.PutAsJsonAsync(B($"assenze/{mia}"), new { dal = Oggi, tipo = "Ferie", giornataIntera = true })).StatusCode);

        var altra = await _d.AdminA().PostAsJsonAsync(A("assenze"), new { dipendenteId = _operatoreB, dal = Oggi, tipo = "Ferie", giornataIntera = true });
        Assert.Equal(HttpStatusCode.BadRequest, altra.StatusCode);
        var perAltri = await _d.AdminA().PostAsJsonAsync(A("assenze"), new { dipendenteId = _operatore, dal = Oggi, tipo = "Ferie", giornataIntera = true });
        Assert.Equal(HttpStatusCode.Created, perAltri.StatusCode);
    }

    // --- 3.5 Tipo di assenza nascosto all'Ufficio ---

    [Fact]
    public async Task L_ufficio_vede_solo_assente()
    {
        await _d.OperatoreA().PostAsJsonAsync(B("assenze"), new { dal = Oggi, tipo = "Malattia", giornataIntera = true, note = "Influenza" });
        await _d.OperatoreA().PostAsJsonAsync(B("assenze"), new { dal = Oggi.AddDays(-1), tipo = "Permesso", giornataIntera = false, minuti = 120 });

        var r = await _d.UfficioA().GetAsync(G($"assenze?dal={Oggi.AddDays(-1):yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}"));
        var testo = await r.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("Assente", testo);
        foreach (var vietata in new[] { "Malattia", "Permesso", "Influenza", "tipo", "note" })
            Assert.DoesNotContain(vietata, testo, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, JsonDocument.Parse(testo).RootElement.GetArrayLength());

        // L'interessato e l'amministratore vedono il tipo; l'ufficio non entra nell'area amministrativa.
        Assert.Contains("Malattia", await _d.OperatoreA().GetStringAsync(B($"assenze?dal={Oggi:yyyy-MM-dd}")));
        Assert.Contains("Malattia", await _d.AdminA().GetStringAsync(A($"assenze?dal={Oggi:yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}")));
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.UfficioA().GetAsync(A($"assenze?dal={Oggi:yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}"))).StatusCode);
    }

    // --- Prospetto ---

    [Fact]
    public async Task Prospetto_con_giornata_part_time_ed_excel_provvisorio()
    {
        await _f.SeedAsync(async db =>
        {
            (await db.Dipendenti.IgnoreQueryFilters().FirstAsync(x => x.Id == _operatore)).OreGiornata = 4m;
            await db.SaveChangesAsync();
        });
        await SeedOreAsync(_operatore, new DateOnly(2027, 3, 2), 90, _commessa);
        await _d.OperatoreA().PostAsJsonAsync(B("assenze"), new { dal = new DateOnly(2027, 3, 3), tipo = "Ferie", giornataIntera = true });

        var admin = _d.AdminA();
        var p = await Leggi<ProspettoOreDto>(await admin.GetAsync(A("prospetto-ore?anno=2027&mese=3")));
        Assert.True(p.Provvisorio);
        var riga = p.Dipendenti.Single(x => x.Id == _operatore);
        Assert.Equal(90, riga.Totali.MinutiLavorati);
        Assert.Equal(240, riga.Totali.Assenze.Single(a => a.Tipo == TipoAssenza.Ferie).Minuti);

        var excel = await admin.GetAsync(A("prospetto-ore/excel?anno=2027&mese=3"));
        Assert.Equal(HttpStatusCode.OK, excel.StatusCode);
        Assert.Equal("Ore_2027-03.xlsx", excel.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        using var wb = new ClosedXML.Excel.XLWorkbook(await excel.Content.ReadAsStreamAsync());
        var ws = wb.Worksheets.First();
        Assert.Contains(ws.CellsUsed(), c => c.GetString().Contains("Provvisorio"));

        await SeedCostoAsync(_operatore, new DateOnly(2027, 1, 1), 24m);
        await ChiudiMeseAsync();
        Assert.False((await Leggi<ProspettoOreDto>(await admin.GetAsync(A("prospetto-ore?anno=2027&mese=3")))).Provvisorio);
        var chiuso = await admin.GetAsync(A("prospetto-ore/excel?anno=2027&mese=3"));
        using var wb2 = new ClosedXML.Excel.XLWorkbook(await chiuso.Content.ReadAsStreamAsync());
        Assert.DoesNotContain(wb2.Worksheets.First().CellsUsed(), c => c.GetString().Contains("Provvisorio"));
    }

    [Fact]
    public async Task Prospetto_solo_amministratore_e_della_propria_azienda()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.UfficioA().GetAsync(A("prospetto-ore?anno=2027&mese=3"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().GetAsync(A("prospetto-ore/excel?anno=2027&mese=3"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().GetAsync(A("prospetto-ore?anno=2027&mese=3"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _d.AdminA().GetAsync(A("prospetto-ore?anno=2027&mese=13"))).StatusCode);
    }

    // --- 3.7 Isolamento tra aziende ---

    [Fact]
    public async Task Le_ore_di_un_azienda_non_sono_visibili_all_altra()
    {
        var (cb, _, _) = await CreaCommessaAsync(_d.AziendaB);
        var rb = await _d.OperatoreB().PostAsJsonAsync($"/api/v1/aziende/{_d.AziendaB}/ore", Ore(Oggi, 60, cb));
        Assert.Equal(HttpStatusCode.Created, rb.StatusCode);
        var idB = (await Leggi<OreDto>(rb)).Id;
        await RegistraAsync(_d.OperatoreA(), Ore(Oggi, 60, _commessa));

        var elencoA = await Leggi<List<OreDto>>(await _d.AdminA().GetAsync(A($"ore?dal={Oggi:yyyy-MM-dd}&al={Oggi:yyyy-MM-dd}")));
        Assert.Single(elencoA);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminA().GetAsync(A($"ore/{idB}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminA().DeleteAsync(A($"ore/{idB}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminA().GetAsync(G($"commesse/{cb}/ore"))).StatusCode);
        // L'operatore di un'azienda non entra nelle rotte dell'altra.
        Assert.Equal(HttpStatusCode.NotFound, (await _d.OperatoreB().GetAsync(B("ore"))).StatusCode);
    }
}
