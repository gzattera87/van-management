using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

[Collection("pg")]
public class StipendiTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    // Mercoledì 10 marzo 2027.
    private readonly FakeTimeProvider _orologio = new(new DateTimeOffset(2027, 3, 10, 9, 0, 0, TimeSpan.Zero));
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _c = null!;
    /// <summary>L'operatore dell'azienda A e quello della B.</summary>
    private int _op;
    private int _opB;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg, orologio: _orologio);
        _d = await _f.CreaDueAziendeAsync();
        _c = _d.AdminA();
        _op = await IdDipendenteAsync(_d.EmailOperatoreA);
        _opB = await IdDipendenteAsync(_d.EmailOperatoreB);
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private Task<int> IdDipendenteAsync(string email)
        => _f.LeggiAsync(db => db.Dipendenti.IgnoreQueryFilters().Where(x => x.Email == email).Select(x => x.Id).SingleAsync());

    private string A(string percorso, int? azienda = null) => $"/api/v1/aziende/{azienda ?? _d.AziendaA}/admin{percorso}";

    private static async Task<T> Leggi<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private Task<HttpResponseMessage> Salva(params CompensoRequest[] righe)
        => _c.PutAsJsonAsync(A("/stipendi/2027/3"), new StipendiMeseRequest([.. righe]), Json);

    private async Task<StipendiMeseDto> Tabella(int anno = 2027, int mese = 3)
        => await Leggi<StipendiMeseDto>(await _c.GetAsync(A($"/stipendi?anno={anno}&mese={mese}")));

    private Task<CostoEffettivoDto> Effettivo(int dipendente)
        => _c.GetFromJsonAsync<CostoEffettivoDto>(A($"/dipendenti/{dipendente}/costo-effettivo"), Json)!;

    /// <summary>I mesi chiusi fino a febbraio 2027, ciascuno con un compenso e le ore (480 minuti al giorno al più).</summary>
    private Task SeedMesiAsync(int quanti, decimal? costoMensile = 2900m, int minuti = 145 * 60, int? dipendente = null)
        => _f.SeedAsync(async db =>
        {
            var id = dipendente ?? _op;
            for (var i = 0; i < quanti; i++)
            {
                var mese = new DateOnly(2027, 2, 1).AddMonths(-i);
                db.PeriodiMensili.Add(new PeriodoMensile
                {
                    AziendaId = _d.AziendaA, Anno = (short)mese.Year, Mese = (short)mese.Month, Stato = StatoPeriodo.Chiuso,
                });
                db.CompensiMensili.Add(new CompensoMensile
                {
                    AziendaId = _d.AziendaA, DipendenteId = id, Anno = (short)mese.Year, Mese = (short)mese.Month,
                    Tipo = TipoCompenso.Ordinario, Netto = 1500m, CostoAzienda = costoMensile,
                });
                for (var (giorno, resto) = (0, minuti); resto > 0; giorno++, resto -= 480)
                    db.RegistrazioniOre.Add(new RegistrazioneOre
                    {
                        AziendaId = _d.AziendaA, DipendenteId = id, Data = mese.AddDays(giorno), Minuti = Math.Min(480, resto),
                        Note = "Riordino", CostoOrarioApplicato = 18m,
                    });
            }
            await db.SaveChangesAsync();
        });

    // --- Tabella del mese ---

    [Fact]
    public async Task La_tabella_ha_una_riga_per_ogni_attivo_e_per_chi_ha_lavorato_nel_mese()
    {
        var vuota = await Tabella();
        Assert.Equal(3, vuota.Righe.Count);
        Assert.All(vuota.Righe, r => Assert.Empty(r.Compensi));

        await _f.SeedAsync(async db =>
        {
            (await db.Dipendenti.IgnoreQueryFilters().SingleAsync(x => x.Id == _op)).Attivo = false;
            await db.SaveChangesAsync();
        });
        Assert.DoesNotContain((await Tabella()).Righe, r => r.DipendenteId == _op);

        await _f.SeedAsync(async db =>
        {
            db.RegistrazioniOre.Add(new RegistrazioneOre
            {
                AziendaId = _d.AziendaA, DipendenteId = _op, Data = new DateOnly(2027, 3, 2), Minuti = 60, Note = "Riordino",
            });
            await db.SaveChangesAsync();
        });
        Assert.False(Assert.Single((await Tabella()).Righe, r => r.DipendenteId == _op).Attivo);
    }

    [Fact]
    public async Task Salva_segnala_incompleti_modifica_ed_elimina_solo_le_righe_inviate()
    {
        var tabella = await Leggi<StipendiMeseDto>(await Salva(new CompensoRequest(_op, TipoCompenso.Ordinario, 1500m),
            new CompensoRequest(_op, TipoCompenso.Quattordicesima, 1400m, 1800m, 2400m)));
        var compensi = tabella.Righe.Single(r => r.DipendenteId == _op).Compensi;
        Assert.True(compensi[0].Incompleto);
        Assert.False(compensi[1].Incompleto);

        tabella = await Leggi<StipendiMeseDto>(await Salva(
            new CompensoRequest(_op, TipoCompenso.Ordinario, 1500m, 2000m, 2600m, Note: " conguaglio ")));
        compensi = tabella.Righe.Single(r => r.DipendenteId == _op).Compensi;
        Assert.Equal(2, compensi.Count);
        Assert.Equal((2600m, "conguaglio", false), (compensi[0].CostoAzienda, compensi[0].Note, compensi[0].Incompleto));

        // Svuotata, la riga si elimina davvero.
        await Leggi<StipendiMeseDto>(await Salva(new CompensoRequest(_op, TipoCompenso.Ordinario)));
        var rimasti = await _f.LeggiAsync(db => db.CompensiMensili.IgnoreQueryFilters().ToListAsync());
        Assert.Equal(TipoCompenso.Quattordicesima, Assert.Single(rimasti).Tipo);
    }

    [Theory]
    [InlineData(1600, 1500, null)]
    [InlineData(1500, 2000, 1900)]
    [InlineData(1500, null, 1400)]
    [InlineData(null, 2000, 2600)]
    [InlineData(-1, null, null)]
    public async Task Importi_incoerenti_o_senza_netto_danno_400(int? netto, int? lordo, int? costo)
    {
        var r = await Salva(new CompensoRequest(_op, TipoCompenso.Ordinario, netto, lordo, costo));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Negli_altri_importi_i_valori_possono_essere_in_qualsiasi_ordine()
        => await Leggi<StipendiMeseDto>(await Salva(new CompensoRequest(_op, TipoCompenso.Altro, 300m, 100m, 100m)));

    [Fact]
    public async Task Un_solo_compenso_per_tipo_e_mese()
    {
        var doppio = await Salva(new CompensoRequest(_op, TipoCompenso.Ordinario, 1500m),
            new CompensoRequest(_op, TipoCompenso.Ordinario, 1600m));
        Assert.Equal(HttpStatusCode.BadRequest, doppio.StatusCode);

        await Leggi<StipendiMeseDto>(await Salva(new CompensoRequest(_op, TipoCompenso.Ordinario, 1500m)));
        await Leggi<StipendiMeseDto>(await Salva(new CompensoRequest(_op, TipoCompenso.Ordinario, 1600m)));
        Assert.Equal(1600m, (await _f.LeggiAsync(db => db.CompensiMensili.IgnoreQueryFilters().SingleAsync())).Netto);

        await Assert.ThrowsAsync<DbUpdateException>(() => _f.SeedAsync(async db =>
        {
            db.CompensiMensili.Add(new CompensoMensile
            {
                AziendaId = _d.AziendaA, DipendenteId = _op, Anno = 2027, Mese = 3, Tipo = TipoCompenso.Ordinario, Netto = 1m,
            });
            await db.SaveChangesAsync();
        }));
    }

    [Fact]
    public async Task Segna_pagati_piu_compensi_con_la_stessa_data()
    {
        var admin = await IdDipendenteAsync(_d.EmailAdminA);
        var ufficio = await IdDipendenteAsync(_d.EmailUfficioA);
        var tabella = await Leggi<StipendiMeseDto>(await Salva(new CompensoRequest(_op, TipoCompenso.Ordinario, 1500m),
            new CompensoRequest(admin, TipoCompenso.Ordinario, 1600m), new CompensoRequest(ufficio, TipoCompenso.Ordinario, 1700m)));
        var ids = tabella.Righe.SelectMany(r => r.Compensi).Select(c => c.Id).ToList();
        var data = new DateOnly(2027, 3, 10);

        var senzaData = await _c.PostAsJsonAsync(A("/stipendi/paga"), new PagaStipendiRequest(ids, null));
        Assert.Equal(HttpStatusCode.BadRequest, senzaData.StatusCode);
        var r = await _c.PostAsJsonAsync(A("/stipendi/paga"), new PagaStipendiRequest(ids, data));
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);

        var compensi = (await Tabella()).Righe.SelectMany(x => x.Compensi).ToList();
        Assert.Equal(3, compensi.Count);
        Assert.All(compensi, c => Assert.Equal(data, c.PagatoIl));
    }

    // --- Costo orario effettivo ---

    [Fact]
    public async Task Esempio_del_design_20_euro_ora_e_nuova_decorrenza_senza_toccare_i_mesi_chiusi()
    {
        await SeedMesiAsync(12);

        var x = await Effettivo(_op);
        Assert.Equal((12, 34800m, 1740 * 60, 20m), (x.Mesi, x.CostoAzienda, x.Minuti, x.CostoOrario));
        Assert.Null(x.CostoInUso);
        Assert.Equal(new DateOnly(2027, 3, 1), x.PropostaDal);

        var r = await _c.PostAsJsonAsync(A($"/dipendenti/{_op}/costi"), new CostoRequest(new DateOnly(2027, 4, 1), x.CostoOrario));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var applicati = await _f.LeggiAsync(db => db.RegistrazioniOre.IgnoreQueryFilters()
            .Select(o => o.CostoOrarioApplicato).Distinct().ToListAsync());
        Assert.Equal(18m, Assert.Single(applicati));
    }

    [Fact]
    public async Task Con_meno_di_3_mesi_completi_non_si_propone_un_valore()
    {
        await SeedMesiAsync(2);
        var x = await Effettivo(_op);
        Assert.Equal(2, x.Mesi);
        Assert.Null(x.CostoOrario);
    }

    [Fact]
    public async Task Un_mese_senza_costo_azienda_non_conta_e_con_3_mesi_il_valore_c_e()
    {
        await SeedMesiAsync(4);
        await _f.SeedAsync(async db =>
        {
            var c = await db.CompensiMensili.IgnoreQueryFilters().SingleAsync(c => c.Mese == 2);
            c.CostoAzienda = null;
            await db.SaveChangesAsync();
        });
        var x = await Effettivo(_op);
        Assert.Equal((3, 8700m, 435 * 60, 20m), (x.Mesi, x.CostoAzienda, x.Minuti, x.CostoOrario));
    }

    [Fact]
    public async Task Senza_ore_non_si_propone_un_valore()
    {
        await SeedMesiAsync(3, minuti: 0);
        var x = await Effettivo(_op);
        Assert.Equal((3, 0), (x.Mesi, x.Minuti));
        Assert.Null(x.CostoOrario);
    }

    [Fact]
    public void Contano_le_mensilita_aggiuntive_e_non_i_mesi_senza_ordinario()
    {
        CompensoMensile C(TipoCompenso tipo, decimal costo) => new() { Tipo = tipo, CostoAzienda = costo };
        var x = CalcolatoreCostoOrario.Calcola(
        [
            new(2027, 1, [C(TipoCompenso.Ordinario, 1000m), C(TipoCompenso.Tredicesima, 1000m)], 6000),
            new(2027, 2, [C(TipoCompenso.Ordinario, 1000m)], 6000),
            new(2027, 3, [C(TipoCompenso.Ordinario, 1000m)], 6000),
            new(2027, 4, [C(TipoCompenso.Altro, 500m)], 6000),
        ]);
        Assert.Equal((3, 4000m, 18000, 13.3333m), (x.Mesi, x.CostoAzienda, x.Minuti, x.CostoOrario));
    }

    // --- Riservatezza ---

    [Fact]
    public async Task Ufficio_e_operatore_403_su_ogni_rotta()
    {
        foreach (var client in new[] { _d.UfficioA(), _d.OperatoreA() })
        {
            foreach (var percorso in new[] { "/stipendi?anno=2027&mese=3", $"/dipendenti/{_op}/costo-effettivo", "/scadenze/previsione" })
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(A(percorso))).StatusCode);
            var put = await client.PutAsJsonAsync(A("/stipendi/2027/3"), new StipendiMeseRequest([]));
            Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
            var paga = await client.PostAsJsonAsync(A("/stipendi/paga"), new PagaStipendiRequest([1], new DateOnly(2027, 3, 10)));
            Assert.Equal(HttpStatusCode.Forbidden, paga.StatusCode);
        }
    }

    [Fact]
    public async Task La_previsione_dell_ufficio_non_ha_stipendi_ne_indizi()
    {
        var percorso = $"/api/v1/aziende/{_d.AziendaA}/gestione/scadenze/previsione?saldo=1000";
        var prima = await _d.UfficioA().GetStringAsync(percorso);

        await Leggi<StipendiMeseDto>(await Salva(new CompensoRequest(_op, TipoCompenso.Ordinario, 1234.56m),
            new CompensoRequest(_op, TipoCompenso.Altro, 100m, PagatoIl: new DateOnly(2027, 3, 1))));

        var dopo = await _d.UfficioA().GetStringAsync(percorso);
        Assert.Equal(prima, dopo);
        Assert.DoesNotContain("stipend", dopo, StringComparison.OrdinalIgnoreCase);

        var admin = await Leggi<PrevisioneConStipendiDto>(await _c.GetAsync(A("/scadenze/previsione?saldo=1000")));
        Assert.Equal(1234.56m, admin.Stipendi);
        Assert.Equal(1000m, admin.Settimane[^1].Saldo);
    }

    [Fact]
    public async Task Gli_importi_non_finiscono_nei_log()
    {
        var log = new RaccoltaLog();
        await using var app = _f.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddLogging(l => l.AddProvider(log))));
        var c = app.CreateClient();
        c.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AppFactory.Token("uid-" + _d.EmailAdminA, _d.EmailAdminA));

        var righe = new StipendiMeseRequest([new(_op, TipoCompenso.Ordinario, 1234.56m, 2345.67m, 3456.78m)]);
        var salvata = await Leggi<StipendiMeseDto>(await c.PutAsJsonAsync(A("/stipendi/2027/3"), righe, Json));
        var id = salvata.Righe.SelectMany(r => r.Compensi).Single().Id;
        await c.PostAsJsonAsync(A("/stipendi/paga"), new PagaStipendiRequest([id], new DateOnly(2027, 3, 10)));
        await c.GetAsync(A("/stipendi?anno=2027&mese=3"));
        await c.GetAsync(A("/scadenze/previsione"));
        // Anche una richiesta rifiutata non scrive ciò che ha ricevuto.
        await c.PutAsJsonAsync(A("/stipendi/2027/3"),
            new StipendiMeseRequest([new(_op, TipoCompenso.Ordinario, 4567.89m, 1m)]), Json);

        Assert.Contains(log.Righe, r => r.Contains("CompensiMensili"));
        foreach (var importo in new[] { "1234", "2345", "3456", "4567" })
            Assert.DoesNotContain(log.Righe, r => r.Contains(importo + ".") || r.Contains(importo + ","));
    }

    // --- Aziende ---

    [Fact]
    public async Task Le_aziende_restano_isolate()
    {
        var altrui = await Salva(new CompensoRequest(_opB, TipoCompenso.Ordinario, 1500m));
        Assert.Equal(HttpStatusCode.BadRequest, altrui.StatusCode);

        var salvata = await Leggi<StipendiMeseDto>(await Salva(new CompensoRequest(_op, TipoCompenso.Ordinario, 1500m)));
        var id = salvata.Righe.SelectMany(r => r.Compensi).Single().Id;
        var adminB = _d.AdminB();

        Assert.Equal(HttpStatusCode.NotFound, (await adminB.GetAsync(A("/stipendi?anno=2027&mese=3"))).StatusCode);
        var diB = await Leggi<StipendiMeseDto>(await adminB.GetAsync(A("/stipendi?anno=2027&mese=3", _d.AziendaB)));
        Assert.All(diB.Righe, r => Assert.Empty(r.Compensi));
        var paga = await adminB.PostAsJsonAsync(A("/stipendi/paga", _d.AziendaB),
            new PagaStipendiRequest([id], new DateOnly(2027, 3, 10)));
        Assert.Equal(HttpStatusCode.BadRequest, paga.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await adminB.GetAsync(A($"/dipendenti/{_op}/costo-effettivo", _d.AziendaB))).StatusCode);
        var previsione = await Leggi<PrevisioneConStipendiDto>(await adminB.GetAsync(A("/scadenze/previsione", _d.AziendaB)));
        Assert.Equal(0m, previsione.Stipendi);
    }

    private sealed class RaccoltaLog : ILoggerProvider
    {
        public ConcurrentQueue<string> Righe { get; } = new();
        public ILogger CreateLogger(string categoryName) => new Registro(Righe);
        public void Dispose() { }

        private sealed class Registro(ConcurrentQueue<string> righe) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
                => righe.Enqueue(formatter(state, exception) + exception);
        }
    }
}
