using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Rapportini.Domain.Geo;

namespace Rapportini.Infrastructure.Geo;

/// <summary>Configurazione della sezione "Geo" e delle chiavi dei fornitori (segreti della piattaforma).</summary>
public sealed class OpzioniGeo
{
    public const string Google = "Google";
    public const string OpenRouteService = "OpenRouteService";
    public const string Fake = "Fake";

    /// <summary>Geo:Provider: Google (predefinito), OpenRouteService o Fake.</summary>
    public string Provider { get; set; } = Google;
    /// <summary>Google:MapsApiKey (variabile d'ambiente Google__MapsApiKey).</summary>
    public string? GoogleMapsApiKey { get; set; }
    /// <summary>OpenRouteService:ApiKey.</summary>
    public string? OpenRouteServiceApiKey { get; set; }

    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
}

/// <summary>
/// Google Maps Platform: Geocoding API e Routes API (computeRoutes, SKU Essentials: DRIVE senza traffico,
/// field mask sulla sola distanza). Nessun retry immediato: si ritenta al ricalcolo.
/// </summary>
public sealed class GoogleMapsServizioGeografico(HttpClient http, OpzioniGeo opzioni,
    ILogger<GoogleMapsServizioGeografico> log) : IServizioGeografico
{
    private static readonly HashSet<string> PrecisioneAccettata = ["ROOFTOP", "RANGE_INTERPOLATED", "GEOMETRIC_CENTER"];

    public async Task<Coordinate?> GeocodificaAsync(IndirizzoPostale indirizzo, CancellationToken ct)
    {
        var url = "https://maps.googleapis.com/maps/api/geocode/json?region=it&language=it&components=country:IT"
                  + $"&address={Uri.EscapeDataString(indirizzo.ToString())}&key={Uri.EscapeDataString(Chiave())}";
        var json = await InviaAsync(() => new HttpRequestMessage(HttpMethod.Get, url), ct);

        var stato = json.GetProperty("status").GetString();
        if (stato == "ZERO_RESULTS") return null;
        if (stato != "OK")
        {
            // OVER_QUERY_LIMIT, OVER_DAILY_LIMIT, REQUEST_DENIED, UNKNOWN_ERROR...
            log.LogWarning("Geocoding API: stato {Stato}", stato);
            throw new ServizioGeograficoNonDisponibileException($"Geocoding API: {stato}");
        }

        var r = json.GetProperty("results")[0].GetProperty("geometry");
        if (!PrecisioneAccettata.Contains(r.GetProperty("location_type").GetString() ?? "")) return null;
        var loc = r.GetProperty("location");
        return new Coordinate(Math.Round(loc.GetProperty("lat").GetDecimal(), 6), Math.Round(loc.GetProperty("lng").GetDecimal(), 6));
    }

    public async Task<decimal?> DistanzaStradaleKmAsync(Coordinate da, Coordinate a, CancellationToken ct)
    {
        var corpo = new
        {
            origin = Punto(da),
            destination = Punto(a),
            travelMode = "DRIVE",
            routingPreference = "TRAFFIC_UNAWARE",
        };
        var json = await InviaAsync(() =>
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "https://routes.googleapis.com/directions/v2:computeRoutes")
            {
                Content = JsonContent.Create(corpo),
            };
            req.Headers.Add("X-Goog-Api-Key", Chiave());
            req.Headers.Add("X-Goog-FieldMask", "routes.distanceMeters");
            return req;
        }, ct);

        if (!json.TryGetProperty("routes", out var routes) || routes.GetArrayLength() == 0) return null;
        var metri = routes[0].TryGetProperty("distanceMeters", out var m) ? m.GetDecimal() : 0m;
        return Math.Round(metri / 1000m, 1, MidpointRounding.AwayFromZero);
    }

    private static object Punto(Coordinate c) => new { location = new { latLng = new { latitude = c.Latitudine, longitude = c.Longitudine } } };

    private string Chiave() => string.IsNullOrWhiteSpace(opzioni.GoogleMapsApiKey)
        ? throw new ServizioGeograficoNonDisponibileException("Chiave Google Maps non configurata (Google__MapsApiKey)")
        : opzioni.GoogleMapsApiKey;

    private async Task<JsonElement> InviaAsync(Func<HttpRequestMessage> richiesta, CancellationToken ct)
    {
        try
        {
            using var req = richiesta();
            using var res = await http.SendAsync(req, ct);
            if (res.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden || !res.IsSuccessStatusCode)
            {
                log.LogWarning("Google Maps: HTTP {Stato} su {Url}", (int)res.StatusCode, req.RequestUri?.GetLeftPart(UriPartial.Path));
                throw new ServizioGeograficoNonDisponibileException($"Google Maps: HTTP {(int)res.StatusCode}");
            }
            return await res.Content.ReadFromJsonAsync<JsonElement>(ct);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException
                                      || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            log.LogWarning(e, "Google Maps non raggiungibile");
            throw new ServizioGeograficoNonDisponibileException("Google Maps non raggiungibile", e);
        }
    }
}
