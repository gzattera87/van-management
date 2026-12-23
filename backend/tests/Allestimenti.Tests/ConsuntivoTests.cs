using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

public class CalcolatoreConsuntivoTests
{
    [Fact]
    public void Esempio_del_design()
    {
        var r = CalcolatoreConsuntivo.Calcola(new(1061.50m,
            [
                new(TipoVoceBudget.Manodopera, null, 1, "Impianto", 3, 180, 65.20m),
                new(TipoVoceBudget.Materiale, 1, null, "Batteria", 1, 0, 610m),
                new(TipoVoceBudget.Materiale, 2, null, "Cavo", 10, 0, 26m),
            ],
            [new(195, 25.50m, 1)],
            [new(1, 1, "Batteria", -1, -620m), new(2, 2, "Cavo", -12, -14.40m)],
            []));

        Assert.Equal(701.20m, r.Previsto.Totale);
        Assert.Equal(82.88m, r.Effettivo.Manodopera);
        Assert.Equal(634.40m, r.Effettivo.Materiali);
        Assert.Equal(717.28m, r.Effettivo.Totale);
        Assert.Equal(344.22m, r.Margine);
        Assert.False(r.Parziale);
        Assert.Equal(12m, r.Articoli.Single(a => a.ArticoloId == 2).Quantita);
    }

    [Fact]
    public void Minuteria_non_a_magazzino_conta_il_previsto()
    {
        var r = CalcolatoreConsuntivo.Calcola(new(100m,
            [new(TipoVoceBudget.Materiale, 3, null, "Viti", 80, 0, 8m, AMagazzino: false)], [], [], [50m]));

        Assert.Equal(8m, r.Effettivo.Materiali);
        Assert.Equal(50m, r.Effettivo.Altro);
        Assert.Equal(42m, r.Margine);
    }

    [Fact]
    public void Dati_mancanti_e_storni()
    {
        var r = CalcolatoreConsuntivo.Calcola(new(100m,
            [new(TipoVoceBudget.Materiale, 1, null, "Telo", 1, 0, null)],
            [new(90, null, null)],
            // Il movimento 1 è stornato: la coppia non conta, neppure senza costo.
            [new(1, 1, "Telo", -1, null), new(2, 1, "Telo", 1, null, StornoDiId: 1), new(3, 2, "Pompa", -1, null)],
            []));

        Assert.True(r.Parziale);
        Assert.Contains("1 h 30 min di ore senza costo orario", r.Mancanze);
        Assert.Contains("Materiali movimentati senza costo: Pompa", r.Mancanze);
        Assert.Contains("Voci di budget senza costo: Telo", r.Mancanze);
    }
}

