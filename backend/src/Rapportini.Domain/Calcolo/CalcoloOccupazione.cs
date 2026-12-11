using Rapportini.Domain.Entita;

namespace Rapportini.Domain.Calcolo;

/// <summary>Lavoro di un dipendente in un giorno, come entra nell'occupazione.</summary>
/// <param name="MinutiPrevisti">Somma delle durate previste; null se nessuna attività ha durata.</param>
public sealed record LavoroDaOccupare(TimeOnly? OraInizio, int? MinutiPrevisti, bool Annullato = false);

/// <summary>Assenza di un dipendente in un giorno: a giornata intera oppure a ore.</summary>
public sealed record AssenzaDaOccupare(bool GiornataIntera, int? Minuti);

/// <summary>Occupazione di un dipendente in un giorno.</summary>
/// <param name="Stima">Almeno un lavoro senza durate previste: il valore è stimato.</param>
public sealed record OccupazioneGiorno(int MinutiPianificati, int MinutiCapienza, bool Stima, bool AssenteGiornata,
    int MinutiAssenza);

/// <summary>
/// Ore pianificate e capienza di un dipendente in un giorno, per la pianificazione. La capienza nasce dalle ore di
/// lavoro al giorno del dipendente (non dalle ore giornaliere dell'azienda, che valgono solo nel prospetto ore).
/// </summary>
public static class CalcoloOccupazione
{
    /// <summary>Valore convenzionale di un lavoro con ora ma senza durate (come nel feed iCalendar).</summary>
    public const int MinutiLavoroConOraSenzaDurata = 60;

    public static OccupazioneGiorno Calcola(decimal oreGiornataDipendente, IEnumerable<AssenzaDaOccupare> assenze,
        IEnumerable<LavoroDaOccupare> lavori)
    {
        var capienzaPiena = Azienda.MinutiGiornata(oreGiornataDipendente);
        var elencoAssenze = assenze.ToList();
        var assenteGiornata = elencoAssenze.Any(a => a.GiornataIntera);
        var minutiAssenza = assenteGiornata ? capienzaPiena : elencoAssenze.Sum(a => a.Minuti ?? 0);
        var capienza = Math.Max(0, capienzaPiena - minutiAssenza);

        var attivi = lavori.Where(l => !l.Annullato).ToList();
        var conDurata = attivi.Where(l => l.MinutiPrevisti is not null).Sum(l => l.MinutiPrevisti!.Value);
        var conOraSenza = MinutiLavoroConOraSenzaDurata * attivi.Count(l => l is { MinutiPrevisti: null, OraInizio: not null });
        var giornataSenza = attivi.Count(l => l is { MinutiPrevisti: null, OraInizio: null });

        var pianificati = conDurata + conOraSenza;
        if (giornataSenza > 0)
            // Riempie la capienza residua una sola volta; senza capienza (es. ferie) vale la giornata piena, così il
            // conflitto "assente ma con un lavoro" risulta oltre la capienza invece di sparire come 0/0.
            pianificati += capienza == 0 ? capienzaPiena : Math.Max(0, capienza - pianificati);

        return new OccupazioneGiorno(pianificati, capienza, conOraSenza > 0 || giornataSenza > 0, assenteGiornata,
            minutiAssenza);
    }
}
