using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.Pdf;

namespace Allestimenti.Tests;

/// <summary>Listini di vendita: anagrafica, prezzi, determinazione del prezzo e listino sui documenti.</summary>
[Collection("pg")]
public class ListiniTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _u = null!;
    private int _cliente;
    private int _clienteB;
    private int _batteria;
    private int _pompa;
    private int _articoloB;
    private int _lavorazione;
    /// <summary>"Rivenditori": la batteria a 820 invece di 890; la pompa non c'è.</summary>
    private int _rivenditori;
    private int _listinoB;

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _u = _d.UfficioA();
        var s = new Soggetto { AziendaId = _d.AziendaA, Cognome = "Rossi", StatoCliente = StatoCliente.Cliente };
        var sb = new Soggetto { AziendaId = _d.AziendaB, Cognome = "Verdi", StatoCliente = StatoCliente.Cliente };
        await _f.SeedAsync(async db =>
        {
            db.Soggetti.AddRange(s, sb);
            var lav = await db.TipiLavorazione.IgnoreQueryFilters().Where(x => x.AziendaId == _d.AziendaA)
                .OrderBy(x => x.Ordine).FirstAsync();
            lav.TariffaOraria = 42m;
            _lavorazione = lav.Id;
            var listino = new ListinoVendita { AziendaId = _d.AziendaB, Nome = "Estraneo" };
            db.ListiniVendita.Add(listino);
            await db.SaveChangesAsync();
            _listinoB = listino.Id;
        });
        _cliente = s.Id;
        _clienteB = sb.Id;
        _batteria = await ArticoloAsync(_d.AziendaA, "BAT-LI-100", 890m);
        _pompa = await ArticoloAsync(_d.AziendaA, "POM", 95m);
        _articoloB = await ArticoloAsync(_d.AziendaB, "ALTRO", 10m);
        _rivenditori = await ListinoAsync("Rivenditori", (_batteria, 820m));
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private string A => $"/api/v1/aziende/{_d.AziendaA}";
    private string G => $"{A}/gestione";
    private string L => $"{G}/listini";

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

    private async Task<int> ArticoloAsync(int azienda, string codice, decimal prezzo)
    {
        var unita = await _f.UnitaIdAsync(azienda, "pz");
        var id = 0;
        await _f.SeedAsync(async db =>
        {
            var aliquota = await db.AliquoteIva.IgnoreQueryFilters().FirstAsync(x => x.AziendaId == azienda && x.Predefinita);
            var a = new Articolo
            {
                AziendaId = azienda, Codice = codice, Descrizione = "Articolo " + codice, UnitaMisuraId = unita,
                PrezzoListino = prezzo, Costo = 1m, AliquotaIvaId = aliquota.Id, GestitoAMagazzino = true,
            };
            db.Articoli.Add(a);
            await db.SaveChangesAsync();
            id = a.Id;
        });
        return id;
    }

    private async Task<int> ListinoAsync(string nome, params (int Articolo, decimal Prezzo)[] prezzi)
    {
        var x = await Leggi<ListinoDto>(await _u.PostAsJsonAsync(L, new { nome }));
        foreach (var (a, p) in prezzi) await Leggi<PrezzoListinoDto>(await _u.PutAsJsonAsync($"{L}/{x.Id}/prezzi/{a}", new { prezzo = p }));
        return x.Id;
    }

    private async Task DisattivaAsync(int listino)
    {
        var x = await Leggi<ListinoDto>(await _u.GetAsync($"{L}/{listino}"));
        await Leggi<ListinoDto>(await _u.PutAsJsonAsync($"{L}/{listino}", new { x.Nome, attivo = false, x.Xmin }));
    }

    private Task<PaginaDto<PrezzoListinoDto>> PrezziAsync(int listino, string query = "")
        => Task.Run(async () => await Leggi<PaginaDto<PrezzoListinoDto>>(await _u.GetAsync($"{L}/{listino}/prezzi{query}")));

    // --- Migration ---

    [Fact]
    public async Task La_migration_impone_nome_unico_e_listino_della_stessa_azienda()
    {
        Assert.Contains(await _f.LeggiAsync(async db => (await db.Database.GetAppliedMigrationsAsync()).ToList()),
            m => m.EndsWith("_Listini"));

        var duplicato = await Assert.ThrowsAsync<DbUpdateException>(() => _f.SeedAsync(async db =>
        {
            db.ListiniVendita.Add(new ListinoVendita { AziendaId = _d.AziendaA, Nome = "Rivenditori" });
            await db.SaveChangesAsync();
        }));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, ((PostgresException)duplicato.InnerException!).SqlState);

        var estraneo = await Assert.ThrowsAsync<PostgresException>(() => _f.SeedAsync(db =>
            db.Database.ExecuteSqlAsync($"""UPDATE "Soggetti" SET "ListinoId" = {_listinoB} WHERE "Id" = {_cliente}""")));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, estraneo.SqlState);

    }

    [Fact]
    public async Task I_documenti_esistenti_restano_senza_listino()
    {
        var p = await PreventivoAsync(_rivenditori, Articolo(_batteria));
        // Si torna allo schema precedente con i dati dentro e si riapplica la migration.
        await _f.SeedAsync(db => db.GetService<IMigrator>().MigrateAsync("Stipendi"));
        await _f.SeedAsync(db => db.Database.MigrateAsync());

        var dopo = await Leggi<PreventivoDto>(await _u.GetAsync($"{G}/preventivi/{p.Id}"));
        Assert.Null(dopo.ListinoId);
        Assert.Equal((p.Imponibile, p.Totale), (dopo.Imponibile, dopo.Totale));
    }

    // --- Anagrafica ---

    [Fact]
    public async Task Anagrafica_dei_listini()
    {
        var nuovo = await Leggi<ListinoDto>(await _u.PostAsJsonAsync(L, new { nome = " Allestitori ", descrizione = "B2B" }));
        Assert.Equal(("Allestitori", "B2B", true), (nuovo.Nome, nuovo.Descrizione, nuovo.Attivo));

        var elenco = await Leggi<PaginaDto<ListinoElencoDto>>(await _u.GetAsync(L));
        Assert.Equal([("Allestitori", 0), ("Rivenditori", 1)], elenco.Elementi.Select(x => (x.Nome, x.NumeroPrezzi)));

        await DisattivaAsync(nuovo.Id);
        await Stato(HttpStatusCode.Conflict, _u.PostAsJsonAsync(L, new { nome = "allestitori" }));
        await Stato(HttpStatusCode.Conflict, _u.PutAsJsonAsync($"{L}/{_rivenditori}", new { nome = "Allestitori", xmin = 0 }));
        await Stato(HttpStatusCode.BadRequest, _u.PostAsJsonAsync(L, new { nome = " " }));
        Assert.Single((await Leggi<PaginaDto<ListinoElencoDto>>(await _u.GetAsync(L))).Elementi);
        Assert.Equal(2, (await Leggi<PaginaDto<ListinoElencoDto>>(await _u.GetAsync($"{L}?attivi=false"))).Totale);

        await Stato(HttpStatusCode.NotFound, _u.GetAsync($"{L}/{_listinoB}"));
        await Stato(HttpStatusCode.NotFound, _u.PutAsJsonAsync($"{L}/{_listinoB}", new { nome = "X" }));
        await Stato(HttpStatusCode.NotFound, _u.DeleteAsync($"{L}/{_listinoB}"));
        await Stato(HttpStatusCode.Forbidden, _d.OperatoreA().GetAsync(L));
        await Stato(HttpStatusCode.Forbidden, _d.OperatoreA().PostAsJsonAsync(L, new { nome = "Y" }));
    }

    [Fact]
    public async Task Un_listino_usato_si_disattiva_uno_mai_usato_si_cancella()
    {
        var mai = await ListinoAsync("Mai usato", (_pompa, 80m));
        await Stato(HttpStatusCode.NoContent, _u.DeleteAsync($"{L}/{mai}"));
        await Stato(HttpStatusCode.NotFound, _u.GetAsync($"{L}/{mai}"));
        Assert.Equal(0, await _f.LeggiAsync(db => db.PrezziListinoVendita.CountAsync(x => x.ListinoId == mai)));

        var p = await PreventivoAsync(_rivenditori);
        await Stato(HttpStatusCode.NoContent, _u.DeleteAsync($"{L}/{_rivenditori}"));
        Assert.False((await Leggi<ListinoDto>(await _u.GetAsync($"{L}/{_rivenditori}"))).Attivo);
        Assert.Equal(_rivenditori, (await Leggi<PreventivoDto>(await _u.GetAsync($"{G}/preventivi/{p.Id}"))).ListinoId);

        // Un documento nuovo non lo può scegliere; quello che lo aveva si salva ancora.
        await Stato(HttpStatusCode.BadRequest, _u.PostAsJsonAsync($"{G}/preventivi", Documento(_rivenditori, [])));
        await Leggi<PreventivoDto>(await _u.PutAsJsonAsync($"{G}/preventivi/{p.Id}", Documento(_rivenditori, [], p.Xmin)));
    }

    // --- Prezzi ---

    [Fact]
    public async Task Prezzi_del_listino()
    {
        var righe = (await PrezziAsync(_rivenditori)).Elementi;
        Assert.Equal((890m, 820m), (righe[0].PrezzoBase, righe[0].Prezzo));
        Assert.Equal((95m, (decimal?)null), (righe[1].PrezzoBase, righe[1].Prezzo));
        Assert.Equal("POM", righe[1].Codice);
        Assert.Single((await PrezziAsync(_rivenditori, "?soloImpostati=true")).Elementi);
        Assert.Single((await PrezziAsync(_rivenditori, "?q=pom")).Elementi);

        await Stato(HttpStatusCode.BadRequest, _u.PutAsJsonAsync($"{L}/{_rivenditori}/prezzi/{_batteria}", new { prezzo = -1 }));
        await Stato(HttpStatusCode.BadRequest, _u.PutAsJsonAsync($"{L}/{_rivenditori}/prezzi/{_batteria}", new { }));
        await Stato(HttpStatusCode.BadRequest, _u.PutAsJsonAsync($"{L}/{_rivenditori}/prezzi/{_articoloB}", new { prezzo = 1 }));
        await Stato(HttpStatusCode.NotFound, _u.PutAsJsonAsync($"{L}/{_listinoB}/prezzi/{_batteria}", new { prezzo = 1 }));
        await Stato(HttpStatusCode.Forbidden,
            _d.OperatoreA().PutAsJsonAsync($"{L}/{_rivenditori}/prezzi/{_batteria}", new { prezzo = 1 }));

        await Stato(HttpStatusCode.NoContent, _u.DeleteAsync($"{L}/{_rivenditori}/prezzi/{_batteria}"));
        Assert.Null((await PrezziAsync(_rivenditori)).Elementi[0].Prezzo);
        Assert.Equal(890m, await PrezzoAsync(_batteria, _rivenditori));
    }

    private async Task<decimal> PrezzoAsync(int articolo, int? listino)
        => (await Leggi<RigaPropostaDto>(await _u.GetAsync($"{G}/preventivi/riga?articoloId={articolo}" + (listino is null ? "" : $"&listinoId={listino}"))))
            .PrezzoUnitario;

    [Fact]
    public async Task Il_prezzo_viene_dal_listino_o_dal_prezzo_base()
    {
        Assert.Equal(820m, await PrezzoAsync(_batteria, _rivenditori));
        Assert.Equal(95m, await PrezzoAsync(_pompa, _rivenditori));
        Assert.Equal(890m, await PrezzoAsync(_batteria, null));
        // Il listino di un'altra azienda non ha effetto.
        Assert.Equal(890m, await PrezzoAsync(_batteria, _listinoB));

        var trovati = await Leggi<List<ArticoloDto>>(await _u.GetAsync($"{G}/articoli/cerca?q=BAT&listinoId={_rivenditori}"));
        Assert.Equal((890m, 820m), (trovati[0].PrezzoListino, trovati[0].Prezzo));
        var lavorazione = await Leggi<RigaPropostaDto>(await _u.GetAsync(
            $"{G}/preventivi/riga?tipoLavorazioneId={_lavorazione}&listinoId={_rivenditori}"));
        Assert.Equal(42m, lavorazione.PrezzoUnitario);
    }

    // --- Clienti ---

    private object Cliente(int? listinoId) => new
    {
        forma = "Azienda", statoCliente = "Cliente", fornitore = false, denominazione = "Camper Sud srl", listinoId,
    };

    [Fact]
    public async Task Listino_predefinito_del_cliente()
    {
        var p = await PreventivoAsync(null);
        var s = await Leggi<SoggettoDto>(await _u.PostAsJsonAsync($"{G}/soggetti", Cliente(_rivenditori)));
        Assert.Equal(_rivenditori, s.ListinoId);
        var elenco = await Leggi<PaginaDto<SoggettoDto>>(await _u.GetAsync($"{G}/soggetti?q=Camper"));
        Assert.Equal(_rivenditori, elenco.Elementi.Single().ListinoId);

        await Stato(HttpStatusCode.BadRequest, _u.PostAsJsonAsync($"{G}/soggetti", Cliente(_listinoB)));
        await Stato(HttpStatusCode.Forbidden, _d.OperatoreA().PostAsJsonAsync($"{G}/soggetti", Cliente(null)));

        // Disattivato: resta a chi lo aveva, non si assegna ad altri.
        await DisattivaAsync(_rivenditori);
        await Leggi<SoggettoDto>(await _u.PutAsJsonAsync($"{G}/soggetti/{s.Id}", Cliente(_rivenditori)));
        await Stato(HttpStatusCode.BadRequest, _u.PutAsJsonAsync($"{G}/soggetti/{_cliente}", Cliente(_rivenditori)));

        await Leggi<SoggettoDto>(await _u.PutAsJsonAsync($"{G}/soggetti/{s.Id}", Cliente(null)));
        Assert.Null((await Leggi<PreventivoDto>(await _u.GetAsync($"{G}/preventivi/{p.Id}"))).ListinoId);
    }

    // --- Preventivi ---

    private object Documento(int? listinoId, object[] righe, uint xmin = 0, bool ricalcolaPrezzi = false, int? sezioneId = null) => new
    {
        soggettoId = _cliente, oggetto = "Impianto", rapido = true, listinoId, ricalcolaPrezzi, xmin,
        sezioni = new[] { new { id = sezioneId, righe } },
    };

    private static object Articolo(int articoloId, decimal? prezzoUnitario = null, int? id = null, decimal sconto = 0)
        => new { tipo = "Articolo", articoloId, prezzoUnitario, id, scontoPercento = sconto, quantita = 1 };

    private async Task<PreventivoDto> PreventivoAsync(int? listino, params object[] righe)
        => await Leggi<PreventivoDto>(await _u.PostAsJsonAsync($"{G}/preventivi", Documento(listino, righe)));

    private static List<decimal> Prezzi(PreventivoDto p) => [.. p.Sezioni.SelectMany(s => s.Righe).Select(r => r.PrezzoUnitario)];

    private Task<HttpResponseMessage> SalvaAsync(PreventivoDto p, int? listino, bool ricalcola, params object[] righe)
        => _u.PutAsJsonAsync($"{G}/preventivi/{p.Id}", Documento(listino, righe, p.Xmin, ricalcola, p.Sezioni.SingleOrDefault()?.Id));

    [Fact]
    public async Task Preventivo_con_listino_e_ricalcolo()
    {
        var p = await PreventivoAsync(_rivenditori, Articolo(_batteria), Articolo(_pompa));
        Assert.Equal((_rivenditori, "Rivenditori"), (p.ListinoId, p.Listino));
        Assert.Equal([820m, 95m], Prezzi(p));

        var senza = await PreventivoAsync(null, Articolo(_batteria, 870m, sconto: 5));
        var id = senza.Sezioni[0].Righe[0].Id;
        var lavorazione = new { tipo = "Manodopera", tipoLavorazioneId = _lavorazione, quantita = 1 };
        var libera = new { tipo = "Libera", descrizione = "A mano", prezzoUnitario = 10m, quantita = 1 };
        var riga = Articolo(_batteria, 870m, id, 5);

        // Rifiutato: la riga tiene il prezzo, quelle aggiunte dopo usano il nuovo listino.
        var rifiutato = await Leggi<PreventivoDto>(await SalvaAsync(senza, _rivenditori, false, riga, Articolo(_batteria), lavorazione, libera));
        Assert.Equal([870m, 820m, 42m, 10m], Prezzi(rifiutato));

        var righe = rifiutato.Sezioni[0].Righe;
        var confermato = await Leggi<PreventivoDto>(await SalvaAsync(rifiutato, _rivenditori, true,
            Articolo(_batteria, 870m, righe[0].Id, 5),
            new { id = righe[2].Id, tipo = "Manodopera", tipoLavorazioneId = _lavorazione, quantita = 1, prezzoUnitario = 50m },
            new { id = righe[3].Id, tipo = "Libera", descrizione = "A mano", prezzoUnitario = 10m, quantita = 1 }));
        Assert.Equal([820m, 50m, 10m], Prezzi(confermato));
        Assert.Equal(5m, confermato.Sezioni[0].Righe[0].ScontoPercento);
        Assert.Equal(839m, confermato.Imponibile);

        await Stato(HttpStatusCode.BadRequest, SalvaAsync(confermato, _listinoB, false));
        await Stato(HttpStatusCode.Forbidden,
            _d.OperatoreA().PostAsJsonAsync($"{G}/preventivi", Documento(_rivenditori, [])));
    }

    [Fact]
    public async Task Il_listino_segue_copie_revisioni_e_non_cambia_fuori_bozza()
    {
        var p = await PreventivoAsync(_rivenditori, Articolo(_batteria));
        await Leggi<PrezzoListinoDto>(await _u.PutAsJsonAsync($"{L}/{_rivenditori}/prezzi/{_batteria}", new { prezzo = 700m }));

        var copia = await Leggi<PreventivoDto>(await _u.PostAsync($"{G}/preventivi/{p.Id}/duplica", null));
        Assert.Equal((int?)_rivenditori, copia.ListinoId);
        Assert.Equal([820m], Prezzi(copia));

        var inviato = await Leggi<PreventivoDto>(await _u.PostAsJsonAsync($"{G}/preventivi/{p.Id}/invia", new { }));
        await Stato(HttpStatusCode.Conflict, SalvaAsync(inviato, null, false));
        var revisione = await Leggi<PreventivoDto>(await _u.PostAsync($"{G}/preventivi/{p.Id}/revisione", null));
        Assert.Equal((int?)_rivenditori, revisione.ListinoId);
        Assert.Equal([820m], Prezzi(revisione));
    }

    [Fact]
    public void Il_pdf_del_preventivo_non_ha_il_listino()
        => Assert.DoesNotContain(typeof(DocumentoPreventivo).GetProperties(), x => x.Name.Contains("Listino"));

    // --- Commesse ---

    private async Task<PreventivoDto> AccettatoAsync(int? listino)
    {
        var p = await PreventivoAsync(listino, Articolo(_batteria), Articolo(_pompa));
        return await Leggi<PreventivoDto>(await _u.PostAsJsonAsync($"{G}/preventivi/{p.Id}/accetta", new { }));
    }

    private async Task<CommessaDto> ApriAsync(string tipo, int? preventivoId = null, int? listinoId = null)
        => await Leggi<CommessaDto>(await _u.PostAsJsonAsync($"{G}/commesse",
            new { tipo, preventivoId, listinoId, soggettoId = _cliente, titolo = "Lavoro" }));

    private Task<HttpResponseMessage> SalvaCommessaAsync(CommessaDto c, int? listinoId)
        => _u.PutAsJsonAsync($"{G}/commesse/{c.Id}", new { c.Titolo, c.Xmin, listinoId });

    [Fact]
    public async Task La_commessa_eredita_il_listino_del_preventivo()
    {
        var p = await AccettatoAsync(_rivenditori);
        // Il listino indicato nella richiesta non conta: vale quello concordato.
        var c = await ApriAsync("Allestimento", p.Id, null);
        Assert.Equal((_rivenditori, "Rivenditori", false), (c.ListinoId, c.Listino, c.ListinoModificabile));
        await Stato(HttpStatusCode.Conflict, SalvaCommessaAsync(c, null));
        await Leggi<CommessaDto>(await SalvaCommessaAsync(c, _rivenditori));

        var variante = await Leggi<PreventivoDto>(await _u.PostAsync($"{G}/commesse/{c.Id}/varianti", null));
        Assert.Equal((int?)_rivenditori, variante.ListinoId);

        var officina = await _d.OperatoreA().GetStringAsync($"{A}/commesse/{c.Id}");
        Assert.DoesNotContain("listino", officina, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("prezzo", officina, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Listino_di_un_intervento()
    {
        await Stato(HttpStatusCode.BadRequest, _u.PostAsJsonAsync($"{G}/commesse",
            new { tipo = "Intervento", soggettoId = _cliente, titolo = "X", listinoId = _listinoB }));
        var c = await ApriAsync("Intervento", listinoId: _rivenditori);
        Assert.Equal((_rivenditori, "Rivenditori", true), (c.ListinoId, c.Listino, c.ListinoModificabile));
        var senza = await Leggi<CommessaDto>(await SalvaCommessaAsync(c, null));
        Assert.Null(senza.ListinoId);
        await Stato(HttpStatusCode.BadRequest, SalvaCommessaAsync(senza, _listinoB));

        await FatturaAsync(commessa: c.Id);
        var fatturata = await Leggi<CommessaDto>(await _u.GetAsync($"{G}/commesse/{c.Id}"));
        Assert.False(fatturata.ListinoModificabile);
        await Stato(HttpStatusCode.Conflict, SalvaCommessaAsync(fatturata, _rivenditori));
    }

    /// <summary>Una bozza di Intervento già presente, come quella del consuntivo.</summary>
    private Task FatturaAsync(int commessa) => _f.SeedAsync(async db =>
    {
        db.Fatture.Add(new Fattura
        {
            AziendaId = _d.AziendaA, SoggettoId = _cliente, CommessaId = commessa, Tipo = TipoFattura.Fattura,
            Stato = StatoFattura.Bozza, Data = new DateOnly(2026, 1, 1), Anno = 2026, ModalitaPagamento = "MP05",
        });
        await db.SaveChangesAsync();
    });

    // --- Fatture ---

    private object Fattura(int? listinoId, object[] righe, uint xmin = 0, bool ricalcolaPrezzi = false)
        => new { soggettoId = _cliente, listinoId, ricalcolaPrezzi, righe, xmin };

    private static object Riga(int? articoloId = null, decimal? prezzoUnitario = null, string? descrizione = null)
        => new { articoloId, prezzoUnitario, descrizione, quantita = 2, scontoPercento = 10 };

    private async Task<FatturaDto> LiberaAsync(int? listino, params object[] righe)
        => await Leggi<FatturaDto>(await _u.PostAsJsonAsync($"{G}/fatture", Fattura(listino, righe)));

    [Fact]
    public async Task Fattura_libera_con_articoli_e_listino()
    {
        var f = await LiberaAsync(_rivenditori, Riga(_batteria), Riga(prezzoUnitario: 10m, descrizione: "A mano"));
        Assert.Equal((_rivenditori, "Rivenditori", true), (f.ListinoId, f.Listino, f.ListinoModificabile));
        Assert.Equal((_batteria, 820m, "Articolo BAT-LI-100"), (f.Righe[0].ArticoloId, f.Righe[0].PrezzoUnitario, f.Righe[0].Descrizione));

        var righe = new[] { Riga(_batteria, 820m), Riga(prezzoUnitario: 10m, descrizione: "A mano") };
        var tenuti = await Leggi<FatturaDto>(await _u.PutAsJsonAsync($"{G}/fatture/{f.Id}", Fattura(null, righe, f.Xmin)));
        Assert.Equal([820m, 10m], tenuti.Righe.Select(r => r.PrezzoUnitario));
        var ricalcolati = await Leggi<FatturaDto>(await _u.PutAsJsonAsync($"{G}/fatture/{f.Id}",
            Fattura(null, righe, tenuti.Xmin, true)));
        Assert.Equal([890m, 10m], ricalcolati.Righe.Select(r => r.PrezzoUnitario));
        Assert.Equal((2m, 10m), (ricalcolati.Righe[0].Quantita, ricalcolati.Righe[0].ScontoPercento));

        await Stato(HttpStatusCode.BadRequest, _u.PostAsJsonAsync($"{G}/fatture", Fattura(_listinoB, [Riga(_batteria)])));
        await Stato(HttpStatusCode.BadRequest, _u.PostAsJsonAsync($"{G}/fatture", Fattura(null, [Riga(_articoloB)])));
        await Stato(HttpStatusCode.Forbidden, _d.OperatoreA().PostAsJsonAsync($"{G}/fatture", Fattura(null, [Riga(_batteria)])));

        // L'articolo fatturato non si cancella, si disattiva; la bozza che lo ha resta salvabile.
        await Leggi<JsonElement>(await _u.DeleteAsync($"{G}/articoli/{_batteria}"));
        await Leggi<FatturaDto>(await _u.PutAsJsonAsync($"{G}/fatture/{f.Id}", Fattura(null, righe, ricalcolati.Xmin)));

        await EmettiAsync(f.Id, 1);
        await Stato(HttpStatusCode.Conflict, _u.PutAsJsonAsync($"{G}/fatture/{f.Id}", Fattura(_rivenditori, righe)));
    }

    /// <summary>L'emissione vera richiede i dati fiscali completi: qui basta lo stato.</summary>
    private Task EmettiAsync(int id, int numero) => _f.SeedAsync(async db =>
    {
        var f = await db.Fatture.IgnoreQueryFilters().SingleAsync(x => x.Id == id);
        (f.Stato, f.Numero, f.NumeroStampato) = (StatoFattura.Emessa, numero, $"{numero}/{f.Anno}");
        await db.SaveChangesAsync();
    });

    [Fact]
    public async Task Acconto_saldo_e_nota_di_credito_tengono_listino_e_prezzi_concordati()
    {
        var p = await AccettatoAsync(_rivenditori);
        var c = await ApriAsync("Allestimento", p.Id);
        await Leggi<PrezzoListinoDto>(await _u.PutAsJsonAsync($"{L}/{_rivenditori}/prezzi/{_batteria}", new { prezzo = 700m }));

        var acconto = await Leggi<FatturaDto>(await _u.PostAsJsonAsync($"{G}/commesse/{c.Id}/fatture/acconto", new { importo = 100m }));
        Assert.Equal((_rivenditori, false), (acconto.ListinoId, acconto.ListinoModificabile));
        await CambioRifiutatoAsync(acconto);
        await EmettiAsync(acconto.Id, 1);

        var saldo = await Leggi<FatturaDto>(await _u.PostAsync($"{G}/commesse/{c.Id}/fatture/saldo", null));
        Assert.Equal((int?)_rivenditori, saldo.ListinoId);
        Assert.Equal([820m, 95m, -100m], saldo.Righe.Select(r => r.PrezzoUnitario));
        Assert.Equal([_batteria, _pompa, null], saldo.Righe.Select(r => r.ArticoloId));
        await CambioRifiutatoAsync(saldo);
        await EmettiAsync(saldo.Id, 2);

        var nota = await Leggi<FatturaDto>(await _u.PostAsJsonAsync($"{G}/fatture/{saldo.Id}/nota-credito", new { }));
        Assert.Equal((int?)_rivenditori, nota.ListinoId);
        Assert.Equal((int?)_batteria, nota.Righe[0].ArticoloId);
        await CambioRifiutatoAsync(nota);
    }

    private Task CambioRifiutatoAsync(FatturaDto f)
        => Stato(HttpStatusCode.BadRequest, _u.PutAsJsonAsync($"{G}/fatture/{f.Id}", new { listinoId = (int?)null, xmin = f.Xmin }));

    // --- Consuntivo ---

    [Fact]
    public async Task Il_consuntivo_usa_il_listino_della_commessa()
    {
        await Leggi<PrezzoListinoDto>(await _u.PutAsJsonAsync($"{L}/{_rivenditori}/prezzi/{_pompa}", new { prezzo = 88m }));
        var c = await ApriAsync("Intervento", listinoId: _rivenditori);
        await Leggi<JsonElement>(await _d.OperatoreA().PostAsJsonAsync($"{A}/commesse/{c.Id}/prelievi",
            new { righe = new[] { new { articoloId = _pompa, quantita = 1, chiaveClient = Guid.NewGuid() } } }));

        var consuntivo = await Leggi<ConsuntivoDto>(await _u.GetAsync($"{G}/commesse/{c.Id}/consuntivo"));
        Assert.Equal(88m, consuntivo.Ricavo);
        var cruscotto = await Leggi<CruscottoDto>(await _u.GetAsync($"{G}/cruscotto"));
        Assert.Equal(88m, cruscotto.Residuo);

        var f = await Leggi<FatturaDto>(await _u.PostAsJsonAsync($"{G}/commesse/{c.Id}/fatture/consuntivo", new { }));
        Assert.Equal((_rivenditori, true), (f.ListinoId, f.ListinoModificabile));
        Assert.Equal((_pompa, 88m), (f.Righe.Single().ArticoloId, f.Righe.Single().PrezzoUnitario));
    }
}
