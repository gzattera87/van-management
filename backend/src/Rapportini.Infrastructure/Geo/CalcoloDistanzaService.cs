using Microsoft.Extensions.Logging;
using Rapportini.Domain.Entita;
using Rapportini.Domain.Geo;

namespace Rapportini.Infrastructure.Geo;

/// <summary>
/// Coordinate e distanza dalla sede di un indirizzo. Non salva: aggiorna l'entità, il chiamante fa SaveChanges.
/// Una distanza Manuale non viene mai sovrascritta (le coordinate sì, se l'indirizzo cambia).
/// </summary>
public sealed class CalcoloDistanzaService(IServizioGeografico geo, TimeProvider clock, ILogger<CalcoloDistanzaService> log)
{
    /// <summary>Vero se via, CAP, comune o provincia sono diversi: solo allora serve una nuova geocodifica.</summary>
    public static bool IndirizzoCambiato(IndirizzoCliente i, string via, string cap, string comune, string provincia)
        => !Uguale(i.Via, via) || !Uguale(i.Cap, cap) || !Uguale(i.Comune, comune) || !Uguale(i.Provincia, provincia);

    private static bool Uguale(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Indirizzo nuovo o modificato: le coordinate e la distanza precedenti non valgono più.</summary>
    public static void Invalida(IndirizzoCliente i)
    {
        i.Latitudine = i.Longitudine = null;
        if (i.StatoDistanza == StatoDistanza.Manuale) return;
        i.DistanzaKm = null;
        i.DistanzaCalcolataIl = null;
        i.StatoDistanza = StatoDistanza.DaCalcolare;
    }

    /// <summary>
    /// Geocodifica (se <paramref name="geocodifica"/> o mancano le coordinate) e calcola la distanza dalla sede.
    /// </summary>
    /// <returns><c>false</c> se il servizio non era raggiungibile (l'indirizzo resta DaCalcolare).</returns>
    public async Task<bool> CalcolaAsync(IndirizzoCliente i, Azienda azienda, bool geocodifica, CancellationToken ct)
    {
        try
        {
            if (geocodifica || i.Latitudine is null || i.Longitudine is null)
            {
                var c = await geo.GeocodificaAsync(new IndirizzoPostale(i.Via, i.Cap, i.Comune, i.Provincia), ct);
                i.Latitudine = c?.Latitudine;
                i.Longitudine = c?.Longitudine;
                if (c is null)
                {
                    Imposta(i, StatoDistanza.NonTrovato, null);
                    return true;
                }
            }

            if (i.StatoDistanza == StatoDistanza.Manuale) return true;
            if (Sede(azienda) is not { } sede)
            {
                // Senza sede la distanza resta da calcolare: la calcolerà il ricalcolo dopo il salvataggio della sede.
                i.StatoDistanza = StatoDistanza.DaCalcolare;
                return true;
            }

            var km = await geo.DistanzaStradaleKmAsync(sede, new Coordinate(i.Latitudine!.Value, i.Longitudine!.Value), ct);
            Imposta(i, km is null ? StatoDistanza.NonTrovato : StatoDistanza.Calcolata, km);
            return true;
        }
        catch (ServizioGeograficoNonDisponibileException e)
        {
            log.LogWarning("Distanza dell'indirizzo {Id} non calcolata: {Motivo}", i.Id, e.Message);
            if (i.StatoDistanza != StatoDistanza.Manuale) i.StatoDistanza = StatoDistanza.DaCalcolare;
            return false;
        }
    }

    /// <summary>Geocodifica la sede; <c>null</c> se non trovata.</summary>
    /// <exception cref="ServizioGeograficoNonDisponibileException"/>
    public Task<Coordinate?> GeocodificaSedeAsync(Azienda a, CancellationToken ct)
        => geo.GeocodificaAsync(new IndirizzoPostale(a.SedeVia!, a.SedeCap!, a.SedeComune!, a.SedeProvincia!), ct);

    public static Coordinate? Sede(Azienda a)
        => a is { SedeLatitudine: { } lat, SedeLongitudine: { } lon } ? new Coordinate(lat, lon) : null;

    private void Imposta(IndirizzoCliente i, StatoDistanza stato, decimal? km)
    {
        if (i.StatoDistanza == StatoDistanza.Manuale) return;
        i.StatoDistanza = stato;
        i.DistanzaKm = km;
        i.DistanzaCalcolataIl = AlMicrosecondo(clock.GetUtcNow());
    }

    /// <summary>timestamptz ha la precisione del microsecondo: la risposta mostra lo stesso valore salvato.</summary>
    public static DateTimeOffset AlMicrosecondo(DateTimeOffset t) => t.AddTicks(-(t.Ticks % 10));
}