[Collection("pg")]
public class ConsuntivoTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly DateOnly Ieri = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _u = null!;
    private HttpClient _admin = null!;
    private int _cliente;
    private int _operatore;
    private int _lavorazione;
    private int _batteria;
    private int _cavo;
    private int _pompa;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _u = _d.UfficioA();
        _admin = _d.AdminA();
        var s = new Soggetto { AziendaId = _d.AziendaA, Cognome = "Rossi", StatoCliente = StatoCliente.Cliente };
        await _f.SeedAsync(async db =>
        {
            db.Soggetti.Add(s);
            _operatore = await db.Dipendenti.IgnoreQueryFilters().Where(x => x.Email == _d.EmailOperatoreA)
                .Select(x => x.Id).SingleAsync();
            var lav = await db.TipiLavorazione.IgnoreQueryFilters().Where(x => x.AziendaId == _d.AziendaA)
                .OrderBy(x => x.Ordine).FirstAsync();
            lav.TariffaOraria = 42m;
            lav.CostoOrarioStandard = 20m;
            _lavorazione = lav.Id;
            db.CostiDipendenti.Add(new CostoDipendente
            {
                AziendaId = _d.AziendaA, DipendenteId = _operatore, Dal = new DateOnly(2020, 1, 1), CostoOrario = 25.50m,
            });
            await db.SaveChangesAsync();
        });
        _cliente = s.Id;
        _batteria = await ArticoloAsync("BAT", 620m, 900m);
        _cavo = await ArticoloAsync("CAV", 1.20m, 3m);
        _pompa = await ArticoloAsync("POM", 40m, 95m);
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private string A => $"/api/v1/aziende/{_d.AziendaA}";
    private string G(int commessa, string cosa = "consuntivo") => $"{A}/gestione/commesse/{commessa}/{cosa}";
    private string Ad(int commessa, string cosa = "consuntivo") => $"{A}/admin/commesse/{commessa}/{cosa}";

    private static async Task<T> Leggi<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task Stato(HttpStatusCode atteso, Task<HttpResponseMessage> richiesta)
    {
        var r = await richiesta;
        Assert.True(r.StatusCode == atteso, $"{(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
    }

    private Task<ConsuntivoDto> ConsuntivoAsync(int commessa, bool admin = false)
        => Task.Run(async () => await Leggi<ConsuntivoDto>(admin
            ? await _admin.GetAsync(Ad(commessa))
            : await _u.GetAsync(G(commessa))));

    private async Task<int> ArticoloAsync(string codice, decimal? costo, decimal prezzo)
    {
        var unita = await _f.UnitaIdAsync(_d.AziendaA, "pz");
        var id = 0;
        await _f.SeedAsync(async db =>
        {
            var aliquota = await db.AliquoteIva.IgnoreQueryFilters()
                .FirstAsync(x => x.AziendaId == _d.AziendaA && x.Predefinita);
            var a = new Articolo
            {
                AziendaId = _d.AziendaA, Codice = codice, Descrizione = "Articolo " + codice, UnitaMisuraId = unita,
                PrezzoListino = prezzo, Costo = costo, AliquotaIvaId = aliquota.Id, GestitoAMagazzino = true,
            };
            db.Articoli.Add(a);
            await db.SaveChangesAsync();
            id = a.Id;
        });
        return id;
    }

    private int _numero;

    /// <summary>Senza ricavo: un Intervento senza preventivo. Con: la commessa nasce da un preventivo accettato.</summary>
    private async Task<int> CommessaAsync(decimal? ricavo = null, DateOnly? consegna = null, params VoceBudget[] voci)
    {
        var numero = ++_numero;
        var id = 0;
        await _f.SeedAsync(async db =>
        {
            int? preventivoId = null;
            if (ricavo is not null)
            {
                var p = new Preventivo
                {
                    AziendaId = _d.AziendaA, SoggettoId = _cliente, Anno = 2026, Numero = numero, Oggetto = "Lavoro",
                    Stato = StatoPreventivo.Accettato,
                };
                db.Preventivi.Add(p);
                await db.SaveChangesAsync();
                preventivoId = p.Id;
                foreach (var v in voci) v.PreventivoId = p.Id;
            }
            var c = new Commessa
            {
                AziendaId = _d.AziendaA, Anno = 2026, Numero = numero, Tipo = TipoCommessa.Intervento, SoggettoId = _cliente,
                Titolo = "Impianto", Stato = StatoCommessa.InLavorazione, PreventivoId = preventivoId,
                RicavoPrevisto = ricavo ?? 0, ConsegnaPrevista = consegna, Voci = [.. voci],
            };
            db.Commesse.Add(c);
            await db.SaveChangesAsync();
            id = c.Id;
        });
        return id;
    }

    private VoceBudget Manodopera(int minuti, decimal costo) => new()
    {
        Tipo = TipoVoceBudget.Manodopera, TipoLavorazioneId = _lavorazione, Descrizione = "Impianto",
        Quantita = minuti / 60m, Minuti = minuti, Costo = costo,
    };

    private static VoceBudget Materiale(int articolo, decimal quantita, decimal costo) => new()
    {
        Tipo = TipoVoceBudget.Materiale, ArticoloId = articolo, Descrizione = "Materiale", Quantita = quantita, Costo = costo,
    };

    private object Ore(int commessa, int minuti, DateOnly? data = null, int? lavorazione = null) => new
    {
        dipendenteId = _operatore, data = data ?? Ieri, commessaId = commessa, minuti,
        tipoLavorazioneId = lavorazione ?? _lavorazione,
    };

    private async Task<OreDto> RegistraOreAsync(int commessa, int minuti, DateOnly? data = null)
        => await Leggi<OreDto>(await _admin.PostAsJsonAsync($"{A}/admin/ore", Ore(commessa, minuti, data)));

    private Task<HttpResponseMessage> MuoviAsync(int commessa, int articolo, decimal quantita, string cosa = "prelievi")
        => _d.OperatoreA().PostAsJsonAsync($"{A}/commesse/{commessa}/{cosa}",
            new { righe = new[] { new { articoloId = articolo, quantita, chiaveClient = Guid.NewGuid() } } });

    private static object Costo(decimal importo, int? fornitore = null) => new
    {
        tipo = "LavorazioneEsterna", descrizione = "Verniciatura", data = Ieri, importo, fornitoreId = fornitore,
    };

    private async Task ConsegnaAsync(int commessa)
    {
        await Leggi<CommessaDto>(await _u.PostAsJsonAsync(G(commessa, "stato"), new { stato = "Completata", confermaFasi = true }));
        await Leggi<CommessaDto>(await _u.PostAsJsonAsync(G(commessa, "stato"), new { stato = "Consegnata" }));
    }

    /// <summary>La commessa dell'esempio del design D2, con ore e prelievi registrati.</summary>
    private async Task<int> EsempioAsync()
    {
        var id = await CommessaAsync(1061.50m, null, Manodopera(180, 65.20m), Materiale(_batteria, 1, 610m),
            Materiale(_cavo, 10, 26m));
        await RegistraOreAsync(id, 195);
        await Leggi<JsonElement>(await MuoviAsync(id, _batteria, 1));
        await Leggi<JsonElement>(await MuoviAsync(id, _cavo, 12));
        return id;
    }

    [Fact]
    public async Task Amministratore_vede_il_costo_reale_e_l_ufficio_la_stima()
    {
        var id = await EsempioAsync();

        var reale = await ConsuntivoAsync(id, admin: true);
        Assert.False(reale.Stima);
        Assert.Equal(82.88m, reale.Effettivo.Manodopera);
        Assert.Equal(717.28m, reale.Effettivo.Totale);
        Assert.Equal(344.22m, reale.Margine);
        Assert.Equal(360.30m, reale.MarginePrevisto);

        var risposta = await _u.GetAsync(G(id));
        var testo = await risposta.Content.ReadAsStringAsync();
        var stima = await Leggi<ConsuntivoDto>(risposta);
        Assert.True(stima.Stima);
        Assert.Equal(65m, stima.Effettivo.Manodopera); // 195 minuti a 20 € standard
        Assert.Equal(65m, stima.Lavorazioni.Single().Costo);
        Assert.DoesNotContain("82.88", testo);
        Assert.DoesNotContain("25.5", testo);

        await Stato(HttpStatusCode.Forbidden, _u.GetAsync(Ad(id)));
        await Stato(HttpStatusCode.Forbidden, _u.GetAsync($"{A}/admin/cruscotto?dal={Ieri:yyyy-MM-dd}&al={Ieri:yyyy-MM-dd}"));
        await Stato(HttpStatusCode.Forbidden, _d.OperatoreA().GetAsync(G(id)));
        await Stato(HttpStatusCode.Forbidden, _d.OperatoreA().GetAsync(Ad(id)));
        await Stato(HttpStatusCode.Forbidden, _d.OperatoreA().GetAsync($"{A}/gestione/cruscotto"));
        await Stato(HttpStatusCode.Forbidden, _d.OperatoreA().GetAsync(G(id, "costi")));
        await Stato(HttpStatusCode.Forbidden, _u.PostAsJsonAsync(Ad(id, "consuntivo/chiudi"), new { conferma = true }));

        var cruscotto = await (await _u.GetAsync($"{A}/gestione/cruscotto")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("costo", cruscotto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("margine", cruscotto, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Mese_chiuso_usa_il_costo_applicato_e_senza_costo_e_parziale()
    {
        var id = await CommessaAsync(1000m);
        var vecchia = new DateOnly(2025, 3, 10);
        await RegistraOreAsync(id, 60, vecchia);
        await _f.SeedAsync(async db =>
        {
            db.PeriodiMensili.Add(new PeriodoMensile { AziendaId = _d.AziendaA, Anno = 2025, Mese = 3, Stato = StatoPeriodo.Chiuso });
            await db.SaveChangesAsync();
            await db.RegistrazioniOre.IgnoreQueryFilters().Where(r => r.CommessaId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.CostoOrarioApplicato, 30m));
        });
        Assert.Equal(30m, (await ConsuntivoAsync(id, admin: true)).Effettivo.Manodopera);

        // Aperto: vale il costo in vigore quel giorno; prima della prima decorrenza non ce n'è.
        await _f.SeedAsync(db => db.PeriodiMensili.IgnoreQueryFilters().ExecuteDeleteAsync());
        Assert.Equal(25.50m, (await ConsuntivoAsync(id, admin: true)).Effettivo.Manodopera);
        await _f.SeedAsync(db => db.CostiDipendenti.IgnoreQueryFilters()
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Dal, new DateOnly(2026, 1, 1))));
        var senza = await ConsuntivoAsync(id, admin: true);
        Assert.True(senza.Parziale);
        Assert.Contains("1 h di ore senza costo orario", senza.Mancanze);

        var telo = await ArticoloAsync("TEL", null, 10m);
        await Leggi<JsonElement>(await MuoviAsync(id, telo, 1));
        Assert.Contains("Materiali movimentati senza costo: Articolo TEL", (await ConsuntivoAsync(id)).Mancanze);
    }

    [Fact]
    public async Task Proposta_con_resi_ricarico_e_righe_modificabili()
    {
        var id = await CommessaAsync();
        await RegistraOreAsync(id, 90);
        await Leggi<JsonElement>(await MuoviAsync(id, _pompa, 1));
        await Leggi<JsonElement>(await MuoviAsync(id, _cavo, 5));
        await Leggi<JsonElement>(await MuoviAsync(id, _cavo, 2, "resi"));
        await Leggi<CostoCommessaDto>(await _u.PostAsJsonAsync(G(id, "costi"), Costo(450m)));

        // Prima della fattura il ricavo è la proposta: 95 + 9 + 63 + 450.
        var prima = await ConsuntivoAsync(id);
        Assert.Equal(OrigineRicavo.DaFatturare, prima.OrigineRicavo);
        Assert.Equal(617m, prima.Ricavo);
        Assert.Equal(617m, prima.Residuo);
        Assert.Null(prima.MarginePrevisto);

        var f = await Leggi<FatturaDto>(await _u.PostAsJsonAsync(G(id, "fatture/consuntivo"), new { ricaricoEsterni = 10 }));
        Assert.Equal([9m, 95m, 63m, 495m], f.Righe.Select(r => r.Importo));
        Assert.Equal(3m, f.Righe[0].Quantita);
        Assert.Equal(1.5m, f.Righe[2].Quantita);
        Assert.True(f.RigheModificabili);
        await Stato(HttpStatusCode.Conflict, _u.PostAsJsonAsync(G(id, "fatture/consuntivo"), new { }));

        var salvata = await Leggi<FatturaDto>(await _u.PutAsJsonAsync($"{A}/gestione/fatture/{f.Id}", new
        {
            soggettoId = _cliente, modalitaPagamento = "MP05", xmin = f.Xmin,
            righe = new[] { new { descrizione = "Pompa", quantita = 1, prezzoUnitario = 90, aliquotaIvaId = f.Righe[0].AliquotaIvaId } },
        }));
        Assert.Equal(90m, salvata.Imponibile);
        var dopo = await ConsuntivoAsync(id);
        Assert.Equal(OrigineRicavo.Fatturato, dopo.OrigineRicavo);
        Assert.Equal(90m, dopo.Ricavo);

        var conPreventivo = await CommessaAsync(100m);
        await Stato(HttpStatusCode.Conflict, _u.PostAsJsonAsync(G(conPreventivo, "fatture/consuntivo"), new { }));
    }

    [Fact]
    public async Task Chiusura_blocchi_e_riapertura()
    {
        var id = await EsempioAsync();
        var ora = await RegistraOreAsync(id, 15);
        var costo = await Leggi<CostoCommessaDto>(await _u.PostAsJsonAsync(G(id, "costi"), Costo(10m)));
        var movimento = await _f.LeggiAsync(db => db.MovimentiMagazzino.IgnoreQueryFilters().Where(m => m.CommessaId == id)
            .Select(m => m.Id).FirstAsync());
        var chiudi = Ad(id, "consuntivo/chiudi");

        await Stato(HttpStatusCode.Conflict, _admin.PostAsJsonAsync(chiudi, new { conferma = true })); // non consegnata
        await ConsegnaAsync(id);
        var rifiuto = await _admin.PostAsJsonAsync(chiudi, new { });
        Assert.Equal(HttpStatusCode.Conflict, rifiuto.StatusCode);
        var problema = await rifiuto.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1061.50m, problema.GetProperty("residuo").GetDecimal());

        var chiuso = await Leggi<ConsuntivoDto>(await _admin.PostAsJsonAsync(chiudi, new { conferma = true }));
        Assert.True(chiuso.Chiuso);

        await Stato(HttpStatusCode.Conflict, _admin.PostAsJsonAsync($"{A}/admin/ore", Ore(id, 15)));
        await Stato(HttpStatusCode.Conflict, _admin.PutAsJsonAsync($"{A}/admin/ore/{ora.Id}", Ore(id, 30)));
        await Stato(HttpStatusCode.Conflict, _admin.DeleteAsync($"{A}/admin/ore/{ora.Id}"));
        await Stato(HttpStatusCode.Conflict, MuoviAsync(id, _cavo, 1));
        await Stato(HttpStatusCode.Conflict, MuoviAsync(id, _cavo, 1, "resi"));
        await Stato(HttpStatusCode.Conflict, _u.PostAsync($"{A}/gestione/magazzino/movimenti/{movimento}/storna", null));
        await Stato(HttpStatusCode.Conflict, _u.PostAsJsonAsync(G(id, "costi"), Costo(5m)));
        await Stato(HttpStatusCode.Conflict, _u.PutAsJsonAsync(G(id, $"costi/{costo.Id}"), Costo(5m)));
        await Stato(HttpStatusCode.Conflict, _u.DeleteAsync(G(id, $"costi/{costo.Id}")));
        await Stato(HttpStatusCode.Conflict, _admin.PostAsJsonAsync(G(id, "stato"), new { stato = "InLavorazione" }));

        // La fotografia non cambia con il costo orario.
        await _f.SeedAsync(db => db.CostiDipendenti.IgnoreQueryFilters()
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.CostoOrario, 40m)));
        Assert.Equal(chiuso.Effettivo.Manodopera, (await ConsuntivoAsync(id, admin: true)).Effettivo.Manodopera);
        Assert.Equal(70m, (await ConsuntivoAsync(id)).Effettivo.Manodopera);

        var riapri = Ad(id, "consuntivo/riapri");
        await Stato(HttpStatusCode.BadRequest, _admin.PostAsJsonAsync(riapri, new { motivo = " " }));
        var riaperto = await Leggi<ConsuntivoDto>(await _admin.PostAsJsonAsync(riapri, new { motivo = "Ore dimenticate" }));
        Assert.False(riaperto.Chiuso);
        Assert.Equal("Ore dimenticate", riaperto.MotivoRiapertura);
        Assert.Equal(140m, riaperto.Effettivo.Manodopera); // 210 minuti a 40 €
        await RegistraOreAsync(id, 15);
    }

    [Fact]
    public async Task Isolamento_tra_aziende()
    {
        var id = await EsempioAsync();
        var fornitoreB = new Soggetto { AziendaId = _d.AziendaB, Denominazione = "Fornitore B", Fornitore = true };
        await _f.SeedAsync(async db => { db.Soggetti.Add(fornitoreB); await db.SaveChangesAsync(); });
        await Stato(HttpStatusCode.BadRequest, _u.PostAsJsonAsync(G(id, "costi"), Costo(450m, fornitoreB.Id)));

        var b = _d.AdminB();
        var rotta = $"/api/v1/aziende/{_d.AziendaB}";
        await Stato(HttpStatusCode.NotFound, b.GetAsync($"{rotta}/gestione/commesse/{id}/consuntivo"));
        await Stato(HttpStatusCode.NotFound, b.GetAsync($"{rotta}/admin/commesse/{id}/consuntivo"));
        await Stato(HttpStatusCode.NotFound, b.GetAsync($"{rotta}/gestione/commesse/{id}/costi"));
        await Stato(HttpStatusCode.NotFound, b.PostAsJsonAsync($"{rotta}/gestione/commesse/{id}/costi", Costo(1m)));
        await Stato(HttpStatusCode.NotFound, b.PostAsJsonAsync($"{rotta}/gestione/commesse/{id}/fatture/consuntivo", new { }));
        await Stato(HttpStatusCode.NotFound, b.PostAsJsonAsync($"{rotta}/admin/commesse/{id}/consuntivo/chiudi", new { }));
        await Stato(HttpStatusCode.NotFound, b.GetAsync(G(id)));

        var situazione = await Leggi<CruscottoDto>(await b.GetAsync($"{rotta}/gestione/cruscotto"));
        Assert.Empty(situazione.Stati);
        Assert.Equal(0, situazione.Residuo);
    }

    [Fact]
    public async Task Cruscotto_ritardi_residui_e_risultati()
    {
        var oggi = Ieri.AddDays(1);
        var inRitardo = await CommessaAsync(500m, oggi.AddDays(-3));
        var id = await CommessaAsync(1000m, null, Manodopera(600, 200m));
        await RegistraOreAsync(id, 750);
        await ConsegnaAsync(id);

        var s = await Leggi<CruscottoDto>(await _u.GetAsync($"{A}/gestione/cruscotto"));
        var ritardo = Assert.Single(s.InRitardo);
        Assert.Equal(inRitardo, ritardo.Commessa.Id);
        Assert.InRange(ritardo.Giorni, 2, 4);
        Assert.Equal(1000m, Assert.Single(s.Consegnate).Importo);
        Assert.Equal(1500m, s.Residuo);
        Assert.True(Assert.Single(s.SenzaRegistrazioni).SenzaPrelievi);

        var periodo = $"{A}/admin/cruscotto?dal={oggi.AddDays(-7):yyyy-MM-dd}&al={oggi.AddDays(1):yyyy-MM-dd}";
        var r = await Leggi<RisultatiDto>(await _admin.GetAsync(periodo));
        var margine = Assert.Single(r.Commesse);
        Assert.True(margine.Provvisorio);
        Assert.Equal(1000m - 318.75m, margine.Margine); // 12,5 ore a 25,50 €
        Assert.Equal(25m, Assert.Single(r.Lavorazioni).Percentuale);

        await Leggi<ConsuntivoDto>(await _admin.PostAsJsonAsync(Ad(id, "consuntivo/chiudi"), new { conferma = true }));
        r = await Leggi<RisultatiDto>(await _admin.GetAsync(periodo));
        Assert.False(Assert.Single(r.Commesse).Provvisorio);
    }
}
