using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using UglyToad.PdfPig;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

public class EsplosoreBudgetTests
{
    private static ArticoloEsplosione Mat(int id, string nome, decimal? costo, TipoArticolo tipo = TipoArticolo.Materiale,
        DistintaEsplosione? distinta = null) => new(id, nome, tipo == TipoArticolo.Servizio ? "h" : "pz", tipo, costo, distinta);

    private static RigaDaEsplodere Assieme(int articolo, int distinta, decimal quantita = 1)
        => new(TipoRiga.Articolo, articolo, distinta, null, "Assieme", "pz", quantita, 0m);

    [Fact]
    public void Assieme_con_scarto_e_fase()
    {
        var distinta = new DistintaEsplosione(
            [new(1, 1, 0), new(2, 10, 10)], [new(7, "Impianto elettrico", 180, 30m)]);
        var articoli = new Dictionary<int, ArticoloEsplosione>
        {
            [1] = Mat(1, "Batteria", 100m), [2] = Mat(2, "Cavo", 2m), [9] = Mat(9, "Kit", 0m, TipoArticolo.Assieme),
        };

        var r = EsplosoreBudget.Esplodi([Assieme(9, 50)], new Dictionary<int, DistintaEsplosione> { [50] = distinta }, articoli);

        Assert.Equal([1m, 11m], r.Voci.Where(v => v.Tipo == TipoVoceBudget.Materiale).Select(v => v.Quantita));
        var lavoro = Assert.Single(r.Voci, v => v.Tipo == TipoVoceBudget.Manodopera);
        Assert.Equal((180, 90m), (lavoro.Minuti, lavoro.Costo));
        Assert.Equal([new FaseEsplosa(7, "Impianto elettrico", 180)], r.Fasi);
        Assert.False(r.Parziale);
    }

    [Fact]
    public void Sottodistinta_si_moltiplica_per_quantita_e_scarto()
    {
        var sotto = new DistintaEsplosione([new(1, 2, 0)], [new(7, "Posa", 60, 30m)]);
        var distinta = new DistintaEsplosione([new(3, 2, 50)], []);
        var articoli = new Dictionary<int, ArticoloEsplosione>
        {
            [1] = Mat(1, "Vite", 0.5m), [3] = Mat(3, "Modulo", null, TipoArticolo.Assieme, sotto),
            [9] = Mat(9, "Kit", null, TipoArticolo.Assieme),
        };

        var r = EsplosoreBudget.Esplodi([Assieme(9, 50, 2)], new Dictionary<int, DistintaEsplosione> { [50] = distinta }, articoli);

        // 2 kit × 2 moduli × 1,5 di scarto = 6 sottodistinte: 12 viti e 6 ore di posa.
        Assert.Equal(12m, r.Voci.Single(v => v.Tipo == TipoVoceBudget.Materiale).Quantita);
        Assert.Equal(360, r.Voci.Single(v => v.Tipo == TipoVoceBudget.Manodopera).Minuti);
    }

    [Fact]
    public void Manodopera_in_ore_servizi_e_costo_mancante()
    {
        var articoli = new Dictionary<int, ArticoloEsplosione>
        {
            [1] = Mat(1, "Pannello", null), [2] = Mat(2, "Trasporto", 15m, TipoArticolo.Servizio),
        };
        RigaDaEsplodere[] righe =
        [
            new(TipoRiga.Articolo, 1, null, null, "Pannello", "pz", 2, null),
            new(TipoRiga.Articolo, 2, null, null, "Trasporto", "h", 1, 15m),
            new(TipoRiga.Manodopera, null, null, 4, "Montaggio", "h", 1.5m, 30m),
            new(TipoRiga.Libera, null, null, null, "Varie", null, 1, 10m),
            new(TipoRiga.Nota, null, null, null, "Nota", null, 0, null),
        ];

        var r = EsplosoreBudget.Esplodi(righe, new Dictionary<int, DistintaEsplosione>(), articoli);

        Assert.Equal([TipoVoceBudget.Materiale, TipoVoceBudget.Altro, TipoVoceBudget.Manodopera, TipoVoceBudget.Altro],
            r.Voci.Select(v => v.Tipo));
        Assert.Equal((90, 45m), (r.Voci[2].Minuti, r.Voci[2].Costo));
        Assert.Null(r.Voci[0].Costo);
        Assert.True(r.Parziale);
    }

    [Fact]
    public void Quantita_negative_tolgono()
    {
        RigaDaEsplodere[] righe = [new(TipoRiga.Manodopera, null, null, 4, "Montaggio", "h", -1m, 30m)];

        var r = EsplosoreBudget.Esplodi(righe, new Dictionary<int, DistintaEsplosione>(), new Dictionary<int, ArticoloEsplosione>());

        Assert.Equal((-60, -30m), (r.Voci[0].Minuti, r.Voci[0].Costo));
    }

    [Fact]
    public void Matrice_delle_transizioni()
    {
        var ammesse = new[]
        {
            (StatoCommessa.DaIniziare, StatoCommessa.InLavorazione), (StatoCommessa.DaIniziare, StatoCommessa.Annullata),
            (StatoCommessa.InLavorazione, StatoCommessa.Sospesa), (StatoCommessa.InLavorazione, StatoCommessa.Completata),
            (StatoCommessa.InLavorazione, StatoCommessa.Annullata), (StatoCommessa.Sospesa, StatoCommessa.InLavorazione),
            (StatoCommessa.Sospesa, StatoCommessa.Annullata), (StatoCommessa.Completata, StatoCommessa.InLavorazione),
            (StatoCommessa.Completata, StatoCommessa.Consegnata), (StatoCommessa.Completata, StatoCommessa.Annullata),
            (StatoCommessa.Consegnata, StatoCommessa.InLavorazione),
        };
        foreach (var da in Enum.GetValues<StatoCommessa>())
            foreach (var a in Enum.GetValues<StatoCommessa>())
                Assert.Equal(ammesse.Contains((da, a)), CommesseEndpoints.TransizioneAmmessa(da, a));
    }
}

