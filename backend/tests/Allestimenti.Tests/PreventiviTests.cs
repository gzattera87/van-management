using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Tests;

public class CalcolatorePreventivoTests
{
    private static RigaDaCalcolare Riga(decimal quantita, decimal prezzo, decimal iva = 22m, decimal sconto = 0,
        decimal? costo = 0m) => new(quantita, prezzo, sconto, iva, null, costo);

    private static SezioneDaCalcolare Sezione(params RigaDaCalcolare[] righe) => new(false, false, righe);

    [Fact]
    public void Esempio_del_design()
    {
        var t = CalcolatorePreventivo.Calcola([Sezione(Riga(1, 1000m), Riga(1, 200m, 10m))], 5m);

        Assert.Equal([(950m, 209m), (190m, 19m)], t.Riepilogo.Select(r => (r.Imponibile, r.Iva)));
        Assert.Equal((1140m, 228m, 1368m), (t.Imponibile, t.Iva, t.Totale));
    }

    [Fact]
    public void Arrotondamenti_con_tre_aliquote()
    {
        // Righe: 3 × 0,335 = 1,005 → 1,01 (lontano da zero); 7 × 1,333 − 10% = 8,3979 → 8,40; 0,5 × 0,25 → 0,13.
        var t = CalcolatorePreventivo.Calcola(
            [Sezione(Riga(3, 0.335m), Riga(7, 1.333m, 10m, 10m), Riga(0.5m, 0.25m, 4m))], 2.5m);

        Assert.Equal([1.01m, 8.40m, 0.13m], t.Importi[0]);
        // Imponibili dopo il 2,5%: 0,98475 → 0,98; 8,19; 0,12675 → 0,13. IVA: 0,2156 → 0,22; 0,819 → 0,82; 0,0052 → 0,01.
        Assert.Equal([(22m, 0.98m, 0.22m), (10m, 8.19m, 0.82m), (4m, 0.13m, 0.01m)],
            t.Riepilogo.Select(r => (r.Percentuale, r.Imponibile, r.Iva)));
        Assert.Equal(10.35m, t.Totale);
    }

    [Fact]
    public void Opzioni_non_scelte_note_e_costi_mancanti()
    {
        var nota = new RigaDaCalcolare(0, 0, 0, 0, null, null, Nota: true);
        var opzione = Riga(1, 650m, costo: null);
        SezioneDaCalcolare[] Sezioni(bool scelta) => [Sezione(Riga(2, 100m, costo: 60m), nota), new(true, scelta, [opzione])];

        var senza = CalcolatorePreventivo.Calcola(Sezioni(false), 0);
        Assert.Equal((200m, 120m, 80m, false), (senza.Imponibile, senza.CostoTotale, senza.Margine, senza.CostoParziale));
        Assert.Equal([200m, 650m], senza.ImportiSezioni);
        Assert.Single(senza.Riepilogo);

        var con = CalcolatorePreventivo.Calcola(Sezioni(true), 0);
        Assert.Equal((850m, 120m, true), (con.Imponibile, con.CostoTotale, con.CostoParziale));
    }
}

