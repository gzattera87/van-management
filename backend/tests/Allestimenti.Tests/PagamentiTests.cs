using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using UglyToad.PdfPig;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.FatturaPa;

namespace Allestimenti.Tests;

[Collection("pg")]
public class PagamentiTests(PostgresFixture pg) : IAsyncLifetime
{
    private const string Piva = "01234567890";
    private const string PivaFornitore = "09876543210";
    private readonly FakeTimeProvider _orologio = new(new DateTimeOffset(2027, 3, 15, 9, 0, 0, TimeSpan.Zero));
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _c = null!;
    private int _cliente;
    private int _fornitore;
    private int _iva22;
    private int _iva10;
    private int _rate;
    private int _trenta;
    private int _riba;
    private int _bonifico;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg, orologio: _orologio);
        _d = await _f.CreaDueAziendeAsync();
        _c = _d.UfficioA();
        await _f.SeedAsync(async db =>
        {
            var a = await db.Aziende.FirstAsync(x => x.Id == _d.AziendaA);
            (a.PartitaIva, a.CodiceFiscale, a.SedeVia, a.SedeCap, a.SedeComune, a.SedeProvincia) =
                (Piva, Piva, "Via Roma 1", "20100", "Milano", "MI");
            a.Iban = "IT60X0542811101000000123456";
            var cliente = new Soggetto
            {
                AziendaId = _d.AziendaA, Nome = "Marco", Cognome = "Riva", StatoCliente = StatoCliente.Cliente,
                CodiceFiscale = "RVIMRC80A01F205X", Via = "Via Verdi 2", Cap = "20121", Comune = "Milano", Provincia = "MI",
            };
            var fornitore = new Soggetto
            {
                AziendaId = _d.AziendaA, Forma = FormaSoggetto.Azienda, Denominazione = "Ricambi Srl", Fornitore = true,
                PartitaIva = PivaFornitore,
            };
            db.Soggetti.AddRange(cliente, fornitore);
            await db.SaveChangesAsync();
            (_cliente, _fornitore) = (cliente.Id, fornitore.Id);
            var aliquote = await db.AliquoteIva.IgnoreQueryFilters().Where(x => x.AziendaId == _d.AziendaA).ToListAsync();
            (_iva22, _iva10) = (aliquote.Single(x => x.Percentuale == 22).Id, aliquote.Single(x => x.Percentuale == 10).Id);
        });
        _rate = await CondizioneIdAsync("30/60 fine mese");
        _trenta = await CondizioneIdAsync("30 giorni");
        _riba = await ModalitaIdAsync("Ri.Ba.");
        _bonifico = await ModalitaIdAsync("Bonifico");
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    // --- Aiuti ---

    private Task<int> CondizioneIdAsync(string nome, int? azienda = null) => _f.LeggiAsync(db => db.CondizioniPagamento
        .IgnoreQueryFilters().Where(x => x.AziendaId == (azienda ?? _d.AziendaA) && x.Nome == nome).Select(x => x.Id).SingleAsync());
    private Task<int> ModalitaIdAsync(string nome, int? azienda = null) => _f.LeggiAsync(db => db.ModalitaPagamento
        .IgnoreQueryFilters().Where(x => x.AziendaId == (azienda ?? _d.AziendaA) && x.Nome == nome).Select(x => x.Id).SingleAsync());

    private string G(string percorso) => $"/api/v1/aziende/{_d.AziendaA}/gestione{percorso}";
    private string A(string percorso) => $"/api/v1/aziende/{_d.AziendaA}/admin{percorso}";

    private static async Task<JsonElement> J(HttpResponseMessage r)
    {
        var testo = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {testo}");
        return JsonDocument.Parse(testo).RootElement;
    }
    private async Task<JsonElement> LeggiAsync(string url) => await J(await _c.GetAsync(url));
    private static int Id(JsonElement x) => x.GetProperty("id").GetInt32();
    private static int? Intero(JsonElement x, string nome)
        => x.GetProperty(nome) is { ValueKind: JsonValueKind.Number } v ? v.GetInt32() : null;
    private static string? Testo(JsonElement x, string nome) => x.GetProperty(nome).GetString();
    private static List<(string Data, decimal Importo)> Scadenze(JsonElement x, string nome = "scadenze")
        => x.GetProperty(nome).EnumerateArray()
            .Select(s => (s.GetProperty("data").GetString()!, s.GetProperty("importo").GetDecimal())).ToList();

    private static object Rata(decimal percentuale, int giorni, bool fineMese = false)
        => new { percentuale, giorni, fineMese };

    private async Task AbitudineAsync(int soggetto, int? condizione, int? modalita, bool acquisto = false)
        => await _f.SeedAsync(async db =>
        {
            var s = await db.Soggetti.IgnoreQueryFilters().SingleAsync(x => x.Id == soggetto);
            if (acquisto) (s.CondizioneAcquistoId, s.ModalitaAcquistoId) = (condizione, modalita);
            else (s.CondizioneVenditaId, s.ModalitaVenditaId) = (condizione, modalita);
            await db.SaveChangesAsync();
        });

    private async Task<JsonElement> LiberaAsync(decimal prezzo = 100m) => await J(await _c.PostAsJsonAsync(G("/fatture"), new
    {
        soggettoId = _cliente,
        righe = new[] { new { descrizione = "Accessorio", quantita = 1, prezzoUnitario = prezzo, aliquotaIvaId = _iva22 } },
    }));

    private async Task<JsonElement> EmettiAsync(int id, object? corpo = null)
        => await J(await _c.PostAsJsonAsync(G($"/fatture/{id}/emetti"), corpo ?? new { }));

    private object Preventivo(object? altro = null) => new
    {
        soggettoId = _cliente,
        oggetto = "Allestimento",
        condizioniPagamento = "30% alla conferma",
        sezioni = new[]
        {
            new
            {
                righe = new[]
                {
                    new { tipo = "Libera", descrizione = "Impianto", quantita = 1, prezzoUnitario = 950m, aliquotaIvaId = _iva22 },
                    new { tipo = "Libera", descrizione = "Arredi", quantita = 1, prezzoUnitario = 190m, aliquotaIvaId = _iva10 },
                },
            },
        },
    };

    private async Task<JsonElement> NuovoPreventivoAsync() => await J(await _c.PostAsJsonAsync(G("/preventivi"), Preventivo()));

    /// <summary>Preventivo accettato (1.368 € IVA compresa) e la sua commessa.</summary>
    private async Task<(int Preventivo, int Commessa)> CommessaAsync()
    {
        var p = Id(await NuovoPreventivoAsync());
        var commessa = 0;
        await _f.SeedAsync(async db =>
        {
            var x = await db.Preventivi.IgnoreQueryFilters().SingleAsync(v => v.Id == p);
            x.Stato = StatoPreventivo.Accettato;
            var c = new Commessa
            {
                AziendaId = _d.AziendaA, Anno = 2027, Numero = 1, Tipo = TipoCommessa.Allestimento, SoggettoId = _cliente,
                PreventivoId = p, Titolo = "Camper Riva", Stato = StatoCommessa.InLavorazione,
            };
            db.Commesse.Add(c);
            await db.SaveChangesAsync();
            commessa = c.Id;
        });
        return (p, commessa);
    }

    private static string TestoPdf(byte[] pdf)
    {
        using var documento = PdfDocument.Open(pdf);
        return string.Join(" ", documento.GetPages().SelectMany(p => p.GetWords()).Select(w => w.Text));
    }

    // --- Anagrafiche ---

    [Fact]
    public async Task Condizioni_validazione_permessi_e_predefinita()
    {
        var admin = _d.AdminA();
        var nuova = new { nome = "Acconto e saldo", rate = new[] { Rata(40, 0), Rata(50, 30) } };
        var errata = await admin.PostAsJsonAsync(A("/condizioni-pagamento"), nuova);
        Assert.Equal(HttpStatusCode.BadRequest, errata.StatusCode);
        Assert.Contains("\"rate\"", await errata.Content.ReadAsStringAsync());

        var buona = new { nome = "Acconto e saldo", rate = new[] { Rata(40, 0), Rata(60, 30) } };
        Assert.Equal(HttpStatusCode.Forbidden, (await _c.PostAsJsonAsync(A("/condizioni-pagamento"), buona)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().GetAsync(G("/condizioni-pagamento"))).StatusCode);
        var creata = await admin.PostAsJsonAsync(A("/condizioni-pagamento"), buona);
        Assert.Equal(HttpStatusCode.Created, creata.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(A("/condizioni-pagamento"), new { nome = "ACCONTO E SALDO", buona.rate })).StatusCode);

        var altra = await CondizioneIdAsync("60 giorni", _d.AziendaB);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(G($"/condizioni-pagamento/{altra}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.PutAsJsonAsync(A($"/condizioni-pagamento/{altra}"), buona)).StatusCode);

        var predefinita = await admin.DeleteAsync(A($"/condizioni-pagamento/{_trenta}"));
        Assert.Equal(HttpStatusCode.BadRequest, predefinita.StatusCode);

        var x = await J(creata);
        await J(await admin.PutAsJsonAsync(A($"/condizioni-pagamento/{Id(x)}"),
            new { nome = "Acconto e saldo", predefinita = true, buona.rate, xmin = x.GetProperty("xmin").GetUInt32() }));
        Assert.False((await LeggiAsync(G($"/condizioni-pagamento/{_trenta}"))).GetProperty("predefinita").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(A($"/condizioni-pagamento/{_rate}"))).StatusCode);

        var esempio = await LeggiAsync(G($"/condizioni-pagamento/{Id(x)}/esempio?data=2027-03-15&totale=100"));
        Assert.Equal([40m, 60m], esempio.EnumerateArray().Select(s => s.GetProperty("importo").GetDecimal()));
    }

    [Fact]
    public async Task Condizione_usata_ha_le_rate_bloccate_e_si_disattiva()
    {
        var admin = _d.AdminA();
        await AbitudineAsync(_cliente, _rate, _riba);
        var fattura = await LiberaAsync();
        var x = await LeggiAsync(G($"/condizioni-pagamento/{_rate}"));
        var xmin = x.GetProperty("xmin").GetUInt32();

        var rate = await admin.PutAsJsonAsync(A($"/condizioni-pagamento/{_rate}"),
            new { nome = "30/60 fine mese", rate = new[] { Rata(100, 30) }, xmin });
        Assert.Equal(HttpStatusCode.Conflict, rate.StatusCode);
        await J(await admin.PutAsJsonAsync(A($"/condizioni-pagamento/{_rate}"),
            new { nome = "Due rate", rate = new[] { Rata(50, 30, true), Rata(50, 60, true) }, xmin }));
        Assert.Equal(Testo(fattura, "condizioneDescrizione"),
            Testo(await LeggiAsync(G($"/fatture/{Id(fattura)}")), "condizioneDescrizione"));

        var eliminata = await J(await admin.DeleteAsync(A($"/condizioni-pagamento/{_rate}")));
        Assert.True(eliminata.GetProperty("disattivato").GetBoolean());
        // Disattivata: il nuovo documento propone la predefinita.
        Assert.Equal(_trenta, Intero(await LiberaAsync(), "condizionePagamentoId"));
    }

    [Fact]
    public async Task Modalita_codici_permessi_e_uso()
    {
        var admin = _d.AdminA();
        foreach (var nome in new[] { "POS", "PayPal" })
            Assert.Equal(HttpStatusCode.Created,
                (await admin.PostAsJsonAsync(A("/modalita-pagamento"), new { nome, codice = "MP08" })).StatusCode);
        var errata = await admin.PostAsJsonAsync(A("/modalita-pagamento"), new { nome = "Altro", codice = "MP99" });
        Assert.Equal(HttpStatusCode.BadRequest, errata.StatusCode);
        Assert.Contains("\"codice\"", await errata.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync(A("/modalita-pagamento"), new { nome = "pos", codice = "MP08" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _c.PostAsJsonAsync(A("/modalita-pagamento"), new { nome = "X", codice = "MP08" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().GetAsync(G("/modalita-pagamento"))).StatusCode);
        var altra = await ModalitaIdAsync("Contanti", _d.AziendaB);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(G($"/modalita-pagamento/{altra}"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.DeleteAsync(A($"/modalita-pagamento/{_bonifico}"))).StatusCode);

        await AbitudineAsync(_cliente, null, _riba);
        await LiberaAsync();
        var riba = await LeggiAsync(G($"/modalita-pagamento/{_riba}"));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(A($"/modalita-pagamento/{_riba}"),
            new { nome = "Ri.Ba.", codice = "MP05", xmin = riba.GetProperty("xmin").GetUInt32() })).StatusCode);

        var assegno = await ModalitaIdAsync("Assegno");
        await AbitudineAsync(_fornitore, null, assegno, acquisto: true);
        Assert.True((await J(await admin.DeleteAsync(A($"/modalita-pagamento/{assegno}")))).GetProperty("disattivato")
            .GetBoolean());
        Assert.Equal(assegno, await _f.LeggiAsync(db => db.Soggetti.IgnoreQueryFilters().Where(s => s.Id == _fornitore)
            .Select(s => s.ModalitaAcquistoId).SingleAsync()));
    }

    [Fact]
    public async Task Dati_iniziali_senza_duplicati()
    {
        var azienda = 0;
        await _f.SeedAsync(async db =>
        {
            var x = new Azienda { RagioneSociale = "Nuova" };
            db.Aziende.Add(x);
            await db.SaveChangesAsync();
            azienda = x.Id;
        });
        for (var i = 0; i < 2; i++)
        {
            await using var scope = _f.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IDatiInizialiAzienda>().CreaAsync(azienda, default);
        }

        var condizioni = await _f.LeggiAsync(db => db.CondizioniPagamento.IgnoreQueryFilters()
            .Where(x => x.AziendaId == azienda).ToListAsync());
        var modalita = await _f.LeggiAsync(db => db.ModalitaPagamento.IgnoreQueryFilters()
            .Where(x => x.AziendaId == azienda).ToListAsync());
        Assert.Equal((7, "30 giorni"), (condizioni.Count, condizioni.Single(x => x.Predefinita).Nome));
        Assert.Equal((5, "Bonifico"), (modalita.Count, modalita.Single(x => x.Predefinita).Nome));
    }

    // --- Soggetti e preventivi ---

    [Fact]
    public async Task Soggetto_con_le_due_coppie()
    {
        var sessanta = await CondizioneIdAsync("60 giorni");
        object Corpo(int condizione) => new
        {
            forma = "Azienda", statoCliente = "Cliente", fornitore = true, denominazione = "Elettronica Nord srl",
            condizioneVenditaId = condizione, condizioneAcquistoId = sessanta, modalitaVenditaId = _riba,
        };
        var creato = await J(await _c.PostAsJsonAsync(G("/soggetti"), Corpo(_trenta)));
        Assert.Equal((_trenta, sessanta, _riba), (Intero(creato, "condizioneVenditaId")!.Value,
            Intero(creato, "condizioneAcquistoId")!.Value, Intero(creato, "modalitaVenditaId")!.Value));

        var altra = await CondizioneIdAsync("60 giorni", _d.AziendaB);
        Assert.Equal(HttpStatusCode.BadRequest, (await _c.PostAsJsonAsync(G("/soggetti"), Corpo(altra))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _d.OperatoreA().PostAsJsonAsync(G("/soggetti"), Corpo(_trenta))).StatusCode);
    }

    [Fact]
    public async Task Preventivo_proposta_copia_variante_e_pdf()
    {
        await AbitudineAsync(_cliente, _rate, _riba);
        var (p, commessa) = await CommessaAsync();
        var scheda = await LeggiAsync(G($"/preventivi/{p}"));
        Assert.Equal((_rate, _riba), (Intero(scheda, "condizionePagamentoId")!.Value, Intero(scheda, "modalitaPagamentoId")!.Value));

        var pdf = TestoPdf(await (await _c.GetAsync(G($"/preventivi/{p}/pdf"))).Content.ReadAsByteArrayAsync());
        Assert.Contains("30/60", pdf);
        Assert.Contains("Ri.Ba.", pdf);
        Assert.Contains("30% alla conferma", pdf);

        // L'accordo del cliente cambia: copia e variante restano su quello del preventivo.
        await AbitudineAsync(_cliente, _trenta, _bonifico);
        foreach (var nuovo in new[]
                 {
                     await J(await _c.PostAsJsonAsync(G($"/preventivi/{p}/duplica"), new { })),
                     await J(await _c.PostAsJsonAsync(G($"/commesse/{commessa}/varianti"), new { })),
                 })
        {
            var x = await LeggiAsync(G($"/preventivi/{Id(nuovo)}"));
            Assert.Equal((_rate, _riba), (Intero(x, "condizionePagamentoId")!.Value, Intero(x, "modalitaPagamentoId")!.Value));
        }

        Assert.Equal(HttpStatusCode.Conflict, (await _c.PutAsJsonAsync(G($"/preventivi/{p}"),
            new { soggettoId = _cliente, oggetto = "Allestimento", condizionePagamentoId = _trenta, xmin = scheda.GetProperty("xmin").GetUInt32() })).StatusCode);
    }

    [Fact]
    public async Task Preventivo_senza_campi_li_mantiene_e_rifiuta_quelli_altrui()
    {
        await AbitudineAsync(_cliente, _rate, _riba);
        var p = await NuovoPreventivoAsync();
        await AbitudineAsync(_cliente, _trenta, _bonifico);

        var aggiornato = await J(await _c.PutAsJsonAsync(G($"/preventivi/{Id(p)}"),
            new { soggettoId = _cliente, oggetto = "Allestimento", xmin = p.GetProperty("xmin").GetUInt32() }));
        Assert.Equal(_rate, Intero(aggiornato, "condizionePagamentoId"));

        var altra = await CondizioneIdAsync("60 giorni", _d.AziendaB);
        Assert.Equal(HttpStatusCode.BadRequest, (await _c.PostAsJsonAsync(G("/preventivi"),
            new { soggettoId = _cliente, oggetto = "X", condizionePagamentoId = altra })).StatusCode);
    }

    // --- Fatture ---

    [Fact]
    public async Task Acconto_e_saldo_seguono_il_preventivo_fino_a_xml_e_pdf()
    {
        await AbitudineAsync(_cliente, _rate, _riba);
        var (_, commessa) = await CommessaAsync();
        await AbitudineAsync(_cliente, _trenta, _bonifico);

        var acconto = await J(await _c.PostAsJsonAsync(G($"/commesse/{commessa}/fatture/acconto"), new { importo = 342m }));
        Assert.Equal((_rate, _riba), (Intero(acconto, "condizionePagamentoId")!.Value, Intero(acconto, "modalitaPagamentoId")!.Value));
        await EmettiAsync(Id(acconto));

        var saldo = await J(await _c.PostAsJsonAsync(G($"/commesse/{commessa}/fatture/saldo"), new { }));
        Assert.Equal((_rate, "MP12"), (Intero(saldo, "condizionePagamentoId")!.Value, Testo(saldo, "modalitaPagamento")));
        List<(string, decimal)> attese = [("2027-04-30", 478.80m), ("2027-05-31", 478.80m)];
        Assert.Equal(attese, Scadenze(saldo, "scadenzeProposte"));

        var emessa = await EmettiAsync(Id(saldo));
        Assert.Equal(attese, Scadenze(emessa));

        var xml = await (await _c.GetAsync(G($"/fatture/{Id(saldo)}/xml"))).Content.ReadAsStringAsync();
        Assert.Empty(ValidatoreSchemaFatturaPa.Valida(xml));
        Assert.Contains("<CondizioniPagamento>TP01</CondizioniPagamento>", xml);
        Assert.Equal(2, xml.Split("<ModalitaPagamento>MP12</ModalitaPagamento>").Length - 1);

        var pdf = TestoPdf(await (await _c.GetAsync(G($"/fatture/{Id(saldo)}/pdf"))).Content.ReadAsByteArrayAsync());
        Assert.Contains("Ri.Ba.", pdf);
        Assert.DoesNotContain("MP12", pdf);

        Assert.Equal(HttpStatusCode.Conflict, (await _c.PutAsJsonAsync(G($"/fatture/{Id(saldo)}"),
            new { soggettoId = _cliente, data = "2027-03-15", condizionePagamentoId = _trenta, xmin = emessa.GetProperty("xmin").GetUInt32() })).StatusCode);

        var nota = await J(await _c.PostAsJsonAsync(G($"/fatture/{Id(saldo)}/nota-credito"), new { }));
        Assert.Equal((null, _riba), (Intero(nota, "condizionePagamentoId"), Intero(nota, "modalitaPagamentoId")!.Value));
        Assert.Empty(Scadenze(nota, "scadenzeProposte"));
    }

    [Fact]
    public async Task Fattura_libera_predefinite_scadenze_a_mano_e_riferimenti_altrui()
    {
        var bozza = await LiberaAsync(100m);
        Assert.Equal((_trenta, _bonifico), (Intero(bozza, "condizionePagamentoId")!.Value, Intero(bozza, "modalitaPagamentoId")!.Value));
        Assert.Equal([("2027-04-14", 122m)], Scadenze(bozza, "scadenzeProposte"));

        var altra = await CondizioneIdAsync("60 giorni", _d.AziendaB);
        Assert.Equal(HttpStatusCode.BadRequest, (await _c.PutAsJsonAsync(G($"/fatture/{Id(bozza)}"),
            new { soggettoId = _cliente, condizionePagamentoId = altra, xmin = bozza.GetProperty("xmin").GetUInt32() })).StatusCode);

        var errate = await _c.PostAsJsonAsync(G($"/fatture/{Id(bozza)}/emetti"),
            new { scadenze = new[] { new { data = "2027-04-01", importo = 100m } } });
        Assert.Equal(HttpStatusCode.BadRequest, errate.StatusCode);

        var emessa = await EmettiAsync(Id(bozza), new
        {
            scadenze = new[] { new { data = "2027-04-01", importo = 22m }, new { data = "2027-05-01", importo = 100m } },
        });
        Assert.Equal([("2027-04-01", 22m), ("2027-05-01", 100m)], Scadenze(emessa));
    }

    [Fact]
    public async Task Condizione_disattivata_resta_valida_se_concordata_nel_preventivo()
    {
        await AbitudineAsync(_cliente, _rate, _riba);
        var (_, commessa) = await CommessaAsync();
        await AbitudineAsync(_cliente, null, null);

        var admin = _d.AdminA();
        foreach (var url in new[] { $"/condizioni-pagamento/{_rate}", $"/modalita-pagamento/{_riba}" })
            Assert.True((await J(await admin.DeleteAsync(A(url)))).GetProperty("disattivato").GetBoolean());

        var acconto = await J(await _c.PostAsJsonAsync(G($"/commesse/{commessa}/fatture/acconto"), new { importo = 100m }));
        Assert.Equal((_rate, _riba), (Intero(acconto, "condizionePagamentoId")!.Value, Intero(acconto, "modalitaPagamentoId")!.Value));
    }

    // --- Fatture ricevute e scadenzario ---

    private static string Xml(string numero, string? scadenza = null, string tipo = "TD01") => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <p:FatturaElettronica versione="FPR12" xmlns:p="http://ivaservizi.agenziaentrate.gov.it/docs/xsd/fatture/v1.2">
          <FatturaElettronicaHeader>
            <CedentePrestatore>
              <DatiAnagrafici>
                <IdFiscaleIVA><IdPaese>IT</IdPaese><IdCodice>{PivaFornitore}</IdCodice></IdFiscaleIVA>
                <Anagrafica><Denominazione>Ricambi Srl</Denominazione></Anagrafica>
              </DatiAnagrafici>
            </CedentePrestatore>
            <CessionarioCommittente>
              <DatiAnagrafici><IdFiscaleIVA><IdPaese>IT</IdPaese><IdCodice>{Piva}</IdCodice></IdFiscaleIVA></DatiAnagrafici>
            </CessionarioCommittente>
          </FatturaElettronicaHeader>
          <FatturaElettronicaBody>
            <DatiGenerali><DatiGeneraliDocumento>
              <TipoDocumento>{tipo}</TipoDocumento><Divisa>EUR</Divisa><Data>2027-03-15</Data><Numero>{numero}</Numero>
              <ImportoTotaleDocumento>122.00</ImportoTotaleDocumento>
            </DatiGeneraliDocumento></DatiGenerali>
            <DatiBeniServizi><DatiRiepilogo><AliquotaIVA>22.00</AliquotaIVA><ImponibileImporto>100.00</ImponibileImporto><Imposta>22.00</Imposta></DatiRiepilogo></DatiBeniServizi>
            {(scadenza is null ? "" : $"<DatiPagamento><CondizioniPagamento>TP02</CondizioniPagamento><DettaglioPagamento><ModalitaPagamento>MP05</ModalitaPagamento><DataScadenzaPagamento>{scadenza}</DataScadenzaPagamento><ImportoPagamento>122.00</ImportoPagamento></DettaglioPagamento></DatiPagamento>")}
          </FatturaElettronicaBody>
        </p:FatturaElettronica>
        """;

    private async Task<JsonElement> AnteprimaAsync(string xml)
    {
        var modulo = new MultipartFormDataContent();
        var parte = new ByteArrayContent(Encoding.UTF8.GetBytes(xml));
        parte.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        modulo.Add(parte, "file", "it001.xml");
        return (await J(await _c.PostAsync(G("/fatture-fornitori/importazione/anteprima"), modulo)))[0];
    }

    [Fact]
    public async Task Fatture_ricevute_con_la_condizione_del_fornitore()
    {
        object Manuale(string numero, string tipo = "TD01") => new
        {
            fornitoreId = _fornitore, numero, data = "2027-03-15", imponibile = 100m, iva = 22m, tipoDocumento = tipo,
        };
        var senza = await J(await _c.PostAsJsonAsync(G("/fatture-fornitori"), Manuale("1")));
        Assert.Equal([("2027-03-15", 122m)], Scadenze(senza));

        await AbitudineAsync(_fornitore, _rate, _riba, acquisto: true);
        List<(string, decimal)> attese = [("2027-04-30", 61m), ("2027-05-31", 61m)];
        Assert.Equal(attese, Scadenze(await J(await _c.PostAsJsonAsync(G("/fatture-fornitori"), Manuale("2")))));

        var calcolata = await AnteprimaAsync(Xml("3"));
        Assert.True(calcolata.GetProperty("scadenzeCalcolate").GetBoolean());
        Assert.Equal(attese, Scadenze(calcolata));
        var dalFile = await AnteprimaAsync(Xml("4", "2027-06-10"));
        Assert.False(dalFile.GetProperty("scadenzeCalcolate").GetBoolean());
        Assert.Equal([("2027-06-10", 122m)], Scadenze(dalFile));
        Assert.False((await AnteprimaAsync(Xml("5", tipo: "TD04"))).GetProperty("scadenzeCalcolate").GetBoolean());
    }

    [Fact]
    public async Task Scadenzario_con_modalita_metodo_e_filtro()
    {
        var contanti = await ModalitaIdAsync("Contanti");
        await AbitudineAsync(_cliente, _trenta, contanti);
        await EmettiAsync(Id(await LiberaAsync()));
        await AbitudineAsync(_cliente, _trenta, _riba);
        await EmettiAsync(Id(await LiberaAsync(200m)));
        await J(await _c.PostAsJsonAsync(G("/scadenze"),
            new { verso = "Incasso", descrizione = "Caparra", data = "2027-04-01", importo = 50m }));

        var tutte = (await LeggiAsync(G("/scadenze?verso=Incasso"))).GetProperty("elementi").EnumerateArray()
            .Select(x => (Testo(x, "modalita"), Testo(x, "metodoProposto"))).ToHashSet();
        Assert.Equal([("Contanti", "Contanti"), ("Ri.Ba.", "Altro"), (null, "Bonifico")], tutte);

        var filtrate = (await LeggiAsync(G($"/scadenze?modalitaId={_riba}"))).GetProperty("elementi");
        Assert.Equal("Ri.Ba.", Testo(Assert.Single(filtrate.EnumerateArray().ToList()), "modalita"));
    }

    // --- Migration ---

    [Fact]
    public async Task La_migration_converte_i_giorni_e_collega_le_fatture()
    {
        var bozza = Id(await LiberaAsync());
        var emessa = Id(await EmettiAsync(Id(await LiberaAsync())));
        var altre = new List<int> { _d.AziendaA, _d.AziendaB };
        await _f.SeedAsync(async db =>
        {
            var nuove = new[] { new Azienda { RagioneSociale = "C" }, new Azienda { RagioneSociale = "D" } };
            db.Aziende.AddRange(nuove);
            await db.SaveChangesAsync();
            altre.AddRange(nuove.Select(x => x.Id));
        });

        // Si torna allo schema precedente, si mettono i dati di allora e si riapplica.
        await _f.SeedAsync(db => db.GetService<IMigrator>().MigrateAsync("Collaboratori"));
        int[] giorni = [0, 30, 60, 45];
        await _f.SeedAsync(async db =>
        {
            for (var i = 0; i < giorni.Length; i++)
                await db.Database.ExecuteSqlAsync($"""UPDATE "Aziende" SET "GiorniPagamento" = {giorni[i]} WHERE "Id" = {altre[i]}""");
            await db.Database.ExecuteSqlAsync($"""UPDATE "Fatture" SET "ModalitaPagamento" = 'MP12' WHERE "Id" = {emessa}""");
        });
        await _f.SeedAsync(db => db.Database.MigrateAsync());

        var predefinite = await _f.LeggiAsync(db => db.CondizioniPagamento.IgnoreQueryFilters()
            .Where(x => x.Predefinita).ToDictionaryAsync(x => x.AziendaId, x => x.Nome));
        Assert.Equal(["Rimessa diretta", "30 giorni", "60 giorni", "45 giorni"], altre.Select(a => predefinite[a]));

        var riba = await ModalitaIdAsync("Ri.Ba.");
        var rimessa = await CondizioneIdAsync("Rimessa diretta");
        var fatture = await _f.LeggiAsync(db => db.Fatture.IgnoreQueryFilters().ToDictionaryAsync(x => x.Id));
        Assert.Equal((riba, (int?)null), (fatture[emessa].ModalitaPagamentoId!.Value, fatture[emessa].CondizionePagamentoId));
        Assert.Equal(rimessa, fatture[bozza].CondizionePagamentoId);

        // Vincoli: percentuale, predefinita unica, riferimento di un'altra azienda.
        var altrui = await CondizioneIdAsync("60 giorni", _d.AziendaB);
        foreach (var sql in new[]
                 {
                     $"""UPDATE "RateCondizione" SET "Percentuale" = 0 WHERE "CondizioneId" = {rimessa}""",
                     $"""UPDATE "CondizioniPagamento" SET "Predefinita" = true WHERE "Id" = {altrui}""",
                     $"""UPDATE "Soggetti" SET "CondizioneVenditaId" = {altrui} WHERE "Id" = {_cliente}""",
                 })
        {
            await Assert.ThrowsAsync<PostgresException>(() => _f.SeedAsync(db => db.Database.ExecuteSqlRawAsync(sql)));
        }

        // La migration inversa ricrea i giorni dalla prima rata della predefinita.
        await _f.SeedAsync(db => db.GetService<IMigrator>().MigrateAsync("Collaboratori"));
        var ripristinati = await _f.LeggiAsync(db => db.Database
            .SqlQuery<int>($"""SELECT "GiorniPagamento"::int AS "Value" FROM "Aziende" WHERE "Id" = {altre[3]}""").SingleAsync());
        Assert.Equal(45, ripristinati);
    }
}
