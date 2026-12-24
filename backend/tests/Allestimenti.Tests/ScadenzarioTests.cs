using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Api.Funzionalita.Importazioni;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.FatturaPa;

namespace Allestimenti.Tests;

[Collection("pg")]
public class ScadenzarioTests(PostgresFixture pg) : IAsyncLifetime
{
    private const string Piva = "01234567890";
    private const string PivaFornitore = "09876543210";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    // Mercoledì 10 marzo 2027.
    private readonly FakeTimeProvider _orologio = new(new DateTimeOffset(2027, 3, 10, 9, 0, 0, TimeSpan.Zero));
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _c = null!;
    private int _cliente;
    private int _fornitore;
    private int _iva22;
    private int _iva10;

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
                Email = "marco.riva@example.it",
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
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private string G(string percorso, int? azienda = null) => $"/api/v1/aziende/{azienda ?? _d.AziendaA}/gestione{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private Task<ScadenzeElencoRisposta> ElencoAsync(string query = "") => ElencoAsync(_c, query);
    private async Task<ScadenzeElencoRisposta> ElencoAsync(HttpClient c, string query)
        => await Leggi<ScadenzeElencoRisposta>(await c.GetAsync(G("/scadenze" + query)));

    /// <summary>Fattura emessa da 957,60 €.</summary>
    private async Task<FatturaDto> FatturaAsync()
    {
        var bozza = await Leggi<FatturaDto>(await _c.PostAsJsonAsync(G("/fatture"), new
        {
            soggettoId = _cliente,
            righe = new[]
            {
                new { descrizione = "Impianto", quantita = 1, prezzoUnitario = 665m, aliquotaIvaId = _iva22 },
                new { descrizione = "Arredi", quantita = 1, prezzoUnitario = 133m, aliquotaIvaId = _iva10 },
            },
        }));
        var emessa = await Leggi<FatturaDto>(await _c.PostAsJsonAsync(G($"/fatture/{bozza.Id}/emetti"), new { }));
        Assert.Equal(957.60m, emessa.Totale);
        return emessa;
    }

    private Task<HttpResponseMessage> PagaAsync(int scadenza, decimal importo, DateOnly? data = null)
        => _c.PostAsJsonAsync(G($"/scadenze/{scadenza}/pagamenti"), new { importo, data });