[Collection("pg")]
public class PreventiviTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _c = null!;
    private int _cliente;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _c = _d.UfficioA();
        _cliente = await SoggettoAsync(_d.AziendaA, "Rossi", StatoCliente.Cliente);
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string Gestione(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/gestione/{percorso}";
    private string G(string percorso = "") => Gestione(_d.AziendaA, "preventivi" + percorso);
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private async Task<int> SoggettoAsync(int azienda, string cognome, StatoCliente stato)
    {
        var s = new Soggetto { AziendaId = azienda, Cognome = cognome, StatoCliente = stato };
        await _f.SeedAsync(async db => { db.Soggetti.Add(s); await db.SaveChangesAsync(); });
        return s.Id;
    }

    private async Task<int> VeicoloAsync(int azienda, int proprietario, string targa)
    {
        var v = new Veicolo { AziendaId = azienda, Targa = targa, Marca = "Fiat", Modello = "Ducato", ProprietarioId = proprietario };
        await _f.SeedAsync(async db => { db.Veicoli.Add(v); await db.SaveChangesAsync(); });
        return v.Id;
    }

    private async Task<int> ArticoloAsync(string codice, decimal prezzo, decimal? costo = null, int? azienda = null,
        TipoArticolo tipo = TipoArticolo.Materiale)
    {
        var a = azienda ?? _d.AziendaA;
        var unita = await _f.UnitaIdAsync(a, "pz");
        var id = 0;
        await _f.SeedAsync(async db =>
        {
            var aliquota = await db.AliquoteIva.IgnoreQueryFilters().FirstAsync(x => x.AziendaId == a && x.Predefinita);
            var articolo = new Articolo
            {
                AziendaId = a, Codice = codice, Descrizione = "Articolo " + codice, Tipo = tipo, UnitaMisuraId = unita,
                PrezzoListino = prezzo, Costo = costo, AliquotaIvaId = aliquota.Id,
            };
            db.Articoli.Add(articolo);
            await db.SaveChangesAsync();
            id = articolo.Id;
        });
        return id;
    }

    private Task<int> AliquotaAsync(decimal percentuale) => _f.LeggiAsync(db => db.AliquoteIva.IgnoreQueryFilters()
        .Where(x => x.AziendaId == _d.AziendaA && x.Percentuale == percentuale).Select(x => x.Id).FirstAsync());

    private static object Libera(decimal prezzo, string descrizione = "Lavoro", int? aliquota = null, decimal? costo = 0m)
        => new { tipo = "Libera", descrizione, quantita = 1, prezzoUnitario = prezzo, aliquotaIvaId = aliquota, costoUnitario = costo };

    private static object Articolo(int id, decimal quantita = 1) => new { tipo = "Articolo", articoloId = id, quantita };

    private static object Sezione(params object[] righe) => new { righe };

    private static object Facoltativa(string titolo, params object[] righe) => new { titolo, facoltativa = true, righe };

    private object Documento(object[] sezioni, int? cliente = null, bool rapido = false, decimal sconto = 0,
        string oggetto = "Allestimento", uint xmin = 0, int? veicolo = null, string? validoFino = null,
        string? data = null, string? noteInterne = null)
        => new
        {
            soggettoId = cliente ?? _cliente, veicoloId = veicolo, oggetto, rapido, scontoPercento = sconto, sezioni, xmin,
            data, validoFino, noteInterne,
        };

    private async Task<PreventivoDto> CreaAsync(object documento)
    {
        var r = await _c.PostAsJsonAsync(G(), documento);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<PreventivoDto>(r);
    }

    private Task<HttpResponseMessage> PostAsync(int id, string azione, object? corpo = null)
        => _c.PostAsJsonAsync(G($"/{id}/{azione}"), corpo ?? new { });

    private async Task<PreventivoDto> AzioneAsync(int id, string azione, object? corpo = null)
    {
        var r = await PostAsync(id, azione, corpo);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return await Leggi<PreventivoDto>(r);
    }

    private async Task<PreventivoDto> SchedaAsync(int id) => await Leggi<PreventivoDto>(await _c.GetAsync(G($"/{id}")));

    /// <summary>Le righe così come le rimanderebbe l'editor, con i loro id.</summary>
    private static object[] Rimanda(PreventivoDto p) =>
    [
        .. p.Sezioni.Select(s => (object)new
        {
            id = s.Id, titolo = s.Titolo, facoltativa = s.Facoltativa,
            righe = s.Righe.Select(r => new
            {
                id = r.Id, tipo = r.Tipo.ToString(), articoloId = r.ArticoloId, descrizione = r.Descrizione,
                quantita = r.Quantita, prezzoUnitario = r.PrezzoUnitario, costoUnitario = r.CostoUnitario,
                aliquotaIvaId = r.AliquotaIvaId,
            }),
        }),
    ];

    private async Task<string> TestoPdfAsync(int id)
    {
        var r = await _c.GetAsync(G($"/{id}/pdf"));
        Assert.Equal("application/pdf", r.Content.Headers.ContentType?.MediaType);
        using var pdf = PdfDocument.Open(await r.Content.ReadAsByteArrayAsync());
        // Le parole, più il testo grezzo: la filigrana ruotata non si ricompone in una parola.
        return string.Join("\n", pdf.GetPages()
            .Select(p => string.Join(" ", p.GetWords().Select(w => w.Text)) + "\n" + p.Text));
    }

    [Fact]
    public async Task Il_numeratore_non_ripete_numeri_con_creazioni_contemporanee()
    {
        async Task<int> ProssimoAsync()
        {
            await using var scope = _f.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AllestimentiDbContext>();
            await using var transazione = await db.Database.BeginTransactionAsync();
            var n = await db.ProssimoNumeroAsync(_d.AziendaA, TipoDocumento.Preventivo, 2027, default);
            await transazione.CommitAsync();
            return n;
        }

        var numeri = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => ProssimoAsync()));

        Assert.Equal(Enumerable.Range(1, 20), numeri.Order());
    }

    [Fact]
    public async Task Creazioni_contemporanee_ricevono_numeri_diversi_per_anno_e_azienda()
    {
        var creati = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => CreaAsync(Documento([Sezione(Libera(10))], data: "2027-03-01"))));
        Assert.Equal(Enumerable.Range(1, 8), creati.Select(p => p.Numero).Order());

        // Ogni anno riparte da 1, e l'altra azienda ha i suoi numeri.
        Assert.Equal(1, (await CreaAsync(Documento([], data: "2028-01-02"))).Numero);
        var clienteB = await SoggettoAsync(_d.AziendaB, "Verdi", StatoCliente.Cliente);
        var r = await _d.AdminB().PostAsJsonAsync(Gestione(_d.AziendaB, "preventivi"),
            new { soggettoId = clienteB, oggetto = "Altro", data = "2027-03-01" });
        Assert.Equal(1, (await Leggi<PreventivoDto>(r)).Numero);
    }

    [Fact]
    public async Task La_riga_copia_i_valori_e_il_cambio_di_listino_non_la_tocca()
    {
        var batteria = await ArticoloAsync("BAT-LI-100", 890m, 610m);
        var p = await CreaAsync(Documento([Sezione(Articolo(batteria, 2))]));

        var riga = p.Sezioni[0].Righe[0];
        Assert.Equal(("Articolo BAT-LI-100", "pz", 890m, 610m, 22m, 1780m),
            (riga.Descrizione, riga.UnitaMisura, riga.PrezzoUnitario, riga.CostoUnitario, riga.PercentualeIva, riga.Importo));
        Assert.Equal((1780m, 391.60m, 2171.60m, 560m, false), (p.Imponibile, p.Iva, p.Totale, p.Margine, p.CostoParziale));

        await _f.SeedAsync(db => db.Articoli.IgnoreQueryFilters().Where(a => a.Id == batteria)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.PrezzoListino, 999m).SetProperty(a => a.Costo, 700m)));
        var r = await _c.PutAsJsonAsync(G($"/{p.Id}"), Documento(Rimanda(p), xmin: p.Xmin));
        var salvato = await Leggi<PreventivoDto>(r);

        Assert.Equal((890m, 610m, 2171.60m),
            (salvato.Sezioni[0].Righe[0].PrezzoUnitario, salvato.Sezioni[0].Righe[0].CostoUnitario, salvato.Totale));
        Assert.Equal(riga.Id, salvato.Sezioni[0].Righe[0].Id);
    }

    [Fact]
    public async Task La_riga_da_assieme_resta_sulla_sua_versione_della_distinta()
    {
        var cavo = await ArticoloAsync("CAVO", 3m, 1m);
        var quadro = await ArticoloAsync("QUADRO", 100m, tipo: TipoArticolo.Assieme);
        async Task<int> AttivaDistintaAsync(short versione, decimal quantita)
        {
            var d = new DistintaBase
            {
                AziendaId = _d.AziendaA, ArticoloId = quadro, Versione = versione, Stato = StatoDistinta.Attiva,
                Righe = [new RigaDistinta { ArticoloId = cavo, Quantita = quantita }],
            };
            await _f.SeedAsync(async db =>
            {
                await db.DistinteBase.IgnoreQueryFilters().Where(x => x.ArticoloId == quadro)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Stato, StatoDistinta.Archiviata));
                db.DistinteBase.Add(d);
                await db.SaveChangesAsync();
            });
            return d.Id;
        }
        var prima = await AttivaDistintaAsync(1, 5);
        var p = await CreaAsync(Documento([Sezione(Articolo(quadro))]));
        Assert.Equal((prima, 5m), (p.Sezioni[0].Righe[0].DistintaBaseId, p.Sezioni[0].Righe[0].CostoUnitario));

        await AttivaDistintaAsync(2, 50);
        var salvato = await Leggi<PreventivoDto>(await _c.PutAsJsonAsync(G($"/{p.Id}"), Documento(Rimanda(p), xmin: p.Xmin)));

        Assert.Equal(prima, salvato.Sezioni[0].Righe[0].DistintaBaseId);
    }

    [Fact]
    public async Task Il_server_ignora_gli_importi_del_client_e_calcola_due_aliquote_con_sconto()
    {
        var dieci = await AliquotaAsync(10m);
        var r = await _c.PostAsJsonAsync(G(), new
        {
            soggettoId = _cliente, oggetto = "Esempio", scontoPercento = 5, totale = 1m, imponibile = 1m,
            sezioni = new[] { Sezione(Libera(1000m), Libera(200m, aliquota: dieci)) },
        });
        var p = await Leggi<PreventivoDto>(r);

        Assert.Equal((1140m, 228m, 1368m), (p.Imponibile, p.Iva, p.Totale));
        Assert.Equal([(950m, 209m), (190m, 19m)], p.Riepilogo.Select(x => (x.Imponibile, x.Iva)));
    }

    [Fact]
    public async Task Manodopera_copia_tariffa_e_costo_e_un_costo_mancante_rende_il_margine_parziale()
    {
        var lavorazione = await _f.LeggiAsync(db => db.TipiLavorazione.IgnoreQueryFilters()
            .FirstAsync(t => t.AziendaId == _d.AziendaA));
        var p = await CreaAsync(Documento(
            [Sezione(new { tipo = "Manodopera", tipoLavorazioneId = lavorazione.Id, quantita = 2 }, Libera(10m, costo: null))]));

        var ore = p.Sezioni[0].Righe[0];
        Assert.Equal((lavorazione.Nome, "h", lavorazione.TariffaOraria, (decimal?)lavorazione.CostoOrarioStandard),
            (ore.Descrizione, ore.UnitaMisura, ore.PrezzoUnitario, ore.CostoUnitario));
        Assert.True(p.CostoParziale);
    }

    [Fact]
    public async Task Riferimenti_di_un_altra_azienda_400_preventivo_altrui_404_operatore_403()
    {
        var clienteB = await SoggettoAsync(_d.AziendaB, "Verdi", StatoCliente.Cliente);
        var veicoloB = await VeicoloAsync(_d.AziendaB, clienteB, "ZZ999ZZ");
        var articoloB = await ArticoloAsync("B-1", 1m, azienda: _d.AziendaB);
        var lavorazioneB = await _f.LeggiAsync(db => db.TipiLavorazione.IgnoreQueryFilters()
            .Where(t => t.AziendaId == _d.AziendaB).Select(t => t.Id).FirstAsync());
        var fornitore = new Soggetto { AziendaId = _d.AziendaA, Cognome = "Solo fornitore", Fornitore = true };
        await _f.SeedAsync(async db => { db.Soggetti.Add(fornitore); await db.SaveChangesAsync(); });

        foreach (var documento in new[]
        {
            Documento([], cliente: clienteB),
            Documento([], cliente: fornitore.Id),
            Documento([], veicolo: veicoloB),
            Documento([Sezione(Articolo(articoloB))]),
            Documento([Sezione(new { tipo = "Manodopera", tipoLavorazioneId = lavorazioneB })]),
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await _c.PostAsJsonAsync(G(), documento)).StatusCode);

        var p = await CreaAsync(Documento([Sezione(Libera(10))]));
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().GetAsync(Gestione(_d.AziendaB, $"preventivi/{p.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _d.AdminB().GetAsync(G($"/{p.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _d.AdminB().PostAsJsonAsync(Gestione(_d.AziendaB, $"preventivi/{p.Id}/duplica"), new { })).StatusCode);

        var op = await _d.OperatoreA().GetAsync(G());
        Assert.Equal(HttpStatusCode.Forbidden, op.StatusCode);
        Assert.DoesNotContain("totale", await op.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().GetAsync(G($"/{p.Id}/pdf"))).StatusCode);
    }

    [Fact]
    public async Task Dopo_l_invio_non_si_modifica_e_la_revisione_supera_l_originale()
    {
        var p = await CreaAsync(Documento([Sezione(Libera(100))], data: "2027-05-10", validoFino: "2099-01-01"));
        var inviato = await AzioneAsync(p.Id, "invia", new { xmin = p.Xmin });
        Assert.Equal(StatoPreventivo.Inviato, inviato.Stato);

        var modifica = await _c.PutAsJsonAsync(G($"/{p.Id}"), Documento(Rimanda(inviato), xmin: inviato.Xmin));
        Assert.Equal(HttpStatusCode.Conflict, modifica.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _c.DeleteAsync(G($"/{p.Id}"))).StatusCode);

        var revisione = await AzioneAsync(p.Id, "revisione");
        Assert.Equal((p.Numero, (short)1, StatoPreventivo.Bozza), (revisione.Numero, revisione.Revisione, revisione.Stato));
        Assert.Equal(StatoPreventivo.Inviato, (await SchedaAsync(p.Id)).Stato);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(p.Id, "revisione")).StatusCode);

        await AzioneAsync(revisione.Id, "invia");
        var originale = await SchedaAsync(p.Id);
        Assert.Equal(StatoPreventivo.Superato, originale.Stato);
        Assert.Equal([0, 1], originale.Revisioni.Select(x => (int)x.Revisione));

        // Fuori dall'elenco, ma consultabile filtrando per stato.
        var elenco = await Leggi<PaginaDto<PreventivoElencoDto>>(await _c.GetAsync(G()));
        Assert.Equal([revisione.Id], elenco.Elementi.Select(x => x.Id));
        var superati = await Leggi<PaginaDto<PreventivoElencoDto>>(await _c.GetAsync(G("?stato=Superato")));
        Assert.Equal([p.Id], superati.Elementi.Select(x => x.Id));
    }

    [Fact]
    public async Task Due_persone_sulla_stessa_bozza_la_seconda_riceve_409()
    {
        var p = await CreaAsync(Documento([Sezione(Libera(100))]));
        var primo = await _c.PutAsJsonAsync(G($"/{p.Id}"), Documento(Rimanda(p), xmin: p.Xmin, oggetto: "Primo"));
        Assert.Equal(HttpStatusCode.OK, primo.StatusCode);

        var secondo = await _d.AdminA().PutAsJsonAsync(G($"/{p.Id}"), Documento(Rimanda(p), xmin: p.Xmin, oggetto: "Secondo"));
        Assert.Equal(HttpStatusCode.Conflict, secondo.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(p.Id, "invia", new { xmin = p.Xmin })).StatusCode);
        Assert.Equal("Primo", (await SchedaAsync(p.Id)).Oggetto);
    }

    [Fact]
    public async Task Le_opzioni_restano_fuori_finche_non_si_scelgono_all_accettazione()
    {
        var potenziale = await SoggettoAsync(_d.AziendaA, "Bianchi", StatoCliente.Potenziale);
        var p = await CreaAsync(Documento(
            [Sezione(Libera(1000)), Facoltativa("Tendalino", Libera(650, "Tendalino a parete"))], cliente: potenziale));
        Assert.Equal(1220m, p.Totale);

        // Senza invio si accetta solo un preventivo rapido.
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(p.Id, "accetta")).StatusCode);
        await AzioneAsync(p.Id, "invia");
        var testo = await TestoPdfAsync(p.Id);
        Assert.Contains("Opzioni (non comprese nel totale)", testo);
        Assert.Contains("650,00", testo);
        Assert.Contains("1.220,00", testo);

        var scelta = p.Sezioni.Single(s => s.Facoltativa).Id;
        var errata = await PostAsync(p.Id, "accetta", new { sezioniSelezionate = new[] { p.Sezioni[0].Id } });
        Assert.Equal(HttpStatusCode.BadRequest, errata.StatusCode);

        var accettato = await AzioneAsync(p.Id, "accetta", new { data = "2027-06-01", sezioniSelezionate = new[] { scelta } });
        Assert.Equal((StatoPreventivo.Accettato, 2013m), (accettato.Stato, accettato.Totale));
        Assert.Equal(StatoCliente.Cliente, await _f.LeggiAsync(db =>
            db.Soggetti.IgnoreQueryFilters().Where(s => s.Id == potenziale).Select(s => s.StatoCliente).SingleAsync()));
        Assert.Equal(HttpStatusCode.Conflict,
            (await _c.PutAsJsonAsync(G($"/{p.Id}"), Documento(Rimanda(accettato), xmin: accettato.Xmin))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(p.Id, "revisione")).StatusCode);
    }

    [Fact]
    public async Task Il_rapido_si_accetta_subito_e_il_documento_si_conserva()
    {
        var pompa = await ArticoloAsync("POMPA", 80m, 50m);
        var p = await CreaAsync(Documento([Sezione(Articolo(pompa), Libera(45, "Un'ora di manodopera"))],
            rapido: true, oggetto: "Sostituzione pompa acqua"));

        var accettato = await AzioneAsync(p.Id, "accetta");

        Assert.Equal(StatoPreventivo.Accettato, accettato.Stato);
        var testo = await TestoPdfAsync(p.Id);
        Assert.DoesNotContain("BOZZA", testo);
        Assert.Contains("Sostituzione pompa acqua", testo);
    }

    [Fact]
    public async Task Uno_scaduto_si_segnala_e_chiede_conferma()
    {
        var p = await CreaAsync(Documento([Sezione(Libera(100))], data: "2020-01-01", validoFino: "2020-01-31"));
        await AzioneAsync(p.Id, "invia");

        var elenco = await Leggi<PaginaDto<PreventivoElencoDto>>(await _c.GetAsync(G("?stato=Scaduto")));
        Assert.True(Assert.Single(elenco.Elementi).Scaduto);

        var senza = await PostAsync(p.Id, "accetta");
        Assert.Equal(HttpStatusCode.Conflict, senza.StatusCode);
        Assert.Contains("\"scaduto\"", await senza.Content.ReadAsStringAsync());
        Assert.Equal(StatoPreventivo.Accettato, (await AzioneAsync(p.Id, "accetta", new { confermaScaduto = true })).Stato);
    }

    [Fact]
    public async Task Il_pdf_inviato_resta_identico_e_non_contiene_costi_margine_ne_note_interne()
    {
        var p = await CreaAsync(Documento([Sezione(Libera(1000, costo: 613.57m))], noteInterne: "Cliente difficile"));
        string[] vietati = ["613,57", "386,43", "Cliente difficile", "argine", "osto"];

        var anteprima = await TestoPdfAsync(p.Id);
        Assert.Contains("BOZZA", anteprima);
        Assert.All(vietati, v => Assert.DoesNotContain(v, anteprima));
        Assert.Empty(Directory.Exists(_f.CartellaArchivio)
            ? Directory.GetFiles(_f.CartellaArchivio, "*", SearchOption.AllDirectories) : []);

        await AzioneAsync(p.Id, "invia");
        var inviato = await (await _c.GetAsync(G($"/{p.Id}/pdf"))).Content.ReadAsByteArrayAsync();
        var testo = await TestoPdfAsync(p.Id);
        Assert.DoesNotContain("BOZZA", testo);
        Assert.All(vietati, v => Assert.DoesNotContain(v, testo));

        await _f.SeedAsync(db => db.Aziende.Where(a => a.Id == _d.AziendaA)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.SedeVia, "Via Nuova 1").SetProperty(a => a.RagioneSociale, "Altra")));

        Assert.Equal(inviato, await (await _c.GetAsync(G($"/{p.Id}/pdf"))).Content.ReadAsByteArrayAsync());
        var file = Assert.Single(Directory.GetFiles(_f.CartellaArchivio, "*.pdf", SearchOption.AllDirectories));
        Assert.Contains(Path.Combine("documenti", _d.AziendaA.ToString(), "preventivi"), file);
    }

    [Fact]
    public async Task Duplica_con_nuovo_numero_elimina_la_bozza_e_filtra_per_cliente()
    {
        var altro = await SoggettoAsync(_d.AziendaA, "Neri", StatoCliente.Potenziale);
        var p = await CreaAsync(Documento([Sezione(Libera(100))]));
        await CreaAsync(Documento([Sezione(Libera(5))], cliente: altro, oggetto: "Oblò"));

        var copia = await AzioneAsync(p.Id, "duplica");
        Assert.Equal((3, (short)0, p.Totale), (copia.Numero, copia.Revisione, copia.Totale));

        var diNeri = await Leggi<PaginaDto<PreventivoElencoDto>>(await _c.GetAsync(G($"?soggettoId={altro}")));
        Assert.Equal("Oblò", Assert.Single(diNeri.Elementi).Oggetto);
        var cercati = await Leggi<PaginaDto<PreventivoElencoDto>>(await _c.GetAsync(G("?q=oblo")));
        Assert.Single(cercati.Elementi);

        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync(G($"/{copia.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(G($"/{copia.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Le_anagrafiche_usate_nei_preventivi_si_disattivano()
    {
        var articolo = await ArticoloAsync("USATO", 1m);
        var veicolo = await VeicoloAsync(_d.AziendaA, _cliente, "AB123CD");
        await CreaAsync(Documento([Sezione(Articolo(articolo))], veicolo: veicolo));

        foreach (var percorso in new[] { $"articoli/{articolo}", $"veicoli/{veicolo}", $"soggetti/{_cliente}" })
        {
            var r = await _c.DeleteAsync(Gestione(_d.AziendaA, percorso));
            Assert.Contains("disattivato", await r.Content.ReadAsStringAsync());
        }
    }
}