public class FotoMetadatiTests
{
    private static byte[] JpegConGps() =>
    [
        0xFF, 0xD8, 0xFF, 0xE1, 0x00, 0x0E, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0, (byte)'G', (byte)'P', (byte)'S',
        (byte)'1', (byte)'2', (byte)'3', 0xFF, 0xDA, 0x00, 0x02, 0x00, 0xFF, 0xD9,
    ];

    [Fact]
    public void Jpeg_senza_exif()
    {
        var pulito = ImmaginiFoto.SenzaMetadati(JpegConGps(), ImmaginiFoto.Formato.Jpeg)!;

        Assert.DoesNotContain("GPS123", Encoding.ASCII.GetString(pulito));
        Assert.Equal(ImmaginiFoto.Formato.Jpeg, ImmaginiFoto.Riconosci(pulito));
    }

    [Fact]
    public void Webp_senza_exif()
    {
        static byte[] Blocco(string id, byte[] dati) =>
            [.. Encoding.ASCII.GetBytes(id), .. BitConverter.GetBytes(dati.Length), .. dati, .. (dati.Length % 2 == 1 ? new byte[] { 0 } : [])];
        byte[] vp8x = [0x08, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        byte[] corpo = [.. "WEBP"u8.ToArray(), .. Blocco("VP8X", vp8x), .. Blocco("EXIF", "GPS123"u8.ToArray()), .. Blocco("VP8 ", [1, 2, 3, 4])];
        byte[] webp = [.. "RIFF"u8.ToArray(), .. BitConverter.GetBytes(corpo.Length), .. corpo];

        var pulito = ImmaginiFoto.SenzaMetadati(webp, ImmaginiFoto.Formato.Webp)!;

        Assert.DoesNotContain("GPS123", Encoding.ASCII.GetString(pulito));
        Assert.Equal(pulito.Length - 8, BitConverter.ToInt32(pulito, 4));
        Assert.Equal(0, pulito[20] & 0x08);
    }

    [Fact]
    public void Un_pdf_non_e_una_foto()
        => Assert.Equal(ImmaginiFoto.Formato.Sconosciuto, ImmaginiFoto.Riconosci("%PDF-1.7 e altro testo"u8));
}

[Collection("pg")]
public class CommesseTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _c = null!;
    private int _cliente;
    private int _veicolo;
    private int _batteria;
    private int _cavo;
    private int _assieme;
    private int _lavorazione;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _c = _d.UfficioA();
        _cliente = await SoggettoAsync(_d.AziendaA, "Rossi");
        _veicolo = await VeicoloAsync(_d.AziendaA, _cliente, "AB123CD");
        await PreparaCatalogoAsync();
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string Gestione(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/gestione/{percorso}";
    private string G(string percorso = "") => Gestione(_d.AziendaA, "commesse" + percorso);
    private string P(string percorso = "") => Gestione(_d.AziendaA, "preventivi" + percorso);
    private string O(string percorso = "") => $"/api/v1/aziende/{_d.AziendaA}/commesse{percorso}";
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private async Task<int> SoggettoAsync(int azienda, string cognome)
    {
        var s = new Soggetto { AziendaId = azienda, Cognome = cognome, StatoCliente = StatoCliente.Cliente };
        await _f.SeedAsync(async db => { db.Soggetti.Add(s); await db.SaveChangesAsync(); });
        return s.Id;
    }

    private async Task<int> VeicoloAsync(int azienda, int proprietario, string targa)
    {
        var v = new Veicolo { AziendaId = azienda, Targa = targa, Marca = "Fiat", Modello = "Ducato", ProprietarioId = proprietario };
        await _f.SeedAsync(async db => { db.Veicoli.Add(v); await db.SaveChangesAsync(); });
        return v.Id;
    }

    /// <summary>Batteria (100 €), cavo (2 €/m) e un assieme con una distinta attiva: batteria, 10 m di cavo con scarto 10%
    /// e 180 minuti di impianto elettrico.</summary>
    private async Task PreparaCatalogoAsync()
    {
        var unita = await _f.UnitaIdAsync(_d.AziendaA, "pz");
        await _f.SeedAsync(async db =>
        {
            var aliquota = await db.AliquoteIva.IgnoreQueryFilters().FirstAsync(x => x.AziendaId == _d.AziendaA && x.Predefinita);
            Articolo Nuovo(string codice, decimal prezzo, decimal? costo, TipoArticolo tipo = TipoArticolo.Materiale) => new()
            {
                AziendaId = _d.AziendaA, Codice = codice, Descrizione = "Articolo " + codice, Tipo = tipo,
                UnitaMisuraId = unita, PrezzoListino = prezzo, Costo = costo, AliquotaIvaId = aliquota.Id,
            };
            var batteria = Nuovo("BAT", 150, 100);
            var cavo = Nuovo("CAV", 3, 2);
            var assieme = Nuovo("KIT", 0, null, TipoArticolo.Assieme);
            db.Articoli.AddRange(batteria, cavo, assieme);
            // "Impianto elettrico" è tra le lavorazioni iniziali di ogni azienda.
            var lavorazione = await db.TipiLavorazione.IgnoreQueryFilters()
                .FirstAsync(x => x.AziendaId == _d.AziendaA && x.Nome == "Impianto elettrico");
            lavorazione.TariffaOraria = 50;
            lavorazione.CostoOrarioStandard = 30;
            await db.SaveChangesAsync();
            db.DistinteBase.Add(new DistintaBase
            {
                AziendaId = _d.AziendaA, ArticoloId = assieme.Id, Versione = 1, Stato = StatoDistinta.Attiva,
                AttivataIl = DateTimeOffset.UtcNow,
                Righe =
                [
                    new RigaDistinta { ArticoloId = batteria.Id, Quantita = 1, Ordine = 0 },
                    new RigaDistinta { ArticoloId = cavo.Id, Quantita = 10, ScartoPercento = 10, Ordine = 1 },
                ],
                Fasi = [new FaseDistinta { TipoLavorazioneId = lavorazione.Id, Minuti = 180, Ordine = 0 }],
            });
            await db.SaveChangesAsync();
            (_batteria, _cavo, _assieme, _lavorazione) = (batteria.Id, cavo.Id, assieme.Id, lavorazione.Id);
        });
    }

    private object Documento(object[] sezioni, string oggetto = "Allestimento camper", bool rapido = false, uint xmin = 0,
        int? veicolo = null) => new
        {
            soggettoId = _cliente, veicoloId = veicolo ?? _veicolo, oggetto, rapido, sezioni, xmin,
        };

    private static object Sezione(params object[] righe) => new { righe };

    private static object Libera(decimal prezzo, string descrizione = "Lavoro", decimal quantita = 1, decimal? costo = 0m)
        => new { tipo = "Libera", descrizione, quantita, prezzoUnitario = prezzo, costoUnitario = costo };

    private async Task<PreventivoDto> CreaPreventivoAsync(object documento)
    {
        var r = await _c.PostAsJsonAsync(P(), documento);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<PreventivoDto>(r);
    }

    private async Task<PreventivoDto> AccettaPreventivoAsync(int id)
    {
        var invia = await _c.PostAsJsonAsync(P($"/{id}/invia"), new { });
        Assert.True(invia.IsSuccessStatusCode, await invia.Content.ReadAsStringAsync());
        var r = await _c.PostAsJsonAsync(P($"/{id}/accetta"), new { });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return await Leggi<PreventivoDto>(r);
    }

    /// <summary>Preventivo da 1.140 € con l'assieme (batteria, cavo, 180 minuti) e un'aggiunta libera da 0 €.</summary>
    private async Task<PreventivoDto> PreventivoAccettatoAsync(int? veicolo = null)
    {
        var p = await CreaPreventivoAsync(Documento(
            [Sezione(new { tipo = "Articolo", articoloId = _assieme, quantita = 1, prezzoUnitario = 1140m })],
            veicolo: veicolo));
        return await AccettaPreventivoAsync(p.Id);
    }

    private async Task<CommessaDto> ApriAsync(int? preventivo = null, string tipo = "Allestimento")
    {
        var pid = preventivo ?? (await PreventivoAccettatoAsync()).Id;
        var r = await _c.PostAsJsonAsync(G(), new { tipo, preventivoId = pid });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return await Leggi<CommessaDto>(r);
    }

    private async Task<CommessaDto> SchedaAsync(int id, HttpClient? c = null)
        => await Leggi<CommessaDto>(await (c ?? _c).GetAsync(G($"/{id}")));

    private async Task<HttpResponseMessage> CambiaStatoAsync(int id, string stato, string? motivo = null, bool confermaFasi = false,
        HttpClient? c = null)
        => await (c ?? _c).PostAsJsonAsync(G($"/{id}/stato"), new { stato, motivo, confermaFasi });

    private async Task<CommessaDto> StatoOkAsync(int id, string stato, bool confermaFasi = false, HttpClient? c = null)
    {
        var r = await CambiaStatoAsync(id, stato, confermaFasi: confermaFasi, c: c);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return await Leggi<CommessaDto>(r);
    }

    // --- Apertura ---

    [Fact]
    public async Task Da_preventivo_accettato_budget_e_fasi()
    {
        var c = await ApriAsync();

        Assert.Equal((TipoCommessa.Allestimento, StatoCommessa.DaIniziare, _cliente, _veicolo),
            (c.Tipo, c.Stato, c.SoggettoId, c.VeicoloId));
        Assert.Equal(1, c.Numero);
        Assert.Equal(1140m, c.RicavoPrevisto);
        Assert.Equal([1m, 11m], c.Voci.Where(v => v.Tipo == TipoVoceBudget.Materiale).Select(v => v.Quantita));
        Assert.Equal(180, c.Voci.Single(v => v.Tipo == TipoVoceBudget.Manodopera).Minuti);
        var fase = Assert.Single(c.Fasi);
        Assert.Equal(("Impianto elettrico", 180, StatoFase.DaFare), (fase.Descrizione, fase.MinutiPrevisti, fase.Stato));
        Assert.Equal(100m + 11 * 2m + 90m, c.CostoBudget);
        Assert.False(c.CostoParziale);
    }

    [Fact]
    public async Task Preventivo_non_accettato_gia_usato_o_non_valido()
    {
        var bozza = await CreaPreventivoAsync(Documento([Sezione(Libera(100))]));
        var rBozza = await _c.PostAsJsonAsync(G(), new { tipo = "Allestimento", preventivoId = bozza.Id });
        Assert.Equal(HttpStatusCode.Conflict, rBozza.StatusCode);

        var accettato = await PreventivoAccettatoAsync();
        var prima = await ApriAsync(accettato.Id);
        var seconda = await _c.PostAsJsonAsync(G(), new { tipo = "Allestimento", preventivoId = accettato.Id });
        Assert.Equal(HttpStatusCode.Conflict, seconda.StatusCode);
        Assert.Contains($"{prima.Numero}/{prima.Anno}", await seconda.Content.ReadAsStringAsync());

        var senza = await _c.PostAsJsonAsync(G(), new { tipo = "Allestimento" });
        Assert.Equal(HttpStatusCode.BadRequest, senza.StatusCode);
        var altraAzienda = await _c.PostAsJsonAsync(G(), new { tipo = "Allestimento", preventivoId = 999999 });
        Assert.Equal(HttpStatusCode.BadRequest, altraAzienda.StatusCode);
        var clienteAltrui = await _c.PostAsJsonAsync(G(), new
        {
            tipo = "Intervento", soggettoId = await SoggettoAsync(_d.AziendaB, "Verdi"), titolo = "Pompa",
        });
        Assert.Equal(HttpStatusCode.BadRequest, clienteAltrui.StatusCode);
    }

    [Fact]
    public async Task Dopo_l_annullamento_il_preventivo_apre_una_nuova_commessa()
    {
        var accettato = await PreventivoAccettatoAsync();
        var prima = await ApriAsync(accettato.Id);
        var r = await CambiaStatoAsync(prima.Id, "Annullata", "Il cliente ha rinunciato");
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());

        var seconda = await ApriAsync(accettato.Id);

        Assert.Equal(prima.Numero + 1, seconda.Numero);
    }

