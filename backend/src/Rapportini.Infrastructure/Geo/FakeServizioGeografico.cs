using System.Security.Cryptography;
using System.Text;
using Rapportini.Domain.Geo;

namespace Rapportini.Infrastructure.Geo;

/// <summary>
/// Servizio deterministico per sviluppo e test, senza chiamate esterne: le coordinate derivano dall'indirizzo,
/// la distanza è quella in linea d'aria × 1,25. Una via che contiene "inesistente" non viene trovata,
/// una che contiene "timeout" (o <see cref="NonDisponibile"/>) simula il servizio non raggiungibile.
/// </summary>
public sealed class FakeServizioGeografico : IServizioGeografico
{
    private int _chiamate;

    /// <summary>Numero di chiamate ricevute (geocodifiche + distanze).</summary>
    public int Chiamate => Volatile.Read(ref _chiamate);
    public bool NonDisponibile { get; set; }

    public Task<Coordinate?> GeocodificaAsync(IndirizzoPostale indirizzo, CancellationToken ct)
    {
        Interlocked.Increment(ref _chiamate);
        var via = indirizzo.Via.ToLowerInvariant();
        if (NonDisponibile || via.Contains("timeout"))
            throw new ServizioGeograficoNonDisponibileException("Servizio geografico simulato non disponibile");
        if (via.Contains("inesistente")) return Task.FromResult<Coordinate?>(null);

        var chiave = $"{indirizzo.Via}|{indirizzo.Cap}|{indirizzo.Comune}".Trim().ToLowerInvariant();
        var h = SHA256.HashData(Encoding.UTF8.GetBytes(chiave));
        // Nord Italia: lat 44–46, lon 8–12.
        var lat = 44m + Math.Round(BitConverter.ToUInt32(h, 0) / (decimal)uint.MaxValue * 2m, 6);
        var lon = 8m + Math.Round(BitConverter.ToUInt32(h, 4) / (decimal)uint.MaxValue * 4m, 6);
        return Task.FromResult<Coordinate?>(new Coordinate(lat, lon));
    }

    public Task<decimal?> DistanzaStradaleKmAsync(Coordinate da, Coordinate a, CancellationToken ct)
    {
        Interlocked.Increment(ref _chiamate);
        if (NonDisponibile) throw new ServizioGeograficoNonDisponibileException("Servizio geografico simulato non disponibile");
        return Task.FromResult<decimal?>(Math.Round(LineaDAriaKm(da, a) * 1.25m, 1, MidpointRounding.AwayFromZero));
    }

    public static decimal LineaDAriaKm(Coordinate da, Coordinate a)
    {
        static double Rad(decimal g) => (double)g * Math.PI / 180;
        var dLat = Rad(a.Latitudine - da.Latitudine);
        var dLon = Rad(a.Longitudine - da.Longitudine);
        var x = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(Rad(da.Latitudine)) * Math.Cos(Rad(a.Latitudine)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return (decimal)(6371 * 2 * Math.Atan2(Math.Sqrt(x), Math.Sqrt(1 - x)));
    }
}
