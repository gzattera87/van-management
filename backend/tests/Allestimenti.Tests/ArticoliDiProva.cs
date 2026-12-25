using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Funzionalita;

namespace Allestimenti.Tests;

/// <summary>Helper unico per creare dall'API categorie e articoli: il codice lo assegna il sistema.</summary>
public static class ArticoliDiProva
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    { Converters = { new JsonStringEnumConverter() } };

    public static string Gestione(int azienda, string percorso) => $"/api/v1/aziende/{azienda}/gestione/{percorso}";

    public static async Task<T> Leggi<T>(this HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(Json))!;

    public static async Task<CategoriaArticoloDto> CategoriaAsync(this HttpClient c, int azienda, string nome, string prefisso,
        int? padre = null)
    {
        var r = await c.PostAsJsonAsync(Gestione(azienda, "categorie-articolo"), new { nome, prefisso, categoriaPadreId = padre });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await r.Leggi<CategoriaArticoloDto>();
    }

    public static object Corpo(string descrizione, int unita, int? categoria, decimal prezzo = 10m, decimal? costo = null,
        string tipo = "Materiale", int? aliquota = null, bool magazzino = false) => new
    {
        descrizione, tipo, unitaMisuraId = unita, prezzoListino = prezzo, costo, categoriaId = categoria,
        aliquotaIvaId = aliquota, gestitoAMagazzino = magazzino,
    };

    public static async Task<ArticoloDto> ArticoloAsync(this AppFactory f, HttpClient c, int azienda, int categoria,
        string descrizione, decimal prezzo = 10m, decimal? costo = null)
    {
        var r = await c.PostAsJsonAsync(Gestione(azienda, "articoli"),
            Corpo(descrizione, await f.UnitaIdAsync(azienda, "pz"), categoria, prezzo, costo));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await r.Leggi<ArticoloDto>();
    }

    /// <summary>Come un articolo creato prima della numerazione automatica, con un codice scritto a mano.</summary>
    public static Task ImpostaCodiceAsync(this AppFactory f, int articoloId, string codice) => f.SeedAsync(db => db.Articoli
        .IgnoreQueryFilters().Where(x => x.Id == articoloId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Codice, codice)));
}
