using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

public class CalcolatoreAcquistiTests
{
    [Fact]
    public void Importo_costo_netto_e_quantita_da_ordinare()
    {
        Assert.Equal(1098m, CalcolatoreAcquisti.Importo(2, 610m, 10));
        Assert.Equal(549m, CalcolatoreAcquisti.CostoNetto(610m, 10));
        Assert.Equal(3m, CalcolatoreAcquisti.DaOrdinare(impegnato: 5, scortaMinima: 2, giacenza: 3, inArrivo: 1));
        Assert.Equal(0m, CalcolatoreAcquisti.DaOrdinare(1, null, 5, 0));
    }
}

[Collection("pg")]
public class AcquistiTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _u = null!;
    private int _batteria;
    private int _cavo;
    private int _fusibile;
    private int _fornitore;
    private int _cliente;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _u = _d.UfficioA();
        _fornitore = await SoggettoAsync(_d.AziendaA, "Elettroforniture", fornitore: true);
        _cliente = await SoggettoAsync(_d.AziendaA, "Rossi", fornitore: false);
        _batteria = await ArticoloAsync("BAT", 610m, scorta: 2, prezzoFornitore: 610m);
        _cavo = await ArticoloAsync("CAV", 2m, scorta: 10, prezzoFornitore: 2m);
        _fusibile = await ArticoloAsync("FUS", 1m, scorta: 5);
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    // --- Fabbisogno ---

    [Fact]
    public async Task Fabbisogno_con_variante_prelievo_parziale_e_merce_in_arrivo()
    {
        // Previsti 6 + 3 di una variante - 1 tolta = 8; prelevati 3: impegnati 5. A scaffale ne restano 3.
        var commessa = await CommessaAsync(1, new DateOnly(2027, 3, 20), (_batteria, 6), (_batteria, 3), (_batteria, -1));
        await CaricaAsync(_batteria, 6);
        await PrelevaAsync(commessa, _batteria, 3);
        var ordine = await OrdineAsync(new { articoloId = _batteria, quantita = 1 });
        // In bozza non è ancora in arrivo.
        Assert.Equal(4m, (await RigaFabbisognoAsync(_batteria)).DaOrdinare);
        await InviaAsync(ordine.Id);

        var riga = await RigaFabbisognoAsync(_batteria);

        Assert.Equal((5m, 3m, 1m, 3m), (riga.Impegnato, riga.Giacenza, riga.InArrivo, riga.DaOrdinare));
        // Arrivo previsto meno 7 giorni di consegna.
        Assert.Equal(new DateOnly(2027, 3, 13), riga.DataBisogno);
        Assert.Equal((610m, "F-BAT"), (riga.Prezzo, riga.CodiceFornitore));
    }

    [Fact]
    public async Task Gruppi_per_fornitore_e_articoli_senza()
    {
        var gruppi = await FabbisognoAsync();

        Assert.Equal([_fornitore, null], gruppi.Select(g => g.FornitoreId));
        Assert.Equal(["BAT", "CAV"], gruppi[0].Righe.Select(r => r.Codice));
        Assert.Equal(_fusibile, Assert.Single(gruppi[1].Righe).ArticoloId);
    }

    [Fact]
    public async Task Ordine_dal_fabbisogno_con_tre_articoli()
    {
        var ordine = await Leggi<OrdineDto>(await _u.PostAsJsonAsync(A("/ordini/da-fabbisogno"), new
        {
            fornitoreId = _fornitore,
            righe = new object[] { new { articoloId = _batteria }, new { articoloId = _cavo }, new { articoloId = _fusibile, quantita = 20 } },
        }));

        Assert.Equal((StatoOrdine.Bozza, 1), (ordine.Stato, ordine.Numero));
        Assert.Equal([("F-BAT", 2m, 610m), ("F-CAV", 10m, 2m), (null, 20m, 1m)],
            ordine.Righe.Select(r => (r.CodiceFornitore, r.Quantita, r.PrezzoUnitario)));
        Assert.Equal(1260m, ordine.Totale);
        Assert.NotNull(ordine.ConsegnaPrevista);
    }

    // --- Ordini ---

    [Fact]
    public async Task Ordine_inviato_conserva_il_pdf_e_non_si_modifica()
    {
        var ordine = await OrdineAsync(new { articoloId = _batteria, quantita = 4 }, new { descrizione = "Trasporto", quantita = 1, prezzoUnitario = 25 });

        var inviato = await InviaAsync(ordine.Id);

        Assert.Equal((StatoOrdine.Inviato, 2465m), (inviato.Stato, inviato.Totale));
        var chiave = await _f.LeggiAsync(db => db.OrdiniFornitore.IgnoreQueryFilters().Where(o => o.Id == ordine.Id).Select(o => o.ChiavePdf).SingleAsync());
        Assert.NotNull(chiave);
        var pdf = await _u.GetAsync(A($"/ordini/{ordine.Id}/pdf"));
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Conflict, (await _u.PutAsJsonAsync(A($"/ordini/{ordine.Id}"),
            new { fornitoreId = _fornitore, righe = Array.Empty<object>(), xmin = inviato.Xmin })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _u.DeleteAsync(A($"/ordini/{ordine.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Bozza_si_salva_con_concorrenza_e_si_elimina()
    {
        var ordine = await OrdineAsync(new { articoloId = _batteria, quantita = 4 });
        var richiesta = new
        {
            fornitoreId = _fornitore, note = "Urgente", xmin = ordine.Xmin,
            righe = new[] { new { articoloId = _cavo, quantita = 3, scontoPercento = 50 } },
        };

        var salvato = await Leggi<OrdineDto>(await _u.PutAsJsonAsync(A($"/ordini/{ordine.Id}"), richiesta));

        Assert.Equal((3m, 3m, "Urgente"), (salvato.Totale, Assert.Single(salvato.Righe).Quantita, salvato.Note));
        Assert.Equal(HttpStatusCode.Conflict, (await _u.PutAsJsonAsync(A($"/ordini/{ordine.Id}"), richiesta)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _u.DeleteAsync(A($"/ordini/{ordine.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Richieste_non_valide()
    {
        var altrui = await SoggettoAsync(_d.AziendaB, "Altri", fornitore: true);
        foreach (var soggetto in new[] { _cliente, altrui })
            Assert.Equal(HttpStatusCode.BadRequest, (await CreaAsync(soggetto, new { articoloId = _batteria, quantita = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreaAsync(_fornitore, new { quantita = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreaAsync(_fornitore, new { articoloId = 999999, quantita = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreaAsync(_fornitore, new { articoloId = _batteria, quantita = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreaAsync(_fornitore, new { articoloId = _batteria, quantita = 1, commessaId = 999999 })).StatusCode);
        var vuoto = await OrdineAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await _u.PostAsync(A($"/ordini/{vuoto.Id}/invia"), null)).StatusCode);
    }

    [Fact]
    public async Task Ordine_in_ritardo()
    {
        var ordine = await OrdineAsync(new { articoloId = _batteria, quantita = 4 });
        await InviaAsync(ordine.Id);
        Assert.Empty((await ElencoAsync("?inRitardo=true")).Elementi);
        await _f.SeedAsync(db => db.OrdiniFornitore.IgnoreQueryFilters().Where(o => o.Id == ordine.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(o => o.ConsegnaPrevista, new DateOnly(2020, 1, 1))));

        var inRitardo = Assert.Single((await ElencoAsync("?inRitardo=true")).Elementi);

        Assert.True(inRitardo.InRitardo);
        Assert.Single((await ElencoAsync($"?fornitoreId={_fornitore}&q=elettro")).Elementi);
        await Leggi<OrdineDto>(await _u.PostAsync(A($"/ordini/{ordine.Id}/chiudi"), null));
        Assert.Empty((await ElencoAsync("?inRitardo=true")).Elementi);
    }

    [Fact]
    public async Task Permessi_e_isolamento()
    {
        var ordine = await OrdineAsync(new { articoloId = _batteria, quantita = 4 });
        await InviaAsync(ordine.Id);
        var arrivo = await Leggi<EsitoArrivoDto>(await ArrivaAsync(ordine, 1));
        var idArrivo = Assert.Single(arrivo.Ordine.Arrivi).Id;
        var b = $"/api/v1/aziende/{_d.AziendaB}/gestione/acquisti";

        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().GetAsync(A("/ordini"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().GetAsync(A("/da-ordinare"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().GetAsync(b + $"/ordini/{ordine.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().GetAsync(b + $"/ordini/{ordine.Id}/pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().PostAsync(b + $"/ordini/{ordine.Id}/chiudi", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().PostAsync(b + $"/arrivi/{idArrivo}/annulla", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().PostAsJsonAsync(b + $"/ordini/{ordine.Id}/arrivi",
            new { righe = new[] { new { rigaOrdineId = ordine.Righe[0].Id, quantita = 1 } } })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().GetAsync(A("/ordini"))).StatusCode);
        Assert.Empty((await Leggi<PaginaDto<OrdineElencoDto>>(await _d.AdminB().GetAsync(b + "/ordini"))).Elementi);
    }

    // --- Arrivi ---

    [Fact]
    public async Task Arrivo_parziale_completo_e_oltre_l_ordinato()
    {
        var ordine = await OrdineAsync(new { articoloId = _batteria, quantita = 4 });
        Assert.Equal(HttpStatusCode.Conflict, (await ArrivaAsync(ordine, 1)).StatusCode); // bozza
        await InviaAsync(ordine.Id);

        var oltre = await ArrivaAsync(ordine, 5);
        Assert.Equal(HttpStatusCode.Conflict, oltre.StatusCode);
        Assert.Contains("oltre-ordinato", await oltre.Content.ReadAsStringAsync());
        Assert.Equal(0m, await GiacenzaAsync(_batteria));

        var parziale = (await Leggi<EsitoArrivoDto>(await ArrivaAsync(ordine, 3))).Ordine;
        Assert.Equal((StatoOrdine.Inviato, 3m), (parziale.Stato, parziale.Righe[0].Ricevuto));
        Assert.Equal(3m, await GiacenzaAsync(_batteria));
        var scheda = await SchedaMagazzinoAsync(_batteria);
        Assert.Equal((1m, parziale.ConsegnaPrevista), (scheda.Articolo.InArrivo, scheda.Articolo.ConsegnaPrevista));
        Assert.True(Assert.Single((await ElencoAsync("")).Elementi).RicevutoInParte);

        var completo = (await Leggi<EsitoArrivoDto>(await ArrivaAsync(ordine, 1))).Ordine;
        Assert.Equal(StatoOrdine.Chiuso, completo.Stato);
        Assert.Equal(0m, (await SchedaMagazzinoAsync(_batteria)).Articolo.InArrivo);
        Assert.Equal(HttpStatusCode.Conflict, (await ArrivaAsync(ordine, 1)).StatusCode);
    }

    [Fact]
    public async Task Piu_dell_ordinato_con_conferma()
    {
        var ordine = await OrdineAsync(new { articoloId = _batteria, quantita = 4 });
        await InviaAsync(ordine.Id);

        var esito = await Leggi<EsitoArrivoDto>(await ArrivaAsync(ordine, 5, conferma: true));

        Assert.Equal(StatoOrdine.Chiuso, esito.Ordine.Stato);
        Assert.Equal(5m, await GiacenzaAsync(_batteria));
    }

    [Fact]
    public async Task Costo_medio_dopo_l_arrivo_con_sconto()
    {
        await CaricaAsync(_batteria, 2, 610);
        var ordine = await OrdineAsync(new { articoloId = _batteria, quantita = 2, prezzoUnitario = 700, scontoPercento = 10 });
        await InviaAsync(ordine.Id);

        await Leggi<EsitoArrivoDto>(await ArrivaAsync(ordine, 2));

        // (2 × 610 + 2 × 630) / 4
        var costo = await _f.LeggiAsync(db => db.Articoli.IgnoreQueryFilters().Where(a => a.Id == _batteria).Select(a => a.Costo).SingleAsync());
        Assert.Equal(620m, costo);
    }

    [Fact]
    public async Task Prezzo_diverso_si_propone_senza_cambiarlo()
    {
        var ordine = await OrdineAsync(new { articoloId = _batteria, quantita = 4 });
        await InviaAsync(ordine.Id);

        Assert.Empty((await Leggi<EsitoArrivoDto>(await ArrivaAsync(ordine, 1))).PrezziDaAggiornare);
        var esito = await Leggi<EsitoArrivoDto>(await ArrivaAsync(ordine, 1, costo: 640));

        var proposta = Assert.Single(esito.PrezziDaAggiornare);
        Assert.Equal((610m, 640m, "F-BAT", true), (proposta.PrezzoAttuale, proposta.PrezzoNuovo, proposta.CodiceFornitore, proposta.Preferito));
        Assert.Equal(610m, await _f.LeggiAsync(db => db.ArticoliFornitori.IgnoreQueryFilters()
            .Where(f => f.ArticoloId == _batteria).Select(f => f.Prezzo).SingleAsync()));
    }

    [Fact]
    public async Task Riga_libera_di_commessa_diventa_costo_e_l_annullamento_la_storna()
    {
        var commessa = await CommessaAsync(7, null, (_batteria, 3));
        var ordine = await OrdineAsync(new { articoloId = _batteria, quantita = 3 },
            new { descrizione = "Oblò su misura", quantita = 2, prezzoUnitario = 150, commessaId = commessa },
            new { descrizione = "Trasporto", quantita = 1, prezzoUnitario = 20 });
        await InviaAsync(ordine.Id);

        var scheda = await Leggi<AcquistiCommessaDto>(await _u.GetAsync(A($"/commesse/{commessa}")));
        var mancante = Assert.Single(scheda.Materiali);
        Assert.Equal((3m, 0m, 3m, 3m), (mancante.DaPrelevare, mancante.Giacenza, mancante.InArrivo, mancante.Mancante));
        Assert.Equal("Oblò su misura", Assert.Single(scheda.Ordinati).Descrizione);

        var dopo = (await Leggi<EsitoArrivoDto>(await _u.PostAsJsonAsync(A($"/ordini/{ordine.Id}/arrivi"), new
        {
            riferimentoDdt = "DDT 45",
            righe = ordine.Righe.Select(r => new { rigaOrdineId = r.Id, quantita = r.Quantita }),
        }))).Ordine;

        Assert.Equal(StatoOrdine.Chiuso, dopo.Stato);
        var costo = Assert.Single(await CostiAsync(commessa));
        Assert.Equal((TipoCostoCommessa.AcquistoDiretto, 300m, _fornitore, "DDT 45"),
            (costo.Tipo, costo.Importo, costo.FornitoreId, costo.Riferimento));
        var carico = Assert.Single(await MovimentiAsync(_batteria));
        Assert.Equal((TipoMovimento.Carico, 3m, null), (carico.Tipo, carico.Quantita, carico.CommessaId));

        // Ciò che nasce da un arrivo si corregge solo annullando l'arrivo.
        var gestione = $"/api/v1/aziende/{_d.AziendaA}/gestione";
        Assert.Equal(HttpStatusCode.Conflict, (await _u.PostAsync($"{gestione}/magazzino/movimenti/{carico.Id}/storna", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _u.DeleteAsync($"{gestione}/commesse/{commessa}/costi/{costo.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _u.PostAsync(A($"/ordini/{ordine.Id}/annulla"), null)).StatusCode);

        var idArrivo = Assert.Single(dopo.Arrivi).Id;
        var annullato = await Leggi<OrdineDto>(await _u.PostAsync(A($"/arrivi/{idArrivo}/annulla"), null));

        Assert.Equal(StatoOrdine.Inviato, annullato.Stato);
        Assert.True(Assert.Single(annullato.Arrivi).Annullato);
        Assert.All(annullato.Righe, r => Assert.Equal(0m, r.Ricevuto));
        Assert.Empty(await CostiAsync(commessa));
        Assert.Equal(0m, await GiacenzaAsync(_batteria));
        Assert.Equal(3m, (await SchedaMagazzinoAsync(_batteria)).Articolo.InArrivo);
        Assert.Equal([TipoMovimento.Carico, TipoMovimento.Storno], (await MovimentiAsync(_batteria)).Select(m => m.Tipo));
        Assert.Equal(HttpStatusCode.Conflict, (await _u.PostAsync(A($"/arrivi/{idArrivo}/annulla"), null)).StatusCode);
        // Senza arrivi validi l'ordine si può annullare.
        Assert.Equal(StatoOrdine.Annullato, (await Leggi<OrdineDto>(await _u.PostAsync(A($"/ordini/{ordine.Id}/annulla"), null))).Stato);
    }

    [Fact]
    public async Task Consuntivo_chiuso_blocca_arrivo_e_annullamento()
    {
        var commessa = await CommessaAsync(8, null);
        var ordine = await OrdineAsync(new { descrizione = "Vetro", quantita = 2, prezzoUnitario = 50, commessaId = commessa });
        await InviaAsync(ordine.Id);
        var primo = (await Leggi<EsitoArrivoDto>(await ArrivaAsync(ordine, 1))).Ordine;
        await _f.SeedAsync(async db =>
        {
            var chi = await db.Dipendenti.IgnoreQueryFilters().Where(d => d.Email == _d.EmailAdminA).Select(d => d.Id).SingleAsync();
            db.ConsuntiviCommessa.Add(new ConsuntivoCommessa { AziendaId = _d.AziendaA, CommessaId = commessa, Chiuso = true, ChiusoDaId = chi });
            await db.SaveChangesAsync();
        });

        Assert.Equal(HttpStatusCode.Conflict, (await ArrivaAsync(ordine, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _u.PostAsync(A($"/arrivi/{primo.Arrivi[0].Id}/annulla"), null)).StatusCode);
        Assert.Single(await CostiAsync(commessa));
    }

    [Fact]
    public async Task Fornitore_e_articolo_ordinati_non_si_cancellano()
    {
        var libero = await ArticoloAsync("NEW", 1m, scorta: null);
        await OrdineAsync(new { articoloId = libero, quantita = 1 });
        var gestione = $"/api/v1/aziende/{_d.AziendaA}/gestione";

        await _u.DeleteAsync($"{gestione}/soggetti/{_fornitore}");
        await _u.DeleteAsync($"{gestione}/articoli/{libero}");

        Assert.True(await _f.LeggiAsync(db => db.Soggetti.IgnoreQueryFilters().AnyAsync(s => s.Id == _fornitore)));
        Assert.True(await _f.LeggiAsync(db => db.Articoli.IgnoreQueryFilters().AnyAsync(a => a.Id == libero)));
    }

    // --- Helper ---

    private string A(string percorso) => $"/api/v1/aziende/{_d.AziendaA}/gestione/acquisti{percorso}";

    private static async Task<T> Leggi<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private Task<HttpResponseMessage> CreaAsync(int fornitore, params object[] righe)
        => _u.PostAsJsonAsync(A("/ordini"), new { fornitoreId = fornitore, consegnaPrevista = "2999-01-01", righe });

    private async Task<OrdineDto> OrdineAsync(params object[] righe) => await Leggi<OrdineDto>(await CreaAsync(_fornitore, righe));

    private async Task<OrdineDto> InviaAsync(int id) => await Leggi<OrdineDto>(await _u.PostAsync(A($"/ordini/{id}/invia"), null));

    /// <summary>Arrivo sulla prima riga dell'ordine.</summary>
    private Task<HttpResponseMessage> ArrivaAsync(OrdineDto ordine, decimal quantita, bool conferma = false, decimal? costo = null)
        => _u.PostAsJsonAsync(A($"/ordini/{ordine.Id}/arrivi"),
            new { conferma, righe = new[] { new { rigaOrdineId = ordine.Righe[0].Id, quantita, costoUnitario = costo } } });

    private async Task<PaginaDto<OrdineElencoDto>> ElencoAsync(string query)
        => await Leggi<PaginaDto<OrdineElencoDto>>(await _u.GetAsync(A("/ordini" + query)));

    private async Task<List<FabbisognoFornitoreDto>> FabbisognoAsync()
        => await Leggi<List<FabbisognoFornitoreDto>>(await _u.GetAsync(A("/da-ordinare")));

    private async Task<FabbisognoRigaDto> RigaFabbisognoAsync(int articolo)
        => (await FabbisognoAsync()).SelectMany(g => g.Righe).Single(r => r.ArticoloId == articolo);

    private async Task<SchedaMagazzinoDto> SchedaMagazzinoAsync(int articolo)
        => await Leggi<SchedaMagazzinoDto>(await _u.GetAsync($"/api/v1/aziende/{_d.AziendaA}/gestione/magazzino/{articolo}"));

    private async Task CaricaAsync(int articolo, decimal quantita, decimal? costo = null)
        => await Leggi<MovimentoDto>(await _u.PostAsJsonAsync($"/api/v1/aziende/{_d.AziendaA}/gestione/magazzino/carichi",
            new { articoloId = articolo, quantita, costoUnitario = costo }));

    private async Task PrelevaAsync(int commessa, int articolo, decimal quantita)
        => await Leggi<EsitoPrelievoDto>(await _d.OperatoreA().PostAsJsonAsync(
            $"/api/v1/aziende/{_d.AziendaA}/commesse/{commessa}/prelievi",
            new { righe = new[] { new { articoloId = articolo, quantita, chiaveClient = Guid.NewGuid() } } }));

    private async Task<decimal> GiacenzaAsync(int articolo) => await _f.LeggiAsync(db => db.SaldiMagazzino.IgnoreQueryFilters()
        .Where(s => s.ArticoloId == articolo).Select(s => (decimal?)s.Giacenza).FirstOrDefaultAsync()) ?? 0;

    private Task<List<MovimentoMagazzino>> MovimentiAsync(int articolo) => _f.LeggiAsync(db => db.MovimentiMagazzino
        .IgnoreQueryFilters().AsNoTracking().Where(m => m.ArticoloId == articolo).OrderBy(m => m.Id).ToListAsync());

    private Task<List<CostoCommessa>> CostiAsync(int commessa) => _f.LeggiAsync(db => db.CostiCommessa
        .IgnoreQueryFilters().AsNoTracking().Where(c => c.CommessaId == commessa).ToListAsync());

    private async Task<int> SoggettoAsync(int azienda, string nome, bool fornitore)
    {
        var s = new Soggetto
        {
            AziendaId = azienda, Cognome = nome, Fornitore = fornitore,
            StatoCliente = fornitore ? null : StatoCliente.Cliente,
        };
        await _f.SeedAsync(async db => { db.Soggetti.Add(s); await db.SaveChangesAsync(); });
        return s.Id;
    }

    /// <summary>Con un prezzo, "Elettroforniture" ne è il fornitore preferito (7 giorni di consegna).</summary>
    private async Task<int> ArticoloAsync(string codice, decimal costo, decimal? scorta, decimal? prezzoFornitore = null)
    {
        var unita = await _f.UnitaIdAsync(_d.AziendaA, "pz");
        var id = 0;
        await _f.SeedAsync(async db =>
        {
            var aliquota = await db.AliquoteIva.IgnoreQueryFilters().FirstAsync(x => x.AziendaId == _d.AziendaA && x.Predefinita);
            var a = new Articolo
            {
                AziendaId = _d.AziendaA, Codice = codice, Descrizione = "Articolo " + codice, UnitaMisuraId = unita,
                PrezzoListino = 1, Costo = costo, AliquotaIvaId = aliquota.Id, GestitoAMagazzino = true, ScortaMinima = scorta,
            };
            db.Articoli.Add(a);
            await db.SaveChangesAsync();
            id = a.Id;
            if (prezzoFornitore is not { } prezzo) return;
            db.ArticoliFornitori.Add(new ArticoloFornitore
            {
                AziendaId = _d.AziendaA, ArticoloId = id, SoggettoId = _fornitore, CodiceFornitore = "F-" + codice,
                Prezzo = prezzo, GiorniConsegna = 7, Preferito = true,
            });
            await db.SaveChangesAsync();
        });
        return id;
    }

    /// <summary>Intervento in lavorazione con le voci di budget di materiale indicate.</summary>
    private async Task<int> CommessaAsync(int numero, DateOnly? arrivo, params (int Articolo, decimal Quantita)[] materiali)
    {
        var id = 0;
        await _f.SeedAsync(async db =>
        {
            var preventivo = new Preventivo
            {
                AziendaId = _d.AziendaA, SoggettoId = _cliente, Anno = 2026, Numero = numero, Oggetto = "Lavoro",
                Stato = StatoPreventivo.Accettato,
            };
            db.Preventivi.Add(preventivo);
            await db.SaveChangesAsync();
            var c = new Commessa
            {
                AziendaId = _d.AziendaA, Anno = 2026, Numero = numero, Tipo = TipoCommessa.Intervento, SoggettoId = _cliente,
                Titolo = "Impianto", Stato = StatoCommessa.InLavorazione, ArrivoPrevisto = arrivo,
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
}
