using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

public class CalcolatoreDistintaTests
{
    private const int Batteria = 1, Cavo = 2, Quadro = 3, SenzaDati = 4;

    private static readonly LavoroDistinta Elettrico = new(180, 26m, 48m);

    private static Dictionary<int, ArticoloCalcolo> Articoli(params ArticoloCalcolo[] altri)
        => new ArticoloCalcolo[]
        {
            new(Batteria, 890m, 610m, 12m), new(Cavo, 2.50m, 1.20m, 0.1m), new(SenzaDati, 5m, null, null),
        }.Concat(altri).ToDictionary(a => a.Id);

    private static ContenutoDistinta Impianto() => new(
        [new(Batteria, 1, 0), new(Cavo, 10, 10)], [Elettrico]);

    [Fact]
    public void Esempio_del_design()
    {
        var r = CalcolatoreDistinta.Calcola(Impianto(), Articoli());

        Assert.Equal((701.20m, 1061.50m, 180, 13m), (r.Costo, r.PrezzoSuggerito, r.Minuti, r.PesoKg));
        Assert.Empty(r.SenzaCosto);
        Assert.Empty(r.SenzaPeso);
    }

    [Fact]
    public void Sottodistinta_su_due_livelli_e_componente_senza_costo()
    {
        // Il quadro ha valori propri, ma conta la sua distinta: un impianto più il componente senza dati.
        var interno = new ContenutoDistinta([new(Batteria, 1, 0), new(SenzaDati, 2, 0)], [new(60, 26m, 48m)]);
        var articoli = Articoli(new ArticoloCalcolo(Quadro, 9999m, 9999m, 999m, interno));

        var r = CalcolatoreDistinta.Calcola(new([new(Quadro, 2, 0)], [new(30, 26m, 48m)]), articoli);

        // Quadro: 636 / 948 / 60' / 12 kg, per 2; più 30' diretti (13 / 24).
        Assert.Equal((1285m, 1920m, 150, 24m), (r.Costo, r.PrezzoSuggerito, r.Minuti, r.PesoKg));
        Assert.Equal([SenzaDati], r.SenzaCosto);
        Assert.Equal([SenzaDati], r.SenzaPeso);
    }

    [Fact]
    public void Si_arrotonda_solo_il_totale()
    {
        var articoli = Articoli(new ArticoloCalcolo(Quadro, 0.01m, 0.0040m, 0m));
        var r = CalcolatoreDistinta.Calcola(new([new(Quadro, 1, 0), new(Quadro, 1, 0)], []), articoli);
        Assert.Equal(0.01m, r.Costo);
    }

    [Fact]
    public void Livelli_contati_sopra_e_sotto()
    {
        var figli = new Dictionary<int, HashSet<int>> { [1] = [2], [2] = [3], [3] = [], [4] = [5], [5] = [] };
        Assert.Equal(5, GrafoDistinte.Livelli(3, [4], figli));
        Assert.Null(GrafoDistinte.Ciclo(3, [4], figli));
        Assert.Equal([3, 1, 2, 3], GrafoDistinte.Ciclo(3, [1], figli)!);
    }
}

