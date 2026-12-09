using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Rapportini.Domain.Geo;

namespace Rapportini.Infrastructure.Geo;

/// <summary>
/// Alternativa senza fatturazione Google: openrouteservice (piano Standard gratuito, limiti giornalieri).
/// Geocodifica accettata solo con confidenza alta su un indirizzo o una via.
/// </summary>
public sealed class OpenRouteServiceServizioGeografico(HttpClient http, OpzioniGeo opzioni,
    ILogger<OpenRouteServiceServizioGeografico> log) : IServizioGeografico
{
    private const decimal ConfidenzaMinima = 0.8m;
    private static readonly HashSet<string> LivelliAccettati = ["address", "street", "venue"];

    public async Task<Coordinate?> GeocodificaAsync(IndirizzoPostale indirizzo, CancellationToken ct)
    {
        var url = "https://api.openrouteservice.org/geocode/search?boundary.country=IT&size=1"
                  + $"&text={Uri.EscapeDataString(indirizzo.ToString())}&api_key={Uri.EscapeDataString(Chiave())}";
        var json = await InviaAsync(() => new HttpRequestMessage(HttpMethod.Get, url), ct);

        var features = json.GetProperty("features");
        if (features.GetArrayLength() == 0) return null;
        var f = features[0];
        var p = f.GetProperty("properties");
        var confidenza = p.TryGetProperty("confidence", out var c) ? c.GetDecimal() : 0m;
        var livello = p.TryGetProperty("layer", out var l) ? l.GetString() ?? "" : "";
        if (confidenza < ConfidenzaMinima || !LivelliAccettati.Contains(livello)) return null;

        var coord = f.GetProperty("geometry").GetProperty("coordinates"); // [lon, lat]
        return new Coordinate(Math.Round(coord[1].GetDecimal(), 6), Math.Round(coord[0].GetDecimal(), 6));
    }

    public async Task<decimal?> DistanzaStradaleKmAsync(Coordinate da, Coordinate a, CancellationToken ct)
    {
        var corpo = new { coordinates = new[] { new[] { da.Longitudine, da.Latitudine }, new[] { a.Longitudine, a.Latitudine } } };
        var json = await InviaAsync(() =>
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "https://api.openrouteservice.org/v2/directions/driving-car")
            {
                Content = JsonContent.Create(corpo),
            };
            req.Headers.TryAddWithoutValidation("Authorization", Chiave());
            return req;
        }, ct, percorsoNonTrovatoNull: true);

        if (json.ValueKind == JsonValueKind.Undefined
            || !json.TryGetProperty("routes", out var routes) || routes.GetArrayLength() == 0) return null;
        var metri = routes[0].GetProperty("summary").TryGetProperty("distance", out var d) ? d.GetDecimal() : 0m;
        return Math.Round(metri / 1000m, 1, MidpointRounding.AwayFromZero);
    }

    private string Chiave() => string.IsNullOrWhiteSpace(opzioni.OpenRouteServiceApiKey)
        ? throw new ServizioGeograficoNonDisponibileException("Chiave openrouteservice non configurata (OpenRouteService__ApiKey)")
        : opzioni.OpenRouteServiceApiKey;

    /// <param name="percorsoNonTrovatoNull">HTTP 404 (nessun percorso tra i punti) → risultato vuoto invece di errore.</param>
    private async Task<JsonElement> InviaAsync(Func<HttpRequestMessage> richiesta, CancellationToken ct,
        bool percorsoNonTrovatoNull = false)
    {
        try
        {
            using var req = richiesta();
            using var res = await http.SendAsync(req, ct);
            if (percorsoNonTrovatoNull && res.StatusCode == System.Net.HttpStatusCode.NotFound) return default;
            if (!res.IsSuccessStatusCode)
            {
                log.LogWarning("openrouteservice: HTTP {Stato} su {Url}", (int)res.StatusCode, req.RequestUri?.GetLeftPart(UriPartial.Path));
                throw new ServizioGeograficoNonDisponibileException($"openrouteservice: HTTP {(int)res.StatusCode}");
            }
            return await res.Content.ReadFromJsonAsync<JsonElement>(ct);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException
                                      || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            log.LogWarning(e, "openrouteservice non raggiungibile");
            throw new ServizioGeograficoNonDisponibileException("openrouteservice non raggiungibile", e);
        }
    }
}
