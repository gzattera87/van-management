using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using UglyToad.PdfPig;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.FatturaPa;

namespace Allestimenti.Tests;

[Collection("pg")]
public class FattureTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly FakeTimeProvider _orologio = new(new DateTimeOffset(2027, 3, 10, 9, 0, 0, TimeSpan.Zero));
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _c = null!;
    private int _cliente;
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
                ("01234567890", "01234567890", "Via Roma 1", "20100", "Milano", "MI");
            a.Iban = "IT60X0542811101000000123456";
            var s = new Soggetto
            {
                AziendaId = _d.AziendaA, Nome = "Marco", Cognome = "Riva", StatoCliente = StatoCliente.Cliente,
                CodiceFiscale = "RVIMRC80A01F205X", Via = "Via Verdi 2", Cap = "20121", Comune = "Milano", Provincia = "MI",
            };
            db.Soggetti.Add(s);
            await db.SaveChangesAsync();
            _cliente = s.Id;
            var aliquote = await db.AliquoteIva.IgnoreQueryFilters().Where(x => x.AziendaId == _d.AziendaA).ToListAsync();
            (_iva22, _iva10) = (aliquote.Single(x => x.Percentuale == 22).Id, aliquote.Single(x => x.Percentuale == 10).Id);
        });
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private string G(string percorso = "") => $"/api/v1/aziende/{_d.AziendaA}/gestione/fatture{percorso}";
    private string C(int commessa, string percorso) => $"/api/v1/aziende/{_d.AziendaA}/gestione/commesse/{commessa}{percorso}";
    private string Imp(string percorso = "") => $"/api/v1/aziende/{_d.AziendaA}/admin/impostazioni{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    /// <summary>Preventivo accettato con 950 € al 22% e 190 € al 10% (totale 1.368 €) e commessa aperta.</summary>
    private async Task<int> CommessaAsync(int? azienda = null, decimal sconto = 0)
    {
        var aziendaId = azienda ?? _d.AziendaA;
        var id = 0;
        await _f.SeedAsync(async db =>
        {
            var soggetto = _cliente;
            if (aziendaId != _d.AziendaA)
            {
                var altro = new Soggetto { AziendaId = aziendaId, Cognome = "Altro", StatoCliente = StatoCliente.Cliente };
                db.Soggetti.Add(altro);
                await db.SaveChangesAsync();
                soggetto = altro.Id;
            }
            var aliquote = await db.AliquoteIva.IgnoreQueryFilters().Where(x => x.AziendaId == aziendaId).ToListAsync();
            var a22 = aliquote.Single(x => x.Percentuale == 22);
            var a10 = aliquote.Single(x => x.Percentuale == 10);
            RigaPreventivo Riga(string d, decimal prezzo, AliquotaIva a, short o) => new()
            {
                Tipo = TipoRiga.Libera, Descrizione = d, Quantita = 1, PrezzoUnitario = prezzo, CostoUnitario = 0,
                AliquotaIvaId = a.Id, PercentualeIva = a.Percentuale, Importo = prezzo, Ordine = o,
            };
            var p = new Preventivo
            {
                AziendaId = aziendaId, Anno = 2027, Numero = 1, Stato = StatoPreventivo.Accettato, SoggettoId = soggetto,
                Oggetto = "Allestimento", Data = new DateOnly(2027, 1, 5), ValidoFino = new DateOnly(2027, 2, 5),
                ScontoPercento = sconto,
                Sezioni = [new SezionePreventivo { Righe = [Riga("Impianto elettrico", 950m, a22, 0), Riga("Arredi", 190m, a10, 1)] }],
            };
            db.Preventivi.Add(p);
            await db.SaveChangesAsync();
            var c = new Commessa
            {
                AziendaId = aziendaId, Anno = 2027, Numero = 1, Tipo = TipoCommessa.Allestimento, SoggettoId = soggetto,
                PreventivoId = p.Id, Titolo = "Camper Rossi", Stato = StatoCommessa.InLavorazione,
            };
            db.Commesse.Add(c);
            await db.SaveChangesAsync();
            id = c.Id;
        });
        return id;
    }

    private async Task<FatturaDto> AccontoAsync(int commessa, decimal importo = 342m)
    {
        var r = await _c.PostAsJsonAsync(C(commessa, "/fatture/acconto"), new { importo });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<FatturaDto>(r);
    }

    private async Task<FatturaDto> SaldoAsync(int commessa)
    {
        var r = await _c.PostAsJsonAsync(C(commessa, "/fatture/saldo"), new { });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<FatturaDto>(r);
    }

    private async Task<FatturaDto> EmettiAsync(int id, HttpClient? c = null, object? corpo = null)
    {
        var r = await (c ?? _c).PostAsJsonAsync(G($"/{id}/emetti"), corpo ?? new { });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return await Leggi<FatturaDto>(r);
    }

    private async Task<FatturaDto> NotaAsync(int origine, object? corpo = null)
    {
        var r = await _c.PostAsJsonAsync(G($"/{origine}/nota-credito"), corpo ?? new { });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<FatturaDto>(r);
    }

    private async Task<FatturaDto> LiberaAsync(decimal prezzo = 100m, int? aliquota = null)
    {
        var r = await _c.PostAsJsonAsync(G(), new
        {
            soggettoId = _cliente, causale = "Vendita al banco",
            righe = new[] { new { descrizione = "Accessorio", quantita = 2, prezzoUnitario = prezzo, aliquotaIvaId = aliquota ?? _iva22 } },
        });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<FatturaDto>(r);
    }

    private async Task<FatturaDto> SchedaAsync(int id) => await Leggi<FatturaDto>(await _c.GetAsync(G($"/{id}")));

    // --- Calcolo di acconto e saldo ---

    [Fact]
    public async Task Acconto_con_due_aliquote()
    {
        var f = await AccontoAsync(await CommessaAsync());

        Assert.Equal((TipoFattura.Acconto, StatoFattura.Bozza, null), (f.Tipo, f.Stato, f.Numero));
        Assert.Equal([285m, 57m], f.Righe.Select(r => r.Importo));
        Assert.Equal([62.70m, 5.70m], f.Riepilogo.Select(r => r.Iva));
        Assert.Equal((342m, 410.40m), (f.Imponibile, f.Totale));
    }

    [Fact]
    public async Task Acconto_da_una_rata()
    {
        var commessa = await CommessaAsync();
        var rata = new RataCommessa { CommessaId = commessa, Descrizione = "Alla conferma", Importo = 342m, Evento = EventoRata.Conferma };
        await _f.SeedAsync(async db => { db.RateCommessa.Add(rata); await db.SaveChangesAsync(); });

        var r = await _c.PostAsJsonAsync(C(commessa, "/fatture/acconto"), new { rataId = rata.Id });

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal(342m, (await Leggi<FatturaDto>(r)).Imponibile);
        Assert.Equal(HttpStatusCode.BadRequest, (await _c.PostAsJsonAsync(C(commessa, "/fatture/acconto"), new { rataId = 999999 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _c.PostAsJsonAsync(C(commessa, "/fatture/acconto"), new { rataId = rata.Id, importo = 10 })).StatusCode);
    }

    [Fact]
    public async Task Acconto_oltre_il_residuo_e_commessa_altrui()
    {
        var commessa = await CommessaAsync();
        var r = await _c.PostAsJsonAsync(C(commessa, "/fatture/acconto"), new { importo = 1140.01m });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Contains("1140,00", (await r.Content.ReadAsStringAsync()).Replace('.', ','));

        var altra = await CommessaAsync(_d.AziendaB);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.PostAsJsonAsync(C(altra, "/fatture/acconto"), new { importo = 100 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.PostAsJsonAsync(C(altra, "/fatture/saldo"), new { })).StatusCode);
    }

    [Fact]
    public async Task Saldo_dopo_un_acconto_scomputa_e_cita()
    {
        var commessa = await CommessaAsync();
        var acconto = await EmettiAsync((await AccontoAsync(commessa)).Id);

        var saldo = await SaldoAsync(commessa);

        Assert.Equal([665m, 133m], saldo.Riepilogo.Select(r => r.Imponibile));
        Assert.Equal(957.60m, saldo.Totale);
        Assert.Equal(1368m, acconto.Totale + saldo.Totale);
        Assert.Equal(2, saldo.Righe.Count(r => r.Tipo == TipoRigaFattura.StornoAcconto));
        Assert.All(saldo.Righe.Where(r => r.Tipo == TipoRigaFattura.StornoAcconto), r => Assert.Equal(acconto.Id, r.FatturaAccontoId));
        Assert.Equal(acconto.Id, Assert.Single(saldo.Acconti).Id);
    }

    [Fact]
    public async Task Saldo_con_sconto_finale_e_una_riga_per_aliquota()
    {
        var saldo = await SaldoAsync(await CommessaAsync(sconto: 10));

        Assert.Equal(2, saldo.Righe.Count(r => r.Tipo == TipoRigaFattura.Sconto));
        Assert.Equal([855m, 171m], saldo.Riepilogo.Select(r => r.Imponibile));
    }

    [Fact]
    public async Task Saldo_con_acconto_in_bozza_o_gia_saldata()
    {
        var commessa = await CommessaAsync();
        var bozza = await AccontoAsync(commessa);
        Assert.Equal(HttpStatusCode.Conflict, (await _c.PostAsJsonAsync(C(commessa, "/fatture/saldo"), new { })).StatusCode);
        await EmettiAsync(bozza.Id);

        await SaldoAsync(commessa);
        var secondo = await _c.PostAsJsonAsync(C(commessa, "/fatture/saldo"), new { });
        Assert.Equal(HttpStatusCode.Conflict, secondo.StatusCode);
        Assert.Contains("saldata", await secondo.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Acconto_stornato_del_tutto_non_si_scomputa()
    {
        var commessa = await CommessaAsync();
        var acconto = await EmettiAsync((await AccontoAsync(commessa)).Id);
        var nota = await NotaAsync(acconto.Id);
        await EmettiAsync(nota.Id);

        var saldo = await SaldoAsync(commessa);

        Assert.DoesNotContain(saldo.Righe, r => r.Tipo == TipoRigaFattura.StornoAcconto);
        Assert.Equal(1368m, saldo.Totale);
    }

    [Fact]
    public async Task Residuo_da_fatturare_nella_commessa()
    {
        var commessa = await CommessaAsync();
        await AccontoAsync(commessa);

        var r = await Leggi<FatturazioneCommessaDto>(await _c.GetAsync(C(commessa, "/fatturazione")));

        Assert.Equal((1140m, 1368m, 342m, 798m), (r.Imponibile, r.Totale, r.Fatturato, r.Residuo));
        Assert.True(r.PuoiFatturare);
        Assert.Single(r.Fatture);
    }

    // --- Fattura libera ---

    [Fact]
    public async Task Fattura_libera_calcola_come_un_preventivo()
    {
        var f = await LiberaAsync(prezzo: 100m);

        Assert.Equal((200m, 44m, 244m), (f.Imponibile, f.Iva, f.Totale));
        Assert.Null(f.CommessaId);
        Assert.True(f.RigheModificabili);
    }

    [Fact]
    public async Task Bozza_libera_si_modifica_con_xmin_e_si_elimina()
    {
        var f = await LiberaAsync();
        var r = await _c.PutAsJsonAsync(G($"/{f.Id}"), new
        {
            soggettoId = _cliente, causale = "Nuova", xmin = f.Xmin,
            righe = new[] { new { descrizione = "Tre accessori", quantita = 3, prezzoUnitario = 10m, aliquotaIvaId = _iva10 } },
        });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var dopo = await Leggi<FatturaDto>(r);
        Assert.Equal((30m, 33m), (dopo.Imponibile, dopo.Totale));

        var vecchio = await _c.PutAsJsonAsync(G($"/{f.Id}"), new
        {
            soggettoId = _cliente, xmin = f.Xmin, righe = new[] { new { descrizione = "x", quantita = 1, prezzoUnitario = 1m } },
        });
        Assert.Equal(HttpStatusCode.Conflict, vecchio.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync(G($"/{f.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(G($"/{f.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Le_righe_di_un_acconto_non_si_modificano()
    {
        var f = await AccontoAsync(await CommessaAsync());
        var r = await _c.PutAsJsonAsync(G($"/{f.Id}"), new
        {
            xmin = f.Xmin, righe = new[] { new { descrizione = "x", quantita = 1, prezzoUnitario = 1m } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    // --- Numerazione ed emissione ---

    [Fact]
    public async Task Numero_solo_all_emissione_e_continua_la_numerazione_di_odoo()
    {
        var admin = _d.AdminA();
        var imposta = await admin.PutAsJsonAsync(Imp("/numerazione-fatture"), new { anno = 2027, ultimoNumero = 14 });
        Assert.Equal(HttpStatusCode.OK, imposta.StatusCode);
        var bozza = await LiberaAsync();
        Assert.Null(bozza.Numero);

        var emessa = await EmettiAsync(bozza.Id);

        Assert.Equal((StatoFattura.Emessa, 15, "15/2027"), (emessa.Stato, emessa.Numero, emessa.NumeroStampato));
        var dopo = await admin.PutAsJsonAsync(Imp("/numerazione-fatture"), new { anno = 2027, ultimoNumero = 3 });
        Assert.Equal(HttpStatusCode.Conflict, dopo.StatusCode);
        var lettura = await Leggi<NumerazioneFattureDto>(await admin.GetAsync(Imp("/numerazione-fatture?anno=2027")));
        Assert.Equal((15, false), (lettura.UltimoNumero, lettura.Modificabile));
    }

    [Fact]
    public async Task Prefisso_nel_numero_stampato_e_nome_file_che_non_si_ripete()
    {
        await _f.SeedAsync(async db =>
        {
            (await db.Aziende.FirstAsync(a => a.Id == _d.AziendaA)).PrefissoFattura = "FT";
            await db.SaveChangesAsync();
        });
        var a = await EmettiAsync((await LiberaAsync()).Id);
        var b = await EmettiAsync((await LiberaAsync()).Id);

        Assert.Equal(["FT1/2027", "FT2/2027"], [a.NumeroStampato!, b.NumeroStampato!]);
        Assert.Equal(["IT01234567890_A0000.xml", "IT01234567890_A0001.xml"], [a.NomeFile!, b.NomeFile!]);
    }

    [Fact]
    public async Task Emissioni_insieme_hanno_numeri_consecutivi()
    {
        var bozze = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => LiberaAsync()));

        var emesse = await Task.WhenAll(bozze.Select(b => EmettiAsync(b.Id, _d.UfficioA())));

        Assert.Equal([1, 2, 3, 4], emesse.Select(e => e.Numero!.Value).Order());
        Assert.Equal(4, emesse.Select(e => e.NomeFile).Distinct().Count());
    }

    [Fact]
    public async Task Emissione_produce_xml_valido_pdf_e_scadenza()
    {
        var commessa = await CommessaAsync();
        var acconto = await EmettiAsync((await AccontoAsync(commessa)).Id);

        var xml = await (await _c.GetAsync(G($"/{acconto.Id}/xml"))).Content.ReadAsStringAsync();
        Assert.Empty(ValidatoreSchemaFatturaPa.Valida(xml));
        Assert.Contains("<TipoDocumento>TD02</TipoDocumento>", xml);
        Assert.Contains("<ImportoTotaleDocumento>410.40</ImportoTotaleDocumento>", xml);
        Assert.Contains("<CodiceDestinatario>0000000</CodiceDestinatario>", xml);

        var pdf = await (await _c.GetAsync(G($"/{acconto.Id}/pdf"))).Content.ReadAsByteArrayAsync();
        using var documento = PdfDocument.Open(pdf);
        var testo = string.Join(" ", documento.GetPages().SelectMany(p => p.GetWords()).Select(w => w.Text));
        Assert.Contains("priva", testo);
        Assert.Contains("410,40", testo);

        var scheda = await SchedaAsync(acconto.Id);
        var scadenza = Assert.Single(scheda.Scadenze);
        Assert.Equal((new DateOnly(2027, 4, 9), 410.40m), (scadenza.Data, scadenza.Importo));
    }

    [Fact]
    public async Task Xml_del_saldo_cita_l_acconto_ed_e_valido()
    {
        var commessa = await CommessaAsync(sconto: 10);
        await EmettiAsync((await AccontoAsync(commessa, 300m)).Id);
        var saldo = await EmettiAsync((await SaldoAsync(commessa)).Id);

        var xml = await (await _c.GetAsync(G($"/{saldo.Id}/xml"))).Content.ReadAsStringAsync();

        Assert.Empty(ValidatoreSchemaFatturaPa.Valida(xml));
        Assert.Contains("<TipoDocumento>TD01</TipoDocumento>", xml);
        Assert.Contains("<IdDocumento>1/2027</IdDocumento>", xml);
    }

    [Fact]
    public async Task Scadenze_indicate_che_non_sommano_al_totale()
    {
        var f = await LiberaAsync();
        var r = await _c.PostAsJsonAsync(G($"/{f.Id}/emetti"), new { scadenze = new[] { new { data = "2027-04-10", importo = 100m } } });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);

        var ok = await EmettiAsync(f.Id, corpo: new
        {
            scadenze = new[] { new { data = "2027-04-10", importo = 100m }, new { data = "2027-05-10", importo = 144m } },
        });
        Assert.Equal(2, (await SchedaAsync(ok.Id)).Scadenze.Count);
    }

    [Fact]
    public async Task Dati_mancanti_del_cliente_data_futura_e_data_precedente()
    {
        var senzaDati = new Soggetto { AziendaId = _d.AziendaA, Cognome = "Neri", Nome = "Anna", StatoCliente = StatoCliente.Cliente, Via = "Via X 1" };
        await _f.SeedAsync(async db => { db.Soggetti.Add(senzaDati); await db.SaveChangesAsync(); });
        var bozza = await Leggi<FatturaDto>(await _c.PostAsJsonAsync(G(), new
        {
            soggettoId = senzaDati.Id, righe = new[] { new { descrizione = "x", quantita = 1, prezzoUnitario = 10m } },
        }));
        var r = await _c.PostAsJsonAsync(G($"/{bozza.Id}/emetti"), new { });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var corpo = await r.Content.ReadAsStringAsync();
        Assert.Contains("CAP", corpo);
        Assert.Contains("codice fiscale", corpo);
        Assert.Contains("soggettoId", corpo);
        Assert.Equal(StatoFattura.Bozza, (await SchedaAsync(bozza.Id)).Stato);

        var futura = await LiberaAsync();
        Assert.True((await _c.PutAsJsonAsync(G($"/{futura.Id}"), new
        {
            soggettoId = _cliente, data = "2027-03-11", xmin = futura.Xmin,
            righe = new[] { new { descrizione = "x", quantita = 1, prezzoUnitario = 10m } },
        })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _c.PostAsJsonAsync(G($"/{futura.Id}/emetti"), new { })).StatusCode);

        await EmettiAsync((await LiberaAsync()).Id);
        var vecchia = await LiberaAsync();
        Assert.True((await _c.PutAsJsonAsync(G($"/{vecchia.Id}"), new
        {
            soggettoId = _cliente, data = "2027-03-05", xmin = vecchia.Xmin,
            righe = new[] { new { descrizione = "x", quantita = 1, prezzoUnitario = 10m } },
        })).IsSuccessStatusCode);
        var conflitto = await _c.PostAsJsonAsync(G($"/{vecchia.Id}/emetti"), new { });
        Assert.Equal(HttpStatusCode.Conflict, conflitto.StatusCode);
        Assert.Contains("10/03/2027", await conflitto.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Dati_mancanti_dell_azienda_e_pubblica_amministrazione()
    {
        var pa = new Soggetto
        {
            AziendaId = _d.AziendaA, Forma = FormaSoggetto.Ente, Denominazione = "Comune di Prova", PartitaIva = "00112233445",
            CodiceSdi = "UFABCD", StatoCliente = StatoCliente.Cliente, Via = "Piazza 1", Cap = "20100", Comune = "Milano", Provincia = "MI",
        };
        await _f.SeedAsync(async db => { db.Soggetti.Add(pa); await db.SaveChangesAsync(); });
        var bozza = await Leggi<FatturaDto>(await _c.PostAsJsonAsync(G(), new
        {
            soggettoId = pa.Id, righe = new[] { new { descrizione = "x", quantita = 1, prezzoUnitario = 10m } },
        }));
        var r = await _c.PostAsJsonAsync(G($"/{bozza.Id}/emetti"), new { });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("Fatture alla PA non gestite", await r.Content.ReadAsStringAsync());

        await _f.SeedAsync(async db =>
        {
            (await db.Aziende.FirstAsync(a => a.Id == _d.AziendaA)).PartitaIva = null;
            await db.SaveChangesAsync();
        });
        var libera = await LiberaAsync();
        var senza = await _c.PostAsJsonAsync(G($"/{libera.Id}/emetti"), new { });
        Assert.Equal(HttpStatusCode.BadRequest, senza.StatusCode);
        Assert.Contains("partita IVA", await senza.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Aliquota_con_natura_non_ammessa_blocca_l_emissione()
    {
        var generica = 0;
        await _f.SeedAsync(async db =>
        {
            var a = new AliquotaIva { AziendaId = _d.AziendaA, Codice = "N2", Descrizione = "Vecchia", Percentuale = 0, Natura = "N2", RiferimentoNormativo = "Art. 7" };
            db.AliquoteIva.Add(a);
            await db.SaveChangesAsync();
            generica = a.Id;
        });
        var bozza = await LiberaAsync(aliquota: generica);

        var r = await _c.PostAsJsonAsync(G($"/{bozza.Id}/emetti"), new { });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("00445", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Archivio_che_non_risponde_non_consuma_il_numero()
    {
        var bozza = await LiberaAsync();
        var guasta = _f.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.RemoveAll<IArchivioFile>();
            s.AddSingleton<IArchivioFile, ArchivioGuasto>();
        }));
        var client = guasta.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            AppFactory.Token("uid-" + _d.EmailUfficioA, _d.EmailUfficioA));

        var r = await client.PostAsJsonAsync(G($"/{bozza.Id}/emetti"), new { });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        var dopo = await SchedaAsync(bozza.Id);
        Assert.Equal((StatoFattura.Bozza, null), (dopo.Stato, dopo.Numero));
        Assert.Equal(1, (await EmettiAsync(bozza.Id)).Numero);
    }

    private sealed class ArchivioGuasto : IArchivioFile
    {
        public Task SalvaAsync(string chiave, Stream contenuto, string tipoContenuto, CancellationToken ct = default)
            => throw new IOException("archivio non raggiungibile");
        public Task<Stream?> LeggiAsync(string chiave, CancellationToken ct = default) => Task.FromResult<Stream?>(null);
        public Task<IReadOnlyList<FileArchiviato>> ElencaAsync(string prefisso, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<FileArchiviato>>([]);
        public Task EliminaAsync(string chiave, CancellationToken ct = default) => Task.CompletedTask;
        public Task<Uri> UrlFirmatoAsync(string chiave, TimeSpan durata, CancellationToken ct = default) => throw new IOException();
    }

    // --- Documento emesso ---

    [Fact]
    public async Task Fattura_emessa_non_si_modifica_ne_elimina_e_conserva_il_cliente()
    {
        var emessa = await EmettiAsync((await LiberaAsync()).Id);

        var put = await _c.PutAsJsonAsync(G($"/{emessa.Id}"), new { soggettoId = _cliente, xmin = emessa.Xmin });
        Assert.Equal(HttpStatusCode.Conflict, put.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _c.DeleteAsync(G($"/{emessa.Id}"))).StatusCode);

        await _f.SeedAsync(async db =>
        {
            (await db.Soggetti.IgnoreQueryFilters().FirstAsync(s => s.Id == _cliente)).Via = "Via Nuova 9";
            await db.SaveChangesAsync();
        });
        Assert.Equal("Via Verdi 2", (await SchedaAsync(emessa.Id)).Cliente.Via);
    }

    // --- Note di credito ---

    [Fact]
    public async Task Nota_di_credito_totale_cita_la_fattura_e_crea_scadenza_negativa()
    {
        var commessa = await CommessaAsync();
        var saldo = await EmettiAsync((await SaldoAsync(commessa)).Id);

        var nota = await NotaAsync(saldo.Id);
        Assert.Equal((TipoFattura.NotaCredito, saldo.Id, saldo.Totale), (nota.Tipo, nota.FatturaOrigineId, nota.Totale));

        var emessa = await EmettiAsync(nota.Id);
        Assert.Equal(2, emessa.Numero);
        var xml = await (await _c.GetAsync(G($"/{nota.Id}/xml"))).Content.ReadAsStringAsync();
        Assert.Empty(ValidatoreSchemaFatturaPa.Valida(xml));
        Assert.Contains("<TipoDocumento>TD04</TipoDocumento>", xml);
        Assert.Contains("<IdDocumento>1/2027</IdDocumento>", xml);
        Assert.Equal(-saldo.Totale, Assert.Single((await SchedaAsync(nota.Id)).Scadenze).Importo);
        Assert.Equal(nota.Id, Assert.Single((await SchedaAsync(saldo.Id)).NoteCredito).Id);
    }

    [Fact]
    public async Task Nota_di_credito_parziale_e_oltre_il_residuo()
    {
        var emessa = await EmettiAsync((await LiberaAsync(prezzo: 100m)).Id); // 200 € al 22%

        var parziale = await NotaAsync(emessa.Id, new
        {
            righe = new[] { new { descrizione = "Reso di un accessorio", quantita = 1, prezzoUnitario = 100m, aliquotaIvaId = _iva22 } },
        });
        Assert.Equal(122m, parziale.Totale);

        var oltre = await _c.PostAsJsonAsync(G($"/{emessa.Id}/nota-credito"), new
        {
            righe = new[] { new { descrizione = "Troppo", quantita = 1, prezzoUnitario = 100.01m, aliquotaIvaId = _iva22 } },
        });
        Assert.Equal(HttpStatusCode.Conflict, oltre.StatusCode);
        Assert.Contains("100,00", (await oltre.Content.ReadAsStringAsync()).Replace('.', ','));

        var totale = await _c.PostAsJsonAsync(G($"/{emessa.Id}/nota-credito"), new { });
        Assert.Equal(HttpStatusCode.Conflict, totale.StatusCode);
    }

    [Fact]
    public async Task Nota_di_credito_solo_su_una_fattura_emessa()
    {
        var bozza = await LiberaAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await _c.PostAsJsonAsync(G($"/{bozza.Id}/nota-credito"), new { })).StatusCode);
    }

    // --- Stato sul portale ---

    [Fact]
    public async Task Scarto_correzione_e_nuova_emissione_mantengono_il_numero()
    {
        var emessa = await EmettiAsync((await LiberaAsync()).Id);

        var scarto = await _c.PostAsJsonAsync(G($"/{emessa.Id}/scartata"), new { motivo = "Codice destinatario errato" });
        Assert.Equal(HttpStatusCode.OK, scarto.StatusCode);
        Assert.Equal(StatoFattura.Scartata, (await Leggi<FatturaDto>(scarto)).Stato);
        Assert.Equal("Codice destinatario errato", (await SchedaAsync(emessa.Id)).MotivoScarto);

        var correzione = await Leggi<FatturaDto>(await _c.PostAsync(G($"/{emessa.Id}/correggi"), null));
        Assert.Equal((StatoFattura.Bozza, 1), (correzione.Stato, correzione.Numero));
        Assert.Equal(HttpStatusCode.Conflict, (await _c.DeleteAsync(G($"/{emessa.Id}"))).StatusCode);

        var nuova = await EmettiAsync(emessa.Id);
        Assert.Equal((1, emessa.Data), (nuova.Numero, nuova.Data));
        Assert.NotEqual(emessa.NomeFile, nuova.NomeFile);
        Assert.Single((await SchedaAsync(emessa.Id)).Scadenze);
    }

    [Fact]
    public async Task Fattura_caricata_non_si_corregge()
    {
        var emessa = await EmettiAsync((await LiberaAsync()).Id);
        var caricata = await Leggi<FatturaDto>(await _c.PostAsJsonAsync(G($"/{emessa.Id}/caricata"), new { }));
        Assert.Equal((StatoFattura.Caricata, new DateOnly(2027, 3, 10)), (caricata.Stato, caricata.CaricataIl!.Value));

        var r = await _c.PostAsync(G($"/{emessa.Id}/correggi"), null);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Contains("nota di credito", await r.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await _c.PostAsJsonAsync(G($"/{emessa.Id}/scartata"), new { motivo = "x" })).StatusCode);
    }

    [Fact]
    public async Task Fatture_da_caricare_con_avviso_dopo_otto_giorni()
    {
        var emessa = await EmettiAsync((await LiberaAsync()).Id);
        var prima = await Leggi<List<DaCaricareDto>>(await _c.GetAsync(G("/da-caricare")));
        Assert.False(Assert.Single(prima).InRitardo);

        _orologio.Advance(TimeSpan.FromDays(8));
        var dopo = await Leggi<List<DaCaricareDto>>(await _c.GetAsync(G("/da-caricare")));
        Assert.Equal((emessa.Id, 8, true), (dopo[0].Id, dopo[0].Giorni, dopo[0].InRitardo));

        await _c.PostAsJsonAsync(G($"/{emessa.Id}/caricata"), new { });
        Assert.Empty(await Leggi<List<DaCaricareDto>>(await _c.GetAsync(G("/da-caricare"))));
    }

    // --- Elenco ed esportazione ---

    [Fact]
    public async Task Elenco_con_filtri_e_totali_al_netto_delle_note_di_credito()
    {
        var a = await EmettiAsync((await LiberaAsync(100m)).Id);
        await EmettiAsync((await LiberaAsync(50m)).Id);
        await EmettiAsync((await NotaAsync(a.Id)).Id);
        await LiberaAsync();

        var tutte = await Leggi<FattureElencoRisposta>(await _c.GetAsync(G("")));
        Assert.Equal(4, tutte.Totale);
        var emesse = await Leggi<FattureElencoRisposta>(await _c.GetAsync(G("?stato=Emessa")));
        Assert.Equal(3, emesse.Totale);
        Assert.Equal((100m, 122m), (emesse.Totali.Imponibile, emesse.Totali.Totale)); // 200 + 100 - 200
        var cerca = await Leggi<FattureElencoRisposta>(await _c.GetAsync(G("?q=Riva&tipo=NotaCredito")));
        Assert.Equal(1, cerca.Totale);
        Assert.Equal(HttpStatusCode.BadRequest, (await _c.GetAsync(G("?stato=Boh"))).StatusCode);
    }

    [Fact]
    public async Task Esportazione_del_mese_con_xml_pdf_e_registro()
    {
        var a = await EmettiAsync((await LiberaAsync()).Id);
        var nota = await EmettiAsync((await NotaAsync(a.Id)).Id);

        var r = await _c.GetAsync(G("/esporta?anno=2027&mese=3"));

        Assert.Equal("application/zip", r.Content.Headers.ContentType!.MediaType);
        using var zip = new ZipArchive(await r.Content.ReadAsStreamAsync());
        var nomi = zip.Entries.Select(e => e.FullName).ToList();
        Assert.Contains($"xml/{a.NomeFile}", nomi);
        Assert.Contains($"xml/{nota.NomeFile}", nomi);
        Assert.Equal(2, nomi.Count(n => n.StartsWith("pdf/")));
        Assert.Contains("registro-2027-03.xlsx", nomi);
        var vuoto = await _c.GetAsync(G("/esporta?anno=2027&mese=2"));
        using var zipVuoto = new ZipArchive(await vuoto.Content.ReadAsStreamAsync());
        Assert.Single(zipVuoto.Entries);
        Assert.Equal(HttpStatusCode.BadRequest, (await _c.GetAsync(G("/esporta?anno=2027&mese=13"))).StatusCode);
    }

    // --- Permessi e isolamento ---

    [Fact]
    public async Task Operatore_non_accede_alle_fatture()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().GetAsync(G(""))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().GetAsync(C(1, "/fatturazione"))).StatusCode);
    }

    [Fact]
    public async Task Fattura_di_un_altra_azienda_non_si_vede()
    {
        var emessa = await EmettiAsync((await LiberaAsync()).Id);
        var b = _d.AdminB();
        var url = $"/api/v1/aziende/{_d.AziendaB}/gestione/fatture/{emessa.Id}";

        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.PostAsJsonAsync(url + "/nota-credito", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(url + "/xml")).StatusCode);
        // L'amministratore dell'altra azienda non entra nell'azienda A.
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(G($"/{emessa.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Impostazioni_fiscali_solo_dall_amministratore()
    {
        var ufficio = await _c.PutAsJsonAsync(Imp(), new { ragioneSociale = "X" });
        Assert.Equal(HttpStatusCode.Forbidden, ufficio.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _c.PutAsJsonAsync(Imp("/numerazione-fatture"), new { anno = 2027, ultimoNumero = 3 })).StatusCode);

        var admin = _d.AdminA();
        var lungo = await admin.PutAsJsonAsync(Imp(), new { ragioneSociale = "X", prefissoFattura = "TROPPOLUNGO" });
        Assert.Equal(HttpStatusCode.BadRequest, lungo.StatusCode);
        var ok = await admin.PutAsJsonAsync(Imp(), new
        {
            ragioneSociale = "Rossi Srl", regimeFiscale = "RF01", reaUfficio = "mi", reaNumero = "123456", capitaleSociale = 10000,
            socioUnico = true, prefissoFattura = "FT", giorniPagamento = 60,
        });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var dto = await Leggi<ImpostazioniDto>(ok);
        Assert.Equal(("MI", "FT", (short)60), (dto.ReaUfficio, dto.PrefissoFattura, dto.GiorniPagamento!.Value));
    }
}