[Collection("pg")]
public class DistinteBaseTests(PostgresFixture pg) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private AppFactory _f = null!;
    private DueAziende _d = null!;
    private HttpClient _c = null!;
    private readonly Dictionary<int, int> _categorie = [];

    public async Task InitializeAsync()
    {
        _f = await AppFactory.CreaAsync(pg);
        _d = await _f.CreaDueAziendeAsync();
        _c = _d.UfficioA();
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static string Gestione(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/gestione/{percorso}";
    private string G(string percorso) => Gestione(_d.AziendaA, percorso);
    private static async Task<T> Leggi<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    private async Task<int> ArticoloAsync(string codice, string tipo = "Materiale", decimal prezzo = 10m,
        decimal? costo = null, HttpClient? client = null, int? azienda = null)
    {
        var a = azienda ?? _d.AziendaA;
        var c = client ?? _c;
        if (!_categorie.TryGetValue(a, out var categoria))
            _categorie[a] = categoria = (await c.CategoriaAsync(a, "Prova", "PRV")).Id;
        var r = await c.PostAsJsonAsync(Gestione(a, "articoli"), ArticoliDiProva.Corpo(
            "Articolo " + codice, await _f.UnitaIdAsync(a, "pz"), categoria, prezzo, costo, tipo));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var id = (await Leggi<ArticoloDto>(r)).Id;
        // I test si riferiscono agli articoli con un codice parlante.
        await _f.ImpostaCodiceAsync(id, codice);
        return id;
    }

    private Task<int> AssiemeAsync(string codice, decimal prezzo = 10m) => ArticoloAsync(codice, "Assieme", prezzo);

    private Task<HttpResponseMessage> NuovaAsync(int articolo, int? copiaDa = null)
        => _c.PostAsJsonAsync(G($"articoli/{articolo}/distinte"), new { copiaDa });

    private async Task<DistintaDto> BozzaAsync(int articolo, int? copiaDa = null)
    {
        var r = await NuovaAsync(articolo, copiaDa);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await Leggi<DistintaDto>(r);
    }

    private static object Riga(int articolo, decimal quantita = 1, decimal scarto = 0)
        => new { articoloId = articolo, quantita, scartoPercento = scarto };

    private Task<HttpResponseMessage> SalvaAsync(DistintaDto d, object[] righe, object[]? fasi = null)
        => _c.PutAsJsonAsync(G($"distinte/{d.Id}"), new { revisione = d.Revisione, righe, fasi = fasi ?? [] });

    private async Task<DistintaDto> SalvataAsync(DistintaDto d, object[] righe, object[]? fasi = null)
    {
        var r = await SalvaAsync(d, righe, fasi);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return await Leggi<DistintaDto>(r);
    }

    private Task<HttpResponseMessage> AttivaAsync(int id) => _c.PostAsync(G($"distinte/{id}/attiva"), null);

    private async Task<DistintaDto> AttivaConAsync(int articolo, params int[] componenti)
    {
        var d = await SalvataAsync(await BozzaAsync(articolo), [.. componenti.Select(c => Riga(c))]);
        Assert.Equal(HttpStatusCode.OK, (await AttivaAsync(d.Id)).StatusCode);
        return d;
    }

    private Task<int> ElettricoAsync() => _f.LeggiAsync(async db =>
    {
        var t = await db.TipiLavorazione.IgnoreQueryFilters().Where(x => x.AziendaId == _d.AziendaA).FirstAsync();
        t.CostoOrarioStandard = 26m;
        t.TariffaOraria = 48m;
        await db.SaveChangesAsync();
        return t.Id;
    });

    private async Task<CalcoloDistintaDto> CalcoloAsync(int id)
        => (await _c.GetFromJsonAsync<CalcoloDistintaDto>(G($"distinte/{id}/calcolo"), Json))!;

    [Fact]
    public async Task Esempio_numerico_con_listino_diverso()
    {
        var impianto = await AssiemeAsync("IMP", 1000m);
        var batteria = await ArticoloAsync("BAT", prezzo: 890m, costo: 610m);
        var cavo = await ArticoloAsync("CAVO", prezzo: 2.50m, costo: 1.20m);
        var lavorazione = await ElettricoAsync();

        var d = await SalvataAsync(await BozzaAsync(impianto), [Riga(batteria), Riga(cavo, 10, 10)],
            [new { tipoLavorazioneId = lavorazione, minuti = 180 }]);

        Assert.Equal((2, 1), (d.Righe.Count, d.Fasi.Count));
        var c = await CalcoloAsync(d.Id);
        Assert.Equal((701.20m, 1061.50m, 180, 61.50m), (c.Costo, c.PrezzoSuggerito, c.Minuti, c.Differenza));
        Assert.Equal(1000m, c.PrezzoListino);
        Assert.Equal(["BAT", "CAVO"], c.SenzaPeso.Select(x => x.Codice));
    }

    [Fact]
    public async Task Sottodistinta_attiva_e_componente_senza_costo()
    {
        var cucina = await AssiemeAsync("CUC");
        var mobile = await AssiemeAsync("MOB");
        var legno = await ArticoloAsync("LEG", costo: 5m);
        var vite = await ArticoloAsync("VITE");
        await AttivaConAsync(mobile, legno, vite);

        var d = await SalvataAsync(await BozzaAsync(cucina), [Riga(mobile, 2)]);

        var c = await CalcoloAsync(d.Id);
        Assert.Equal((10m, 40m), (c.Costo, c.PrezzoSuggerito));
        Assert.Equal("VITE", Assert.Single(c.SenzaCosto).Codice);
    }

    [Fact]
    public async Task Ciclo_diretto_e_indiretto_400()
    {
        var cucina = await AssiemeAsync("CUC");
        var mobile = await AssiemeAsync("MOB");
        var bozza = await BozzaAsync(cucina);

        var diretto = await SalvaAsync(bozza, [Riga(cucina)]);
        Assert.Equal(HttpStatusCode.BadRequest, diretto.StatusCode);

        await SalvataAsync(bozza, [Riga(mobile)]);
        var indiretto = await SalvaAsync(await BozzaAsync(mobile), [Riga(cucina)]);
        Assert.Equal(HttpStatusCode.BadRequest, indiretto.StatusCode);
        var corpo = await indiretto.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Ciclo nella distinta: MOB → CUC → MOB",
            corpo.GetProperty("errors").GetProperty("righe")[0].GetString());
    }

    [Fact]
    public async Task Oltre_cinque_livelli_400()
    {
        var assiemi = new List<int>();
        for (var i = 0; i < 6; i++) assiemi.Add(await AssiemeAsync("L" + i));
        var materiale = await ArticoloAsync("M");
        var sotto = materiale;
        for (var i = 0; i < 5; i++)
        {
            await AttivaConAsync(assiemi[i], sotto);
            sotto = assiemi[i];
        }

        Assert.Equal(HttpStatusCode.BadRequest,
            (await SalvaAsync(await BozzaAsync(assiemi[5]), [Riga(sotto)])).StatusCode);
    }

    [Fact]
    public async Task Nuova_versione_archivia_la_precedente_e_la_bozza_e_unica()
    {
        var impianto = await AssiemeAsync("IMP");
        var materiale = await ArticoloAsync("M");
        var v1 = await AttivaConAsync(impianto, materiale);

        var v2 = await BozzaAsync(impianto, v1.Id);
        Assert.Equal((2, 1), (v2.Versione, v2.Righe.Count));
        Assert.Equal(HttpStatusCode.Conflict, (await NuovaAsync(impianto)).StatusCode);

        v2 = await SalvataAsync(v2, [Riga(materiale, 3)]);
        Assert.Equal(HttpStatusCode.OK, (await AttivaAsync(v2.Id)).StatusCode);

        var versioni = await _c.GetFromJsonAsync<List<DistintaVersioneDto>>(G($"articoli/{impianto}/distinte"), Json);
        Assert.Equal([(2, StatoDistinta.Attiva), (1, StatoDistinta.Archiviata)],
            versioni!.Select(x => ((int)x.Versione, x.Stato)));

        // Sola lettura: né modifica né eliminazione.
        Assert.Equal(HttpStatusCode.Conflict, (await SalvaAsync(v2, [Riga(materiale)])).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SalvaAsync(v1, [Riga(materiale)])).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _c.DeleteAsync(G($"distinte/{v2.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Revisione_superata_409_e_bozza_eliminabile()
    {
        var impianto = await AssiemeAsync("IMP");
        var materiale = await ArticoloAsync("M");
        var bozza = await BozzaAsync(impianto);
        await SalvataAsync(bozza, [Riga(materiale)]);

        Assert.Equal(HttpStatusCode.Conflict, (await SalvaAsync(bozza, [Riga(materiale, 2)])).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _c.DeleteAsync(G($"distinte/{bozza.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(G($"distinte/{bozza.Id}"))).StatusCode);
    }

    [Fact]
    public async Task Materiale_e_distinta_vuota_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await NuovaAsync(await ArticoloAsync("M"))).StatusCode);
        var vuota = await BozzaAsync(await AssiemeAsync("A"));
        Assert.Equal(HttpStatusCode.BadRequest, (await AttivaAsync(vuota.Id)).StatusCode);
    }

    [Fact]
    public async Task Dove_e_usato_e_articolo_usato_solo_disattivabile()
    {
        var impianto = await AssiemeAsync("IMP");
        var batteria = await ArticoloAsync("BAT");
        var bozza = await SalvataAsync(await BozzaAsync(impianto), [Riga(batteria, 2), Riga(batteria, 1)]);

        var usi = await _c.GetFromJsonAsync<List<UtilizzoArticoloDto>>(G($"articoli/{batteria}/usato-in"), Json);
        var uso = Assert.Single(usi!);
        Assert.Equal((bozza.Id, "IMP", 3m, StatoDistinta.Bozza), (uso.DistintaId, uso.Codice, uso.Quantita, uso.Stato));

        Assert.Equal(HttpStatusCode.OK, (await _c.DeleteAsync(G($"articoli/{batteria}"))).StatusCode);
    }

    [Fact]
    public async Task Isolamento_tra_aziende_e_permessi()
    {
        var adminB = _d.AdminB();
        var diB = await ArticoloAsync("B", "Assieme", client: adminB, azienda: _d.AziendaB);
        var distintaB = await Leggi<DistintaDto>(await adminB.PostAsJsonAsync(
            Gestione(_d.AziendaB, $"articoli/{diB}/distinte"), new { }));
        var lavorazioneB = await _f.LeggiAsync(db => db.TipiLavorazione.IgnoreQueryFilters()
            .Where(x => x.AziendaId == _d.AziendaB).Select(x => x.Id).FirstAsync());
        var bozza = await BozzaAsync(await AssiemeAsync("A"));

        Assert.Equal(HttpStatusCode.BadRequest, (await SalvaAsync(bozza, [Riga(diB)])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SalvaAsync(bozza, [], [new { tipoLavorazioneId = lavorazioneB, minuti = 10 }])).StatusCode);

        foreach (var percorso in new[]
                 {
                     $"distinte/{distintaB.Id}", $"distinte/{distintaB.Id}/calcolo", $"articoli/{diB}/distinte",
                     $"articoli/{diB}/usato-in",
                 })
            Assert.Equal(HttpStatusCode.NotFound, (await _c.GetAsync(G(percorso))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AttivaAsync(distintaB.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _c.DeleteAsync(G($"distinte/{distintaB.Id}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await NuovaAsync(diB)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await adminB.GetAsync(Gestione(_d.AziendaA, $"distinte/{bozza.Id}"))).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await _d.OperatoreA().GetAsync(G($"distinte/{bozza.Id}"))).StatusCode);
    }
}