    [Fact]
    public async Task Intervento_senza_preventivo()
    {
        var r = await _c.PostAsJsonAsync(G(), new
        {
            tipo = "Intervento", soggettoId = _cliente, veicoloId = _veicolo, titolo = "Sostituzione pompa acqua",
        });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var c = await Leggi<CommessaDto>(r);

        Assert.Equal((TipoCommessa.Intervento, StatoCommessa.DaIniziare, 0), (c.Tipo, c.Stato, c.Voci.Count));
        var fase = Assert.Single(c.Fasi);
        Assert.Equal(("Manutenzione", 0), (fase.Descrizione, fase.MinutiPrevisti));
    }

    [Fact]
    public async Task Da_preventivo_rapido_il_budget_viene_dal_preventivo()
    {
        var p = await CreaPreventivoAsync(Documento([Sezione(Libera(80, "Sostituzione pompa", costo: 50m))],
            rapido: true));
        await _c.PostAsJsonAsync(P($"/{p.Id}/accetta"), new { });

        var c = await ApriAsync(p.Id, "Intervento");

        Assert.Equal((TipoCommessa.Intervento, 80m, 50m), (c.Tipo, c.RicavoPrevisto, c.CostoBudget));
    }

    [Fact]
    public async Task Costo_mancante_rende_il_budget_parziale()
    {
        var p = await CreaPreventivoAsync(Documento([Sezione(Libera(100, "Pannello", costo: null))]));
        await AccettaPreventivoAsync(p.Id);

        var c = await ApriAsync(p.Id);

        Assert.True(c.CostoParziale);
        Assert.Single(c.VociSenzaCosto);
    }

