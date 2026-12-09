namespace Rapportini.Domain.Geo;

public sealed record Coordinate(decimal Latitudine, decimal Longitudine);

public sealed record IndirizzoPostale(string Via, string Cap, string Comune, string Provincia)
{
    public override string ToString() => $"{Via}, {Cap} {Comune} ({Provincia}), Italia";
}

/// <summary>
/// Geocodifica e distanze stradali (servizio esterno, a consumo). Si chiama solo quando un indirizzo cambia
/// o su richiesta esplicita, mai durante l'inserimento degli interventi o i report.
/// </summary>
public interface IServizioGeografico
{
    /// <returns>Le coordinate, o <c>null</c> se l'indirizzo non è stato trovato con precisione sufficiente.</returns>
    /// <exception cref="ServizioGeograficoNonDisponibileException">Timeout, quota esaurita o errore del servizio.</exception>
    Task<Coordinate?> GeocodificaAsync(IndirizzoPostale indirizzo, CancellationToken ct);

    /// <returns>Km di strada in auto (sola andata, un decimale), o <c>null</c> se non esiste un percorso.</returns>
    /// <exception cref="ServizioGeograficoNonDisponibileException">Timeout, quota esaurita o errore del servizio.</exception>
    Task<decimal?> DistanzaStradaleKmAsync(Coordinate da, Coordinate a, CancellationToken ct);
}

/// <summary>Il servizio non ha risposto: si ritenta al prossimo ricalcolo, l'indirizzo resta "Da calcolare".</summary>
public sealed class ServizioGeograficoNonDisponibileException(string messaggio, Exception? interna = null)
    : Exception(messaggio, interna);