    private async Task<int> LiberaAsync(decimal importo, string data, object? altro = null, string verso = "Pagamento")
    {
        var r = await _c.PostAsJsonAsync(G("/scadenze"), new { verso, descrizione = "Affitto", data, importo });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    // --- Pagamenti (3.1) ---

    [Fact]
    public async Task Pagamento_parziale_totale_e_oltre_il_residuo()
    {
        var f = await FatturaAsync();
        var s = f.Scadenze.Single();

        var parziale = await Leggi<ScadenzaSchedaDto>(await PagaAsync(s.Id, 500m));
        Assert.Equal((500m, 457.60m), (parziale.Scadenza.Pagato, parziale.Scadenza.Residuo));
        Assert.Single((await ElencoAsync("?stato=Aperte")).Elementi);

        Assert.Equal(HttpStatusCode.Conflict, (await PagaAsync(s.Id, 457.61m)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PagaAsync(s.Id, 1m, new DateOnly(2027, 3, 11))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PagaAsync(s.Id, 0m)).StatusCode);
        // Un rimborso non può superare quanto incassato.
        Assert.Equal(HttpStatusCode.Conflict, (await PagaAsync(s.Id, -500.01m)).StatusCode);

        var saldata = await Leggi<ScadenzaSchedaDto>(await PagaAsync(s.Id, 457.60m));
        Assert.Equal(0m, saldata.Scadenza.Residuo);
        Assert.Empty((await ElencoAsync("?stato=Aperte")).Elementi);
        Assert.Single((await ElencoAsync("?stato=Saldate")).Elementi);
        var fattura = await Leggi<FatturaDto>(await _c.GetAsync(G($"/fatture/{f.Id}")));
        Assert.Equal(957.60m, fattura.Scadenze.Single().Pagato);

        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync(G($"/pagamenti/{saldata.Pagamenti[1].Id}"))).StatusCode);
        Assert.Equal(457.60m, (await ElencoAsync()).Elementi.Single().Residuo);
    }

    [Fact]
    public async Task La_scadenza_di_una_fattura_non_si_elimina_e_gli_incassi_bloccano_la_correzione()
    {
        var f = await FatturaAsync();
        var id = f.Scadenze.Single().Id;
        Assert.Equal(HttpStatusCode.Conflict, (await _c.DeleteAsync(G($"/scadenze/{id}"))).StatusCode);

        await Leggi<ScadenzaSchedaDto>(await PagaAsync(id, 100m));
        await Leggi<FatturaDto>(await _c.PostAsJsonAsync(G($"/fatture/{f.Id}/scartata"), new { motivo = "Dati errati" }));
        Assert.Equal(HttpStatusCode.Conflict, (await _c.PostAsJsonAsync(G($"/fatture/{f.Id}/correggi"), new { })).StatusCode);
    }

    [Fact]
    public async Task Sollecito_con_numero_residuo_e_iban()
    {
        var f = await FatturaAsync();
        var id = f.Scadenze.Single().Id;
        Assert.Equal(HttpStatusCode.Conflict, (await _c.PostAsync(G($"/scadenze/{id}/sollecitata"), null)).StatusCode);

        _orologio.SetUtcNow(new DateTimeOffset(2027, 4, 21, 9, 0, 0, TimeSpan.Zero));
        var s = await Leggi<SollecitoDto>(await _c.PostAsync(G($"/scadenze/{id}/sollecitata"), null));

        Assert.Equal("marco.riva@example.it", s.Destinatario);
        Assert.Contains(f.NumeroStampato!, s.Testo);
        Assert.Contains("957,60", s.Testo);
        Assert.Contains("IT60X0542811101000000123456", s.Testo);
        var elenco = await ElencoAsync("?stato=Scadute");
        Assert.Equal(new DateOnly(2027, 4, 21), elenco.Elementi.Single().SollecitataIl);
        Assert.Equal(957.60m, elenco.TotaleScaduto);
    }

    // --- Note di credito (3.2) ---

    [Fact]
    public async Task Nota_di_credito_compensata()
    {
        var f = await FatturaAsync();
        var nota = await Leggi<FatturaDto>(await _c.PostAsJsonAsync(G($"/fatture/{f.Id}/nota-credito"), new
        {
            righe = new[] { new { descrizione = "Abbuono", quantita = 1, prezzoUnitario = 81.97m, aliquotaIvaId = _iva22 } },
        }));
        nota = await Leggi<FatturaDto>(await _c.PostAsJsonAsync(G($"/fatture/{nota.Id}/emetti"), new { }));
        Assert.Equal(100m, nota.Totale);
        var (idFattura, idNota) = (f.Scadenze.Single().Id, nota.Scadenze.Single().Id);

        var r = await Leggi<ScadenzaSchedaDto>(await _c.PostAsJsonAsync(G("/scadenze/compensa"), new { scadenzaId = idFattura, notaId = idNota }));

        Assert.Equal(857.60m, r.Scadenza.Residuo);
        var tutte = (await ElencoAsync()).Elementi;
        Assert.Equal(0m, tutte.Single(x => x.Id == idNota).Residuo);
        Assert.Equal(HttpStatusCode.Conflict, (await _c.PostAsJsonAsync(G("/scadenze/compensa"),
            new { scadenzaId = idFattura, notaId = idNota })).StatusCode);

        // Annullando un lato se ne vanno entrambi.
        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync(G($"/pagamenti/{r.Pagamenti.Single().Id}"))).StatusCode);
        Assert.Equal([957.60m, -100m], (await ElencoAsync()).Elementi.OrderByDescending(x => x.Importo).Select(x => x.Residuo));
    }

    // --- Libere e ricorrenti (3.6) ---

    [Fact]
    public async Task Affitto_ripetuto_e_modifica_delle_successive_non_pagate()
    {
        var r = await _c.PostAsJsonAsync(G("/scadenze"), new
        {
            verso = "Pagamento", descrizione = "Affitto", data = "2027-01-31", importo = 800, ripetiFino = "2027-12-31",
        });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var mensili = (await ElencoAsync("?dimensione=100")).Elementi;
        Assert.Equal(12, mensili.Count);
        Assert.Equal([new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 31)], mensili.Take(3).Select(x => x.Data));

        // Gennaio pagato e aprile in parte.
        await Leggi<ScadenzaSchedaDto>(await PagaAsync(mensili[0].Id, 800m));
        await Leggi<ScadenzaSchedaDto>(await PagaAsync(mensili[3].Id, 10m));

        var m = await _c.PutAsJsonAsync(G($"/scadenze/{mensili[2].Id}"), new
        {
            verso = "Pagamento", descrizione = "Affitto nuovo", data = "2027-03-31", importo = 850, tutteLeSuccessive = true,
        });
        Assert.True(m.IsSuccessStatusCode, await m.Content.ReadAsStringAsync());

        var dopo = (await ElencoAsync("?dimensione=100")).Elementi;
        Assert.Equal([800m, 800m, 850m, 800m, 850m], dopo.Take(5).Select(x => x.Importo));
        Assert.Equal(9, dopo.Count(x => x.Importo == 850m));
        Assert.Equal(mensili.Select(x => x.Data), dopo.Select(x => x.Data));

        Assert.Equal(HttpStatusCode.Conflict, (await _c.DeleteAsync(G($"/scadenze/{dopo[0].Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync(G($"/scadenze/{dopo[1].Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _c.PostAsJsonAsync(G("/scadenze"), new
        {
            verso = "Pagamento", descrizione = "Rata", data = "2027-01-01", importo = 1, ripetiFino = "2032-01-01",
        })).StatusCode);
    }

    // --- Previsione ---

    [Fact]
    public async Task Previsione_per_settimana_con_le_scadute_distinte()
    {
        await LiberaAsync(300m, "2027-03-01", verso: "Incasso");
        await LiberaAsync(1000m, "2027-03-12", verso: "Incasso");
        await LiberaAsync(800m, "2027-03-16");

        var p = await Leggi<PrevisioneDto>(await _c.GetAsync(G("/scadenze/previsione?settimane=3&saldo=50")));

        Assert.Equal(new ImportiPrevisti(300m, 0m), p.Scadute);
        Assert.Equal(new DateOnly(2027, 3, 8), p.Settimane[0].Dal);
        Assert.Equal([1050m, 250m, 250m], p.Settimane.Select(s => s.Saldo));
    }

    [Fact]
    public async Task Registro_excel_dei_pagamenti()
    {
        var id = await LiberaAsync(800m, "2027-03-05");
        await Leggi<ScadenzaSchedaDto>(await PagaAsync(id, 800m));

        var r = await _c.GetAsync(G("/pagamenti/registro?dal=2027-03-01&al=2027-03-31"));

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using var libro = new XLWorkbook(await r.Content.ReadAsStreamAsync());
        Assert.Equal(800m, libro.Worksheet(1).Cell(2, 6).GetValue<decimal>());
    }

    // --- Fatture dei fornitori (3.3, 3.4, 3.5) ---

    private static string Xml(string numero = "A/1", string destinatario = Piva, string tipo = "TD01", string? scadenze = "2027-04-30",
        string partitaIva = PivaFornitore, string anagrafica = "<Denominazione>Ricambi Srl</Denominazione>", string prologo = "")
        => $"""
            <?xml version="1.0" encoding="UTF-8"?>{prologo}
            <p:FatturaElettronica versione="FPR12" xmlns:p="http://ivaservizi.agenziaentrate.gov.it/docs/xsd/fatture/v1.2">
              <FatturaElettronicaHeader>
                <CedentePrestatore>
                  <DatiAnagrafici>
                    <IdFiscaleIVA><IdPaese>IT</IdPaese><IdCodice>{partitaIva}</IdCodice></IdFiscaleIVA>
                    <Anagrafica>{anagrafica}</Anagrafica>
                  </DatiAnagrafici>
                  <Sede><Indirizzo>Via Po 3</Indirizzo><CAP>10100</CAP><Comune>Torino</Comune><Provincia>TO</Provincia><Nazione>IT</Nazione></Sede>
                </CedentePrestatore>
                <CessionarioCommittente>
                  <DatiAnagrafici><IdFiscaleIVA><IdPaese>IT</IdPaese><IdCodice>{destinatario}</IdCodice></IdFiscaleIVA></DatiAnagrafici>
                </CessionarioCommittente>
              </FatturaElettronicaHeader>
              <FatturaElettronicaBody>
                <DatiGenerali><DatiGeneraliDocumento>
                  <TipoDocumento>{tipo}</TipoDocumento><Divisa>EUR</Divisa><Data>2027-03-01</Data><Numero>{numero}</Numero>
                  <ImportoTotaleDocumento>122.00</ImportoTotaleDocumento>
                </DatiGeneraliDocumento></DatiGenerali>
                <DatiBeniServizi><DatiRiepilogo><AliquotaIVA>22.00</AliquotaIVA><ImponibileImporto>100.00</ImponibileImporto><Imposta>22.00</Imposta></DatiRiepilogo></DatiBeniServizi>
                {(scadenze is null ? "" : $"<DatiPagamento><CondizioniPagamento>TP02</CondizioniPagamento><DettaglioPagamento><ModalitaPagamento>MP05</ModalitaPagamento><DataScadenzaPagamento>{scadenze}</DataScadenzaPagamento><ImportoPagamento>122.00</ImportoPagamento></DettaglioPagamento></DatiPagamento>")}
              </FatturaElettronicaBody>
            </p:FatturaElettronica>
            """;

    private static byte[] P7m(string xml)
    {
        using var chiave = RSA.Create(2048);
        using var certificato = new CertificateRequest("CN=Test", chiave, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var cms = new SignedCms(new ContentInfo(Encoding.UTF8.GetBytes(xml)));
        cms.ComputeSignature(new CmsSigner(certificato));
        return cms.Encode();
    }

    private static MultipartFormDataContent Modulo(object? scelte, params (string Nome, byte[] Contenuto)[] file)
    {
        var modulo = new MultipartFormDataContent();
        foreach (var (nome, contenuto) in file)
        {
            var parte = new ByteArrayContent(contenuto);
            parte.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            modulo.Add(parte, "file", nome);
        }
        if (scelte is not null) modulo.Add(new StringContent(JsonSerializer.Serialize(scelte, Json)), "scelte");
        return modulo;
    }

    private static (string, byte[]) File(string nome, string xml) => (nome, Encoding.UTF8.GetBytes(xml));

    private async Task<List<FatturaAnteprimaDto>> AnteprimaAsync(params (string, byte[])[] file)
        => await Leggi<List<FatturaAnteprimaDto>>(await _c.PostAsync(G("/fatture-fornitori/importazione/anteprima"), Modulo(null, file)));

    private async Task<EsitoFattureDto> ConfermaAsync(params (string, byte[])[] file)
        => await Leggi<EsitoFattureDto>(await _c.PostAsync(G("/fatture-fornitori/importazione/conferma"), Modulo(null, file)));

    [Fact]
    public async Task Importa_un_fornitore_conosciuto_una_sola_volta()
    {
        var file = File("it001.xml", Xml());
        var a = (await AnteprimaAsync(file)).Single();
        Assert.Equal((StatoElemento.Valido, _fornitore, false, 122m), (a.Stato, a.FornitoreId!.Value, a.NuovoFornitore, a.Totale));
        Assert.Equal(new DateOnly(2027, 4, 30), a.Scadenze.Single().Data);

        Assert.Equal(1, (await ConfermaAsync(file)).Registrate);

        Assert.Equal(StatoElemento.GiaPresente, (await AnteprimaAsync(file)).Single().Stato);
        var seconda = await ConfermaAsync(file);
        Assert.Equal((0, "Già presente"), (seconda.Registrate, seconda.Scartate.Single().Motivo));
        var s = (await ElencoAsync("?verso=Pagamento")).Elementi.Single();
        Assert.Equal((122m, _fornitore), (s.Importo, s.SoggettoId!.Value));

        var elenco = await Leggi<FattureFornitoreElencoRisposta>(await _c.GetAsync(G("/fatture-fornitori")));
        Assert.NotNull(elenco.UltimaImportazione);
        var id = elenco.Elementi.Single().Id;
        Assert.Equal(HttpStatusCode.OK, (await _c.GetAsync(G($"/fatture-fornitori/{id}/file"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _c.DeleteAsync(G($"/scadenze/{s.Id}"))).StatusCode);
        await Leggi<ScadenzaSchedaDto>(await PagaAsync(s.Id, 22m));
        Assert.Equal(HttpStatusCode.Conflict, (await _c.DeleteAsync(G($"/fatture-fornitori/{id}"))).StatusCode);
    }

    [Fact]
    public async Task Fornitore_privato_nuovo_p7m_senza_scadenze_e_nota_di_credito_in_zip()
    {
        var privato = Xml("7", partitaIva: "11111111111", anagrafica: "<Nome>Anna</Nome><Cognome>Neri</Cognome>", scadenze: null);
        using var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, true))
        {
            void Aggiungi(string nome, byte[] contenuto)
            {
                using var s = zip.CreateEntry(nome).Open();
                s.Write(contenuto);
            }
            Aggiungi("privato.xml", Encoding.UTF8.GetBytes(privato));
            Aggiungi("firmata.xml.p7m", P7m(Xml("F-2")));
            Aggiungi("base64.xml.p7m", Encoding.ASCII.GetBytes(Convert.ToBase64String(P7m(Xml("F-3")))));
            Aggiungi("nota.xml", Encoding.UTF8.GetBytes(Xml("NC-1", tipo: "TD04")));
        }
        var file = ("portale.zip", memoria.ToArray());

        var a = await AnteprimaAsync(file);
        Assert.All(a, x => Assert.Equal(StatoElemento.Valido, x.Stato));
        Assert.True(a[0].NuovoFornitore);
        Assert.Equal("Neri Anna", a[0].Fornitore);
        Assert.Equal(new DateOnly(2027, 3, 1), a[0].Scadenze.Single().Data);

        Assert.Equal(4, (await ConfermaAsync(file)).Registrate);

        var nuovo = await _f.LeggiAsync(db => db.Soggetti.IgnoreQueryFilters().SingleAsync(s => s.PartitaIva == "11111111111"));
        Assert.Equal((FormaSoggetto.Privato, true, _d.AziendaA), (nuovo.Forma, nuovo.Fornitore, nuovo.AziendaId));
        var scadenze = (await ElencoAsync("?verso=Pagamento&dimensione=100")).Elementi;
        Assert.Equal(-122m, scadenze.Single(s => s.Descrizione.StartsWith("Nota")).Importo);
        Assert.Equal(4, scadenze.Count);
    }

    [Fact]
    public async Task I_file_pericolosi_o_di_altri_sono_rifiutati_senza_fermare_i_validi()
    {
        const string dtd = "<!DOCTYPE x [<!ENTITY e SYSTEM \"file:///etc/passwd\">]>";
        (string, byte[])[] file =
        [
            File("dtd.xml", Xml("1", prologo: dtd)),
            File("altro.xml", Xml("2", destinatario: "99999999999")),
            ("grande.xml", new byte[LettoreFatturaPa.DimensioneMassima + 1]),
            File("non-fattura.xml", "<a/>"),
            ("rotta.xml.p7m", [0x30, 0x01, 0x02]),
            File("buona.xml", Xml("3")),
        ];

        var a = await AnteprimaAsync(file);

        Assert.Equal(5, a.Count(x => x.Stato == StatoElemento.Errore));
        Assert.Contains("altra partita IVA", a[1].Errori.Single());
        var esito = await ConfermaAsync(file);
        Assert.Equal((1, 5), (esito.Registrate, esito.Scartate.Count));
    }

    [Fact]
    public async Task Inserimento_a_mano_con_somma_delle_scadenze()
    {
        object Richiesta(decimal seconda) => new
        {
            fornitoreId = _fornitore, numero = "55", data = "2027-03-02", imponibile = 100, iva = 22,
            scadenze = new[] { new { data = "2027-04-01", importo = 61m }, new { data = "2027-05-01", importo = seconda } },
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await _c.PostAsJsonAsync(G("/fatture-fornitori"), Richiesta(60m))).StatusCode);

        var f = await Leggi<FatturaFornitoreDto>(await _c.PostAsJsonAsync(G("/fatture-fornitori"), Richiesta(61m)));

        Assert.Equal((122m, false, 2), (f.Totale, f.DaFile, f.Scadenze.Count));
        Assert.Equal(HttpStatusCode.Conflict, (await _c.PostAsJsonAsync(G("/fatture-fornitori"), Richiesta(61m))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync(G($"/fatture-fornitori/{f.Id}"))).StatusCode);
        Assert.Empty((await ElencoAsync()).Elementi);
    }

    // --- Isolamento e permessi (3.7) ---

    [Fact]
    public async Task Operatore_403_e_altra_azienda_404()
    {
        var id = await LiberaAsync(100m, "2027-03-05");
        var pagata = await Leggi<ScadenzaSchedaDto>(await PagaAsync(id, 40m));
        var fattura = await Leggi<FatturaFornitoreDto>(await _c.PostAsJsonAsync(G("/fatture-fornitori"),
            new { fornitoreId = _fornitore, numero = "9", data = "2027-03-02", imponibile = 10, iva = 0 }));

        var operatore = _d.OperatoreA();
        foreach (var percorso in new[] { "/scadenze", $"/scadenze/{id}", "/scadenze/previsione", "/fatture-fornitori" })
            Assert.Equal(HttpStatusCode.Forbidden, (await operatore.GetAsync(G(percorso))).StatusCode);

        var altro = _d.AdminB();
        string B(string percorso) => G(percorso, _d.AziendaB);
        Assert.Equal(HttpStatusCode.NotFound, (await altro.GetAsync(G("/scadenze"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await altro.GetAsync(B($"/scadenze/{id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await altro.DeleteAsync(B($"/scadenze/{id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await altro.PostAsJsonAsync(B($"/scadenze/{id}/pagamenti"), new { importo = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await altro.DeleteAsync(B($"/pagamenti/{pagata.Pagamenti[0].Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await altro.PostAsync(B($"/scadenze/{id}/sollecitata"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await altro.GetAsync(B($"/fatture-fornitori/{fattura.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await altro.DeleteAsync(B($"/fatture-fornitori/{fattura.Id}"))).StatusCode);
        Assert.Empty((await Leggi<ScadenzeElencoRisposta>(await altro.GetAsync(B("/scadenze")))).Elementi);
        Assert.Equal(HttpStatusCode.BadRequest, (await altro.PostAsJsonAsync(B("/scadenze"),
            new { verso = "Pagamento", descrizione = "x", data = "2027-03-01", importo = 1, soggettoId = _fornitore })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await altro.PostAsJsonAsync(B("/fatture-fornitori"),
            new { fornitoreId = _fornitore, numero = "1", data = "2027-03-02", imponibile = 10, iva = 0 })).StatusCode);
    }
}