    [Fact]
    public async Task Il_budget_e_congelato_le_fasi_si_modificano()
    {
        var c = await ApriAsync();
        await _f.SeedAsync(async db => await db.Articoli.IgnoreQueryFilters().Where(a => a.Id == _batteria)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Costo, 999m)));

        var r = await _c.PutAsJsonAsync(G($"/{c.Id}/fasi"), new
        {
            fasi = new[] { new { id = c.Fasi[0].Id, descrizione = "Impianto elettrico", minutiPrevisti = 240 } },
        });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());

        var dopo = await Leggi<CommessaDto>(r);
        Assert.Equal(240, dopo.Fasi[0].MinutiPrevisti);
        Assert.Equal(180, dopo.Voci.Single(v => v.Tipo == TipoVoceBudget.Manodopera).Minuti);
        Assert.Equal(c.CostoBudget, dopo.CostoBudget);
        Assert.Equal(100m, dopo.Voci.Single(v => v.ArticoloId == _batteria).CostoUnitario);
    }

    // --- Stati ---

    [Fact]
    public async Task Transizioni_e_regole_di_stato()
    {
        var senzaVeicolo = await _c.PostAsJsonAsync(G(), new { tipo = "Intervento", soggettoId = _cliente, titolo = "Controllo" });
        var c = await Leggi<CommessaDto>(senzaVeicolo);

        var inizio = await CambiaStatoAsync(c.Id, "InLavorazione");
        Assert.Equal(HttpStatusCode.BadRequest, inizio.StatusCode);
        Assert.Contains("veicoloId", await inizio.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await CambiaStatoAsync(c.Id, "Consegnata")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CambiaStatoAsync(c.Id, "Annullata")).StatusCode);
    }

    [Fact]
    public async Task Completamento_con_fasi_aperte_chiede_conferma_e_riapertura_solo_amministratore()
    {
        var c = await ApriAsync();
        await StatoOkAsync(c.Id, "InLavorazione");

        var senza = await CambiaStatoAsync(c.Id, "Completata");
        Assert.Equal(HttpStatusCode.Conflict, senza.StatusCode);
        Assert.Contains("Impianto elettrico", await senza.Content.ReadAsStringAsync());

        await StatoOkAsync(c.Id, "Completata", confermaFasi: true);
        var consegnata = await StatoOkAsync(c.Id, "Consegnata");
        Assert.NotNull(consegnata.ConsegnatoIl);

        Assert.Equal(HttpStatusCode.Forbidden, (await CambiaStatoAsync(c.Id, "InLavorazione")).StatusCode);
        var riaperta = await StatoOkAsync(c.Id, "InLavorazione", c: _d.AdminA());
        Assert.Null(riaperta.ConsegnatoIl);
    }

    // --- Varianti ---

    private async Task<PreventivoDto> VarianteAsync(int commessa, object[] sezioni)
    {
        var r = await _c.PostAsJsonAsync(G($"/{commessa}/varianti"), new { });
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        var v = await Leggi<PreventivoDto>(r);
        Assert.Equal(commessa, v.CommessaId);
        var put = await _c.PutAsJsonAsync(P($"/{v.Id}"), Documento(sezioni, oggetto: v.Oggetto, xmin: v.Xmin));
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync());
        return await Leggi<PreventivoDto>(put);
    }

    [Fact]
    public async Task Variante_accettata_aggiunge_ricavo_e_fasi()
    {
        var c = await ApriAsync();
        var v = await VarianteAsync(c.Id, [Sezione(new { tipo = "Manodopera", tipoLavorazioneId = _lavorazione, quantita = 2, prezzoUnitario = 150m, costoUnitario = 30m })]);
        Assert.Equal(300m, v.Imponibile);

        Assert.Equal(1140m, (await SchedaAsync(c.Id)).RicavoPrevisto);
        await AccettaPreventivoAsync(v.Id);

        var dopo = await SchedaAsync(c.Id);
        Assert.Equal(1440m, dopo.RicavoPrevisto);
        Assert.Equal(300, dopo.Fasi.Single().MinutiPrevisti);
        Assert.Equal(c.CostoPreventivato + 60m, dopo.CostoPreventivato);
        Assert.Equal(300 - 180 + 180, dopo.Voci.Where(x => x.Tipo == TipoVoceBudget.Manodopera).Sum(x => x.Minuti));
        Assert.Single(dopo.Varianti);
    }

    [Fact]
    public async Task Variante_con_voce_tolta_riduce_budget_e_ricavo()
    {
        var c = await ApriAsync();
        var v = await VarianteAsync(c.Id, [Sezione(Libera(100, "Pannello tolto", quantita: -1, costo: 40m))]);
        Assert.Equal(-100m, v.Imponibile);

        await AccettaPreventivoAsync(v.Id);

        var dopo = await SchedaAsync(c.Id);
        Assert.Equal((1040m, c.CostoPreventivato - 40m), (dopo.RicavoPrevisto, dopo.CostoPreventivato));
        Assert.Contains(dopo.Voci, x => x.Quantita == -1m);
    }

    [Fact]
    public async Task Variante_non_accettata_non_cambia_nulla_e_commessa_consegnata_rifiuta()
    {
        var c = await ApriAsync();
        var v = await VarianteAsync(c.Id, [Sezione(Libera(300))]);
        await _c.PostAsJsonAsync(P($"/{v.Id}/invia"), new { });
        var inviata = await SchedaAsync(c.Id);
        Assert.Equal((c.RicavoPrevisto, c.Voci.Count), (inviata.RicavoPrevisto, inviata.Voci.Count));

        await StatoOkAsync(c.Id, "InLavorazione");
        await StatoOkAsync(c.Id, "Completata", confermaFasi: true);
        await StatoOkAsync(c.Id, "Consegnata");

        var accetta = await _c.PostAsJsonAsync(P($"/{v.Id}/accetta"), new { });
        Assert.Equal(HttpStatusCode.Conflict, accetta.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _c.PostAsJsonAsync(G($"/{c.Id}/varianti"), new { })).StatusCode);
    }

    [Fact]
    public async Task Quantita_negativa_solo_nelle_varianti_e_cliente_fisso()
    {
        var r = await _c.PostAsJsonAsync(P(), Documento([Sezione(Libera(100, quantita: -1))]));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);

        var c = await ApriAsync();
        var altro = await SoggettoAsync(_d.AziendaA, "Bianchi");
        var variante = await Leggi<PreventivoDto>(await _c.PostAsJsonAsync(G($"/{c.Id}/varianti"), new { }));
        var put = await _c.PutAsJsonAsync(P($"/{variante.Id}"), new
        {
            soggettoId = altro, oggetto = "Variante", sezioni = new[] { Sezione(Libera(10)) }, xmin = variante.Xmin,
        });
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync());
        var salvata = await Leggi<PreventivoDto>(put);
        Assert.Equal((_cliente, _veicolo), (salvata.SoggettoId, salvata.VeicoloId));
    }

    [Fact]
    public async Task Variante_dell_operatore_o_di_un_altra_azienda()
    {
        var c = await ApriAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().PostAsJsonAsync(G($"/{c.Id}/varianti"), new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _d.AdminB().PostAsJsonAsync(Gestione(_d.AziendaB, $"commesse/{c.Id}/varianti"), new { })).StatusCode);
    }

    // --- Acconti e conferma ---

    [Fact]
    public async Task Acconto_in_percentuale_saldo_e_limite()
    {
        var c = await ApriAsync();

        var ok = await _c.PutAsJsonAsync(G($"/{c.Id}/acconti"), new
        {
            acconti = new[] { new { descrizione = "Alla conferma", evento = "Conferma", percentuale = 30m } },
        });
        Assert.True(ok.IsSuccessStatusCode, await ok.Content.ReadAsStringAsync());
        var scheda = await Leggi<CommessaDto>(ok);
        Assert.Equal((342m, 798m), (scheda.Acconti.Single().Importo, scheda.Saldo));

        var troppo = await _c.PutAsJsonAsync(G($"/{c.Id}/acconti"), new
        {
            acconti = new[] { new { descrizione = "Tutto", evento = "Arrivo", importo = 1140.01m } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, troppo.StatusCode);
    }

    [Fact]
    public async Task Saldo_dopo_acconti_e_varianti()
    {
        var c = await ApriAsync();
        await _c.PutAsJsonAsync(G($"/{c.Id}/acconti"), new
        {
            acconti = new object[]
            {
                new { descrizione = "Alla conferma", evento = "Conferma", percentuale = 30m },
                new { descrizione = "Al ritiro", evento = "Data", importo = 100m, dataPrevista = "2027-06-30" },
            },
        });
        var v = await VarianteAsync(c.Id, [Sezione(Libera(300))]);
        await AccettaPreventivoAsync(v.Id);

        var dopo = await SchedaAsync(c.Id);

        // Il 30% si ricalcola sul nuovo ricavo (432,00 €), l'importo fisso resta.
        Assert.Equal([432m, 100m], dopo.Acconti.Select(a => a.Importo));
        Assert.Equal(1440m - 532m, dopo.Saldo);
    }

    [Fact]
    public async Task Il_proposto_ripete_gli_acconti_dell_ultimo_allestimento()
    {
        var prima = await ApriAsync();
        await _c.PutAsJsonAsync(G($"/{prima.Id}/acconti"), new
        {
            acconti = new[] { new { descrizione = "Alla conferma", evento = "Conferma", percentuale = 40m } },
        });

        var seconda = await ApriAsync();

        Assert.Equal((40m, 456m), (seconda.Acconti.Single().Percentuale, seconda.Acconti.Single().Importo));
    }

    [Fact]
    public async Task Conferma_d_ordine_senza_costi_ne_margine()
    {
        var c = await ApriAsync();
        await _c.PutAsJsonAsync(G($"/{c.Id}/acconti"), new
        {
            acconti = new[] { new { descrizione = "Alla conferma", evento = "Conferma", percentuale = 30m } },
        });

        var genera = await _c.PostAsJsonAsync(G($"/{c.Id}/conferma-ordine"), new { });
        Assert.True(genera.IsSuccessStatusCode, await genera.Content.ReadAsStringAsync());
        Assert.True((await Leggi<CommessaDto>(genera)).ConfermaArchiviata);

        var pdf = await _c.GetAsync(G($"/{c.Id}/conferma-ordine"));
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        using var documento = PdfDocument.Open(await pdf.Content.ReadAsByteArrayAsync());
        var testo = string.Join(" ", documento.GetPages().SelectMany(p => p.GetWords()).Select(w => w.Text));
        Assert.Contains("Conferma", testo);
        Assert.Contains("1.140,00", testo);
        Assert.Contains("342,00", testo);
        Assert.Contains("798,00", testo);
        Assert.DoesNotContain("Costo", testo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Margine", testo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Pdf_della_variante_indica_la_commessa()
    {
        var c = await ApriAsync();
        var v = await VarianteAsync(c.Id, [Sezione(Libera(300))]);

        var pdf = await _c.GetAsync(P($"/{v.Id}/pdf"));
        using var documento = PdfDocument.Open(await pdf.Content.ReadAsByteArrayAsync());
        var testo = string.Join(" ", documento.GetPages().SelectMany(p => p.GetWords()).Select(w => w.Text));

        Assert.Contains($"commessa {c.Numero}/{c.Anno}", testo);
    }

    // --- Accesso e isolamento ---

    [Fact]
    public async Task Operatore_non_usa_le_rotte_di_gestione()
    {
        var op = _d.OperatoreA();
        Assert.Equal(HttpStatusCode.Forbidden, (await op.GetAsync(G())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.PostAsJsonAsync(G(), new { tipo = "Intervento" })).StatusCode);
    }

    [Fact]
    public async Task Altra_azienda_non_vede_e_modifica_contemporanea_da_409()
    {
        var c = await ApriAsync();
        var b = _d.AdminB();

        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(Gestione(_d.AziendaB, $"commesse/{c.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await b.PostAsJsonAsync(Gestione(_d.AziendaB, $"commesse/{c.Id}/stato"), new { stato = "InLavorazione" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/api/v1/aziende/{_d.AziendaB}/commesse/{c.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/api/v1/aziende/{_d.AziendaB}/commesse/{c.Id}/foto")).StatusCode);
        var elencoB = await Leggi<PaginaDto<CommessaElencoDto>>(await b.GetAsync(Gestione(_d.AziendaB, "commesse")));
        Assert.Empty(elencoB.Elementi);

        object Dati(uint xmin, string titolo) => new { titolo, veicoloId = _veicolo, xmin };
        Assert.True((await _c.PutAsJsonAsync(G($"/{c.Id}"), Dati(c.Xmin, "Primo"))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _c.PutAsJsonAsync(G($"/{c.Id}"), Dati(c.Xmin, "Secondo"))).StatusCode);
    }

    [Fact]
    public async Task Chilometri_all_arrivo_aggiornano_il_veicolo()
    {
        var c = await ApriAsync();
        var r = await _c.PutAsJsonAsync(G($"/{c.Id}"), new { titolo = c.Titolo, veicoloId = _veicolo, kmArrivo = 85000, xmin = c.Xmin });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());

        Assert.Equal(85000, await _f.LeggiAsync(db => db.Veicoli.IgnoreQueryFilters().Where(v => v.Id == _veicolo)
            .Select(v => v.Chilometri).SingleAsync()));
    }

    [Fact]
    public async Task Elenco_con_filtri_e_commesse_di_soggetto_e_veicolo()
    {
        var c = await ApriAsync();
        await _c.PostAsJsonAsync(G(), new { tipo = "Intervento", soggettoId = _cliente, titolo = "Controllo freni" });

        var interventi = await Leggi<PaginaDto<CommessaElencoDto>>(await _c.GetAsync(G("?tipo=Intervento")));
        Assert.Equal(["Controllo freni"], interventi.Elementi.Select(x => x.Titolo));
        var perTarga = await Leggi<PaginaDto<CommessaElencoDto>>(await _c.GetAsync(G("?q=AB123")));
        Assert.Equal([c.Id], perTarga.Elementi.Select(x => x.Id));
        Assert.Equal(StatoCommessa.DaIniziare, (await Leggi<PaginaDto<CommessaElencoDto>>(await _c.GetAsync(G("?stato=aperte")))).Elementi[0].Stato);

        var delCliente = await Leggi<List<CommessaElencoDto>>(await _c.GetAsync(Gestione(_d.AziendaA, $"soggetti/{_cliente}/commesse")));
        var delVeicolo = await Leggi<List<CommessaElencoDto>>(await _c.GetAsync(Gestione(_d.AziendaA, $"veicoli/{_veicolo}/commesse")));
        Assert.Equal(2, delCliente.Count);
        Assert.Equal([c.Id], delVeicolo.Select(x => x.Id));
    }

    [Fact]
    public async Task Anagrafiche_con_commesse_si_disattivano()
    {
        await ApriAsync();

        var veicolo = await _c.DeleteAsync(Gestione(_d.AziendaA, $"veicoli/{_veicolo}"));
        var articolo = await _c.DeleteAsync(Gestione(_d.AziendaA, $"articoli/{_batteria}"));

        Assert.Equal(HttpStatusCode.OK, veicolo.StatusCode);
        Assert.Contains("disattivato", await veicolo.Content.ReadAsStringAsync());
        Assert.Contains("disattivato", await articolo.Content.ReadAsStringAsync());
    }

    // --- Officina ---

    [Fact]
    public async Task Officina_senza_importi_ne_note_interne()
    {
        var c = await ApriAsync();
        await _c.PutAsJsonAsync(G($"/{c.Id}"), new
        {
            titolo = c.Titolo, veicoloId = _veicolo, noteInterne = "SEGRETO-INTERNO", noteOfficina = "Attenzione al tetto",
            consegnaPrevista = "2027-09-01", xmin = c.Xmin,
        });
        await _c.PutAsJsonAsync(G($"/{c.Id}/acconti"), new
        {
            acconti = new[] { new { descrizione = "Alla conferma", evento = "Conferma", percentuale = 30m } },
        });
        var op = _d.OperatoreA();

        var elenco = await op.GetStringAsync(O());
        var dettaglio = await op.GetStringAsync(O($"/{c.Id}"));

        foreach (var testo in new[] { elenco, dettaglio })
        {
            Assert.Contains("Attenzione al tetto", testo);
            Assert.DoesNotContain("SEGRETO-INTERNO", testo);
            foreach (var vietata in new[] { "prezz", "costo", "ricavo", "acconto", "acconti", "margine", "importo", "1140", "342" })
                Assert.DoesNotContain(vietata, testo, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Elenco_officina_ordinato_e_senza_consegnate()
    {
        var uno = await ApriAsync();
        var due = await ApriAsync();
        var tre = await ApriAsync();
        await StatoOkAsync(due.Id, "InLavorazione");
        await StatoOkAsync(tre.Id, "InLavorazione");
        await StatoOkAsync(tre.Id, "Completata", confermaFasi: true);
        await StatoOkAsync(tre.Id, "Consegnata");
        var op = _d.OperatoreA();

        var elenco = await Leggi<List<LavoroDto>>(await op.GetAsync(O()));

        Assert.Equal([due.Id, uno.Id], elenco.Select(x => x.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await op.GetAsync(O($"/{tre.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Fase_fatta_dall_officina_e_prima_fase_avvia_la_commessa()
    {
        var c = await ApriAsync();
        var op = _d.OperatoreA();
        var fase = c.Fasi[0].Id;

        var r = await op.PostAsJsonAsync(O($"/{c.Id}/fasi/{fase}/stato"), new { stato = "InCorso" });
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        Assert.Equal(StatoCommessa.InLavorazione, (await Leggi<LavoroDettaglioDto>(r)).Stato);

        var fatta = await Leggi<LavoroDettaglioDto>(await op.PostAsJsonAsync(O($"/{c.Id}/fasi/{fase}/stato"), new { stato = "Fatta" }));
        Assert.Equal((StatoFase.Fatta, 1, 1), (fatta.Fasi[0].Stato, fatta.FasiFatte, fatta.FasiTotali));
        Assert.NotNull(fatta.Fasi[0].FattaIl);
        Assert.False(string.IsNullOrWhiteSpace(fatta.Fasi[0].FattaDa));

        var indietro = await Leggi<LavoroDettaglioDto>(await op.PostAsJsonAsync(O($"/{c.Id}/fasi/{fase}/stato"), new { stato = "DaFare" }));
        Assert.Null(indietro.Fasi[0].FattaIl);

        await StatoOkAsync(c.Id, "Completata", confermaFasi: true);
        Assert.Equal(HttpStatusCode.Conflict,
            (await op.PostAsJsonAsync(O($"/{c.Id}/fasi/{fase}/stato"), new { stato = "Fatta" })).StatusCode);
    }

    // --- Foto ---

    private static byte[] Jpeg(int extra = 0) =>
    [
        0xFF, 0xD8, 0xFF, 0xE1, 0x00, 0x0E, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0, (byte)'G', (byte)'P', (byte)'S',
        (byte)'1', (byte)'2', (byte)'3', 0xFF, 0xDA, 0x00, 0x02, .. new byte[extra], 0xFF, 0xD9,
    ];

    private static MultipartFormDataContent Modulo(byte[] file, string nome = "foto.jpg", string momento = "Lavorazione",
        int? fase = null, bool miniatura = true)
    {
        var m = new MultipartFormDataContent();
        var f = new ByteArrayContent(file);
        f.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        m.Add(f, "file", nome);
        if (miniatura) m.Add(new ByteArrayContent(Jpeg()), "miniatura", "m.jpg");
        m.Add(new StringContent(momento), "momento");
        if (fase is { } id) m.Add(new StringContent(id.ToString()), "faseId");
        return m;
    }

    private async Task<int> FotoAsync(HttpClient client, int commessa, int? fase = null)
    {
        var r = await client.PostAsync(O($"/{commessa}/foto"), Modulo(Jpeg(), fase: fase));
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task Foto_caricata_senza_posizione_e_visibile_con_autore_e_fase()
    {
        var c = await ApriAsync();
        var op = _d.OperatoreA();
        var id = await FotoAsync(op, c.Id, c.Fasi[0].Id);

        var elenco = await Leggi<List<FotoDto>>(await op.GetAsync(O($"/{c.Id}/foto")));
        var foto = Assert.Single(elenco);
        Assert.Equal((MomentoFoto.Lavorazione, "Impianto elettrico", true), (foto.Momento, foto.Fase, foto.Eliminabile));
        Assert.False(string.IsNullOrWhiteSpace(foto.Autore));

        var contenuto = await op.GetByteArrayAsync(O($"/{c.Id}/foto/{id}/file"));
        Assert.DoesNotContain("GPS123", Encoding.ASCII.GetString(contenuto));
        var spazio = await Leggi<SpazioFotoDto>(await _d.AdminA().GetAsync($"/api/v1/aziende/{_d.AziendaA}/admin/impostazioni/spazio-foto"));
        Assert.Equal((false, 1), (spazio.Superata, spazio.Maggiori.Count));
        Assert.True(spazio.Byte > 0);
    }

    [Fact]
    public async Task Foto_non_ammesse()
    {
        var c = await ApriAsync();
        var op = _d.OperatoreA();

        var pdf = await op.PostAsync(O($"/{c.Id}/foto"), Modulo("%PDF-1.7 non sono una foto"u8.ToArray(), "falsa.jpg"));
        var grande = await op.PostAsync(O($"/{c.Id}/foto"), Modulo(Jpeg(2 * 1024 * 1024)));
        var senzaMomento = await op.PostAsync(O($"/{c.Id}/foto"), Modulo(Jpeg(), momento: "Boh"));

        Assert.Equal(HttpStatusCode.BadRequest, pdf.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, grande.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, senzaMomento.StatusCode);
        Assert.Empty(await Leggi<List<FotoDto>>(await op.GetAsync(O($"/{c.Id}/foto"))));
    }

    [Fact]
    public async Task Foto_di_un_altra_azienda_e_di_una_commessa_annullata()
    {
        var c = await ApriAsync();
        var b = _d.OperatoreB();

        Assert.Equal(HttpStatusCode.NotFound,
            (await b.PostAsync($"/api/v1/aziende/{_d.AziendaB}/commesse/{c.Id}/foto", Modulo(Jpeg()))).StatusCode);

        await CambiaStatoAsync(c.Id, "Annullata", "Rinuncia");
        Assert.Equal(HttpStatusCode.NotFound, (await _d.OperatoreA().PostAsync(O($"/{c.Id}/foto"), Modulo(Jpeg()))).StatusCode);
    }

    [Fact]
    public async Task Eliminazione_delle_foto()
    {
        var c = await ApriAsync();
        var luca = _d.OperatoreA();
        var emailCollega = $"collega-{Guid.NewGuid():N}@test.it";
        await _f.SeedAsync(async db =>
        {
            db.Dipendenti.Add(AppFactory.NuovoDipendente(_d.AziendaA, emailCollega));
            await db.SaveChangesAsync();
        });
        var collega = _f.Client("uid-" + emailCollega, emailCollega);
        var sua = await FotoAsync(luca, c.Id);

        // Un collega non elimina la foto di un altro; l'autore sì, entro 24 ore.
        Assert.Equal(HttpStatusCode.Forbidden, (await collega.DeleteAsync(O($"/{c.Id}/foto/{sua}"))).StatusCode);
        var vecchia = await FotoAsync(luca, c.Id);
        await _f.SeedAsync(async db => await db.FotoCommesse.IgnoreQueryFilters().Where(f => f.Id == vecchia)
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.CreatoIl, DateTimeOffset.UtcNow.AddDays(-2))));
        Assert.Equal(HttpStatusCode.Forbidden, (await luca.DeleteAsync(O($"/{c.Id}/foto/{vecchia}"))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await luca.DeleteAsync(O($"/{c.Id}/foto/{sua}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync(O($"/{c.Id}/foto/{vecchia}"))).StatusCode);
        Assert.Empty(await Leggi<List<FotoDto>>(await luca.GetAsync(O($"/{c.Id}/foto"))));
        Assert.Empty(Directory.EnumerateFiles(_f.CartellaArchivio, "*", SearchOption.AllDirectories)
            .Where(f => f.Replace('\\', '/').Contains("/foto/")));
    }
}
