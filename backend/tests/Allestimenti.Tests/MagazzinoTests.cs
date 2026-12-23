using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Api.Funzionalita.Importazioni;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Tests.Importazioni;

namespace Allestimenti.Tests;

public class CostoMedioTests
{
    [Fact]
    public void Esempio_del_design()
    {
        var medio = CostoMedio.DopoEntrata(4, 610m, 2, 640m);

        Assert.Equal(620m, medio);
        Assert.Equal(-620m, CostoMedio.Valore(-1, medio));
        // Lo storno del carico riporta il medio di prima.
        Assert.Equal(610m, CostoMedio.DopoStorno(6, medio, -2, 640m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Con_giacenza_a_zero_o_negativa_il_medio_e_il_costo_del_carico(int giacenza)
        => Assert.Equal(640m, CostoMedio.DopoEntrata(giacenza, 610m, 2, 640m));

    [Fact]
    public void Costo_sconosciuto()
    {
        Assert.Equal(610m, CostoMedio.DopoEntrata(4, 610m, 2, null));
        Assert.Equal(640m, CostoMedio.DopoEntrata(4, null, 2, 640m));
        Assert.Null(CostoMedio.Valore(2, null));
        Assert.Null(CostoMedio.Media([(-1m, null)]));
        Assert.Equal(12m, CostoMedio.Media([(-1m, 10m), (-1m, 14m), (-5m, null)]));
    }
}

[Collection("pg")]
public class MagazzinoTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _u = null!;
    private int _batteria;
    private int _cavo;
    private int _vite;
    private int _cliente;
    private int _commessa;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _u = _d.UfficioA();
        _batteria = await ArticoloAsync(_d.AziendaA, "BAT", 610m);
        _cavo = await ArticoloAsync(_d.AziendaA, "CAV", 2m);
        _vite = await ArticoloAsync(_d.AziendaA, "VIT", 0.1m, gestito: false);
        var s = new Soggetto { AziendaId = _d.AziendaA, Cognome = "Rossi", StatoCliente = StatoCliente.Cliente };
        await _f.SeedAsync(async db => { db.Soggetti.Add(s); await db.SaveChangesAsync(); });
        _cliente = s.Id;
        _commessa = await CommessaAsync(1, (_cavo, 11m), (_vite, 20m));
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private string M(string percorso = "") => $"/api/v1/aziende/{_d.AziendaA}/gestione/magazzino{percorso}";
    private string O(string percorso) => $"/api/v1/aziende/{_d.AziendaA}/commesse/{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task<int> ArticoloAsync(int azienda, string codice, decimal? costo, bool gestito = true)
    {
        var unita = await _f.UnitaIdAsync(azienda, "pz");
        var id = 0;
        await _f.SeedAsync(async db =>
        {
            var aliquota = await db.AliquoteIva.IgnoreQueryFilters().FirstAsync(x => x.AziendaId == azienda && x.Predefinita);
            var a = new Articolo
            {
                AziendaId = azienda, Codice = codice, Descrizione = "Articolo " + codice, UnitaMisuraId = unita,
                PrezzoListino = 1, Costo = costo, AliquotaIvaId = aliquota.Id, GestitoAMagazzino = gestito,
            };
            db.Articoli.Add(a);
            await db.SaveChangesAsync();
            id = a.Id;
        });
        return id;
    }

    /// <summary>Intervento in lavorazione con le voci di budget di materiale indicate.</summary>
    private async Task<int> CommessaAsync(int numero, params (int Articolo, decimal Quantita)[] materiali)
    {
        var id = 0;
        await _f.SeedAsync(async db =>
        {
            var preventivo = new Preventivo
            {
                AziendaId = _d.AziendaA, SoggettoId = _cliente, Anno = 2026, Numero = numero, Revisione = 0, Oggetto = "Lavoro",
                Stato = StatoPreventivo.Accettato,
            };
            db.Preventivi.Add(preventivo);
            await db.SaveChangesAsync();
            var c = new Commessa
            {
                AziendaId = _d.AziendaA, Anno = 2026, Numero = numero, Tipo = TipoCommessa.Intervento, SoggettoId = _cliente,
                Titolo = "Impianto", Stato = StatoCommessa.InLavorazione,
                Voci =
                [
                    .. materiali.Select(m => new VoceBudget
                    {
                        PreventivoId = preventivo.Id, Tipo = TipoVoceBudget.Materiale, ArticoloId = m.Articolo,
                        Descrizione = "Materiale", Quantita = m.Quantita,
                    }),
                ],
            };
            db.Commesse.Add(c);
            await db.SaveChangesAsync();
            id = c.Id;
        });
        return id;
    }

    private Task<HttpResponseMessage> CaricaAsync(int articolo, decimal quantita, decimal? costo = null, HttpClient? c = null)
        => (c ?? _u).PostAsJsonAsync(M("/carichi"), new { articoloId = articolo, quantita, costoUnitario = costo });

    private Task<HttpResponseMessage> RettificaAsync(int articolo, decimal quantita, string? causale = "Conta")
        => _u.PostAsJsonAsync(M("/rettifiche"), new { articoloId = articolo, quantita, causale });

    private Task<HttpResponseMessage> StornaAsync(int movimento) => _u.PostAsync(M($"/movimenti/{movimento}/storna"), null);

    private static object Righe(params (int Articolo, decimal Quantita, Guid Chiave)[] righe)
        => new { righe = righe.Select(r => new { articoloId = r.Articolo, quantita = r.Quantita, chiaveClient = r.Chiave }) };

    private Task<HttpResponseMessage> PrelevaAsync(int articolo, decimal quantita, Guid? chiave = null, int? commessa = null,
        HttpClient? c = null)
        => (c ?? _d.OperatoreA()).PostAsJsonAsync(O($"{commessa ?? _commessa}/prelievi"),
            Righe((articolo, quantita, chiave ?? Guid.NewGuid())));

    private Task<HttpResponseMessage> RendiAsync(int articolo, decimal quantita)
        => _d.OperatoreA().PostAsJsonAsync(O($"{_commessa}/resi"), Righe((articolo, quantita, Guid.NewGuid())));

    private Task<SaldoMagazzino?> SaldoAsync(int articolo) => _f.LeggiAsync(db => db.SaldiMagazzino.IgnoreQueryFilters()
        .AsNoTracking().FirstOrDefaultAsync(s => s.ArticoloId == articolo));

    private Task<List<MovimentoMagazzino>> MovimentiAsync(int articolo) => _f.LeggiAsync(db => db.MovimentiMagazzino
        .IgnoreQueryFilters().AsNoTracking().Where(m => m.ArticoloId == articolo).OrderBy(m => m.Id).ToListAsync());

    private Task<decimal?> CostoArticoloAsync(int articolo) => _f.LeggiAsync(db => db.Articoli.IgnoreQueryFilters()
        .Where(a => a.Id == articolo).Select(a => a.Costo).SingleAsync());

    private async Task<SchedaMagazzinoDto> SchedaAsync(int articolo)
        => await Leggi<SchedaMagazzinoDto>(await _u.GetAsync(M($"/{articolo}")));

    [Fact]
    public async Task Carichi_costo_medio_e_storni()
    {
        var primo = await Leggi<MovimentoDto>(await CaricaAsync(_batteria, 4, 610));
        var secondo = await Leggi<MovimentoDto>(await CaricaAsync(_batteria, 2, 640));

        Assert.Equal((2m, 640m, 1280m), (secondo.Quantita, secondo.CostoUnitario, secondo.Valore));
        Assert.NotNull(secondo.Autore);
        Assert.Equal(620m, await CostoArticoloAsync(_batteria));
        Assert.Equal((6m, 620m), ((await SaldoAsync(_batteria))!.Giacenza, (await SaldoAsync(_batteria))!.CostoMedio));

        var storno = await Leggi<MovimentoDto>(await StornaAsync(secondo.Id));
        Assert.Equal((TipoMovimento.Storno, -2m, secondo.Id), (storno.Tipo, storno.Quantita, storno.StornoDiId));
        Assert.Equal(4m, (await SaldoAsync(_batteria))!.Giacenza);
        Assert.Equal(610m, await CostoArticoloAsync(_batteria));

        Assert.Equal(HttpStatusCode.Conflict, (await StornaAsync(secondo.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await StornaAsync(storno.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await StornaAsync(999999)).StatusCode);
        Assert.Equal(3, (await MovimentiAsync(_batteria)).Count);
        Assert.True(primo.Id < secondo.Id);
    }

    [Fact]
    public async Task Richieste_non_valide_e_permessi()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await RettificaAsync(_batteria, -1, " ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CaricaAsync(_vite, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CaricaAsync(_batteria, 0)).StatusCode);
        var futura = await _u.PostAsJsonAsync(M("/carichi"), new { articoloId = _batteria, quantita = 1, data = "2999-01-01" });
        Assert.Equal(HttpStatusCode.BadRequest, futura.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CaricaAsync(_batteria, 1, c: _d.OperatoreA())).StatusCode);
        Assert.Null(await SaldoAsync(_batteria));
    }

    [Fact]
    public async Task La_giacenza_e_la_somma_dei_movimenti()
    {
        var caso = new Random(7);
        var movimenti = new List<int>();
        for (var i = 0; i < 40; i++)
        {
            var quantita = caso.Next(1, 40) / 4m;
            var r = caso.Next(5) switch
            {
                0 => await CaricaAsync(_cavo, quantita, caso.Next(1, 9)),
                1 => await RettificaAsync(_cavo, caso.Next(2) == 0 ? quantita : -quantita),
                2 => await PrelevaAsync(_cavo, quantita),
                3 => await RendiAsync(_cavo, quantita),
                _ => movimenti.Count > 0 ? await StornaAsync(movimenti[caso.Next(movimenti.Count)]) : await CaricaAsync(_cavo, 1, 1),
            };
            // Resi oltre il prelevato e doppi storni sono rifiutati: gli altri movimenti restano coerenti.
            Assert.True((int)r.StatusCode < 500, await r.Content.ReadAsStringAsync());
            movimenti = (await MovimentiAsync(_cavo)).Select(m => m.Id).ToList();
        }

        var tutti = await MovimentiAsync(_cavo);
        var saldo = (await SaldoAsync(_cavo))!;
        Assert.Equal(tutti.Sum(m => m.Quantita), saldo.Giacenza);
        Assert.Equal(saldo.Giacenza, tutti[^1].GiacenzaDopo);
        Assert.True(-tutti.Where(m => m.CommessaId == _commessa).Sum(m => m.Quantita) >= 0);
    }

    [Fact]
    public async Task Prelievi_contemporanei()
    {
        await Leggi<MovimentoDto>(await CaricaAsync(_cavo, 100, 2));

        var esiti = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => PrelevaAsync(_cavo, 3)));

        Assert.All(esiti, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(70m, (await SaldoAsync(_cavo))!.Giacenza);
        Assert.Equal(Enumerable.Range(0, 10).Select(i => 97m - 3 * i),
            (await MovimentiAsync(_cavo)).Skip(1).Select(m => m.GiacenzaDopo));
    }

    [Fact]
    public async Task Invio_ripetuto_crea_un_solo_movimento()
    {
        var chiave = Guid.NewGuid();

        var esiti = await Task.WhenAll(PrelevaAsync(_cavo, 11, chiave), PrelevaAsync(_cavo, 11, chiave));
        var dopo = await PrelevaAsync(_cavo, 11, chiave);

        Assert.All(esiti.Append(dopo), r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Single(await MovimentiAsync(_cavo));
        var esito = await Leggi<EsitoPrelievoDto>(dopo);
        Assert.Equal([MaterialiCommessaEndpoints.AvvisoNegativa], esito.Avvisi);
        Assert.Equal(HttpStatusCode.Conflict, (await PrelevaAsync(_batteria, 1, chiave)).StatusCode);
    }

    [Fact]
    public async Task Materiali_prelievo_e_reso_senza_costi()
    {
        await Leggi<MovimentoDto>(await CaricaAsync(_cavo, 20, 2));
        var operatore = _d.OperatoreA();

        var prima = await Leggi<List<MaterialeDto>>(await operatore.GetAsync(O($"{_commessa}/materiali")));
        Assert.Equal((11m, 0m, 20m), (prima[0].Previsto, prima[0].Prelevato, prima[0].Giacenza));
        Assert.Equal((false, (decimal?)null), (prima[1].Gestito, prima[1].Giacenza));

        var prelievo = await PrelevaAsync(_cavo, 11);
        var extra = await PrelevaAsync(_batteria, 1);
        var reso = await RendiAsync(_cavo, 1);
        var cerca = await operatore.GetAsync($"/api/v1/aziende/{_d.AziendaA}/articoli/cerca?q=bat");
        foreach (var r in new[] { prelievo, extra, reso, cerca, await operatore.GetAsync(O($"{_commessa}/materiali")) })
        {
            var testo = await r.Content.ReadAsStringAsync();
            Assert.True(r.IsSuccessStatusCode, testo);
            foreach (var parola in new[] { "costo", "prezzo", "valore", "importo" })
                Assert.DoesNotContain(parola, testo, StringComparison.OrdinalIgnoreCase);
        }

        var materiali = await Leggi<List<MaterialeDto>>(await operatore.GetAsync(O($"{_commessa}/materiali")));
        Assert.True(materiali.Single(m => m.ArticoloId == _batteria).Extra);
        Assert.Equal(10m, materiali.Single(m => m.ArticoloId == _cavo).Prelevato);
        Assert.Equal(HttpStatusCode.BadRequest, (await RendiAsync(_cavo, 10.5m)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PrelevaAsync(_vite, 1)).StatusCode);

        // Il prelievo di cui una parte è già tornata non si storna.
        var id = (await MovimentiAsync(_cavo)).First(m => m.Tipo == TipoMovimento.Prelievo).Id;
        Assert.Equal(HttpStatusCode.Conflict, (await StornaAsync(id)).StatusCode);
    }

    [Fact]
    public async Task Commessa_chiusa()
    {
        await _f.SeedAsync(async db => await db.Commesse.IgnoreQueryFilters().Where(c => c.Id == _commessa)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Stato, StatoCommessa.Consegnata)));

        Assert.Equal(HttpStatusCode.Conflict, (await PrelevaAsync(_cavo, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.OperatoreA().GetAsync(O($"{_commessa}/materiali"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _u.GetAsync(O($"{_commessa}/materiali"))).StatusCode);
    }

    [Fact]
    public async Task Impegnato_e_disponibile()
    {
        await Leggi<MovimentoDto>(await CaricaAsync(_cavo, 20, 2));
        // Seconda commessa: una variante ha tolto più di quanto previsto, non riduce l'impegno delle altre.
        await CommessaAsync(2, (_cavo, 3m), (_cavo, -5m));
        await Leggi<EsitoPrelievoDto>(await PrelevaAsync(_cavo, 5));

        var s = await SchedaAsync(_cavo);
        Assert.Equal((15m, 6m, 9m), (s.Articolo.Giacenza, s.Articolo.Impegnato, s.Articolo.Disponibile));
        var impegno = Assert.Single(s.Impegni);
        Assert.Equal((11m, 5m, 6m), (impegno.Previsto, impegno.Prelevato, impegno.Impegnato));

        await Leggi<EsitoPrelievoDto>(await RendiAsync(_cavo, 2));
        Assert.Equal(8m, (await SchedaAsync(_cavo)).Articolo.Impegnato);

        await _f.SeedAsync(async db => await db.Commesse.IgnoreQueryFilters().Where(c => c.Id == _commessa)
            .ExecuteUpdateAsync(x => x.SetProperty(c => c.Stato, StatoCommessa.Completata)));
        Assert.Equal(0m, (await SchedaAsync(_cavo)).Articolo.Impegnato);
    }

    [Fact]
    public async Task Filtri_sotto_scorta_e_negativi()
    {
        await _f.SeedAsync(async db => await db.Articoli.IgnoreQueryFilters().Where(a => a.Id == _batteria)
            .ExecuteUpdateAsync(x => x.SetProperty(a => a.ScortaMinima, 2m)));
        await Leggi<EsitoPrelievoDto>(await PrelevaAsync(_cavo, 1));

        async Task<List<string>> Codici(string query)
            => (await Leggi<PaginaDto<GiacenzaDto>>(await _u.GetAsync(M(query)))).Elementi.Select(x => x.Codice).ToList();

        Assert.Equal(["BAT", "CAV"], await Codici(""));
        Assert.Equal(["CAV"], await Codici("?negativi=true"));
        Assert.Equal(["BAT"], await Codici("?sottoScorta=true"));
        var movimenti = await Leggi<PaginaDto<MovimentoDto>>(await _u.GetAsync(M($"/movimenti?commessaId={_commessa}")));
        Assert.Equal((1, 2026), (movimenti.Totale, (int)movimenti.Elementi[0].CommessaAnno!));
    }

    [Fact]
    public async Task Valore_a_una_data()
    {
        async Task Carica(string data, decimal quantita, decimal costo) => await Leggi<MovimentoDto>(await _u.PostAsJsonAsync(
            M("/carichi"), new { articoloId = _batteria, quantita, costoUnitario = costo, data }));
        await Carica("2025-12-20", 4, 610);
        await Carica("2026-01-10", 2, 640);
        // Registrato dopo, ma con data di dicembre: conta nella quantità al 31/12.
        await Carica("2025-12-30", 1, 620);

        var v = await Leggi<ValoreMagazzinoDto>(await _u.GetAsync(M("/valore?data=2025-12-31")));

        Assert.Equal(5m, Assert.Single(v.Righe).Quantita);
        var excel = await _u.GetAsync(M("/valore/excel?data=2025-12-31"));
        using var libro = new XLWorkbook(await excel.Content.ReadAsStreamAsync());
        Assert.Equal("BAT", libro.Worksheets.First().Cell(2, 1).GetString());
    }

    [Fact]
    public async Task Inventario_da_excel()
    {
        await Leggi<MovimentoDto>(await CaricaAsync(_cavo, 6, 2));
        var modello = await _u.GetAsync(FileExcelDiProva.Url(_d.AziendaA, "giacenze", "modello"));
        using var libro = new XLWorkbook(await modello.Content.ReadAsStreamAsync());
        var foglio = libro.Worksheet("Giacenze");
        Assert.Equal(("BAT", "CAV", 6d), (foglio.Cell(2, 1).GetString(), foglio.Cell(3, 1).GetString(),
            foglio.Cell(3, 3).GetDouble()));

        var file = FileExcelDiProva.Crea(["Codice", "Quantità contata", "Costo unitario"],
            [["BAT", 4, 600], ["CAV", 5, null], ["VIT", 1, null]], "Giacenze");
        var anteprima = await _u.LeggiAnteprimaAsync<DatiGiacenza>(_d.AziendaA, "giacenze", file);
        Assert.Equal((2, 1), (anteprima.Valide, anteprima.Errori));
        Assert.Contains("differenza -1", anteprima.Elementi[1].Descrizione);

        var r = await _u.ConfermaAsync(_d.AziendaA, "giacenze", anteprima.Validi());
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());

        var batteria = Assert.Single(await MovimentiAsync(_batteria));
        Assert.Equal((TipoMovimento.Carico, 4m, 600m, "Inventario iniziale"),
            (batteria.Tipo, batteria.Quantita, batteria.CostoUnitario, batteria.Causale));
        var cavo = (await MovimentiAsync(_cavo))[^1];
        Assert.Equal((TipoMovimento.Rettifica, -1m), (cavo.Tipo, cavo.Quantita));

        // Ripetuto: non cambia nulla.
        var ancora = await _u.LeggiAnteprimaAsync<DatiGiacenza>(_d.AziendaA, "giacenze", file);
        Assert.Equal((0, 2), (ancora.Valide, ancora.GiaPresenti));
    }

    [Fact]
    public async Task Disattivare_o_eliminare_un_articolo_con_movimenti()
    {
        await Leggi<MovimentoDto>(await CaricaAsync(_batteria, 1, 610));
        var url = $"/api/v1/aziende/{_d.AziendaA}/gestione/articoli/{_batteria}";
        var a = await Leggi<ArticoloDto>(await _u.GetAsync(url));

        var r = await _u.PutAsJsonAsync(url, new
        {
            a.Codice, a.Descrizione, tipo = "Materiale", a.UnitaMisuraId, a.PrezzoListino, a.Costo, gestitoAMagazzino = false,
        });

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _u.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Isolamento_tra_aziende()
    {
        var altrui = await ArticoloAsync(_d.AziendaB, "BAT", 1);
        var b = _d.AdminB();

        Assert.Equal(HttpStatusCode.BadRequest, (await CaricaAsync(altrui, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PrelevaAsync(altrui, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _u.GetAsync(M($"/{altrui}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(M())).StatusCode);
        var commessaAltrui = $"/api/v1/aziende/{_d.AziendaB}/commesse/{_commessa}/materiali";
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(commessaAltrui)).StatusCode);

        var movimento = await Leggi<MovimentoDto>(await CaricaAsync(_batteria, 1, 610));
        var storno = await b.PostAsync(
            $"/api/v1/aziende/{_d.AziendaB}/gestione/magazzino/movimenti/{movimento.Id}/storna", null);
        Assert.Equal(HttpStatusCode.NotFound, storno.StatusCode);
    }
}
