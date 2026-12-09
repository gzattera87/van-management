using Rapportini.Domain.Geo;
using Rapportini.Infrastructure.Geo;

namespace Rapportini.Api.Funzionalita;

public static class GeoServiceCollectionExtensions
{
    /// <summary>Sceglie l'implementazione di <see cref="IServizioGeografico"/> da Geo:Provider.</summary>
    public static IServiceCollection AddServizioGeografico(this IServiceCollection s, IConfiguration cfg)
    {
        var opzioni = new OpzioniGeo
        {
            Provider = cfg["Geo:Provider"] is { Length: > 0 } p ? p : OpzioniGeo.Google,
            GoogleMapsApiKey = cfg["Google:MapsApiKey"],
            OpenRouteServiceApiKey = cfg["OpenRouteService:ApiKey"],
        };
        s.AddSingleton(opzioni);
        s.AddScoped<CalcoloDistanzaService>();

        switch (opzioni.Provider)
        {
            case OpzioniGeo.Fake:
                s.AddSingleton<FakeServizioGeografico>();
                s.AddSingleton<IServizioGeografico>(sp => sp.GetRequiredService<FakeServizioGeografico>());
                break;
            case OpzioniGeo.OpenRouteService:
                s.AddHttpClient<IServizioGeografico, OpenRouteServiceServizioGeografico>(h => h.Timeout = OpzioniGeo.Timeout);
                break;
            case OpzioniGeo.Google:
                s.AddHttpClient<IServizioGeografico, GoogleMapsServizioGeografico>(h => h.Timeout = OpzioniGeo.Timeout);
                break;
            default:
                throw new InvalidOperationException($"Geo:Provider non valido: {opzioni.Provider} (Google, OpenRouteService, Fake)");
        }
        return s;
    }
}
