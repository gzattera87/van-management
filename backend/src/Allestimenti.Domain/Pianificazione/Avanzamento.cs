using Allestimenti.Domain.Entita;

namespace Allestimenti.Domain.Pianificazione;

/// <summary>Quanto di una fase resta da pianificare, e le sue date effettive.</summary>
public static class Avanzamento
{
    /// <param name="registrati">Minuti delle ore registrate sulla fase.</param>
    /// <param name="pianificati">Minuti dei lavori da oggi in poi senza ore collegate.</param>
    public static int Residui(int previsti, StatoFase stato, int registrati, int pianificati)
        => stato == StatoFase.Fatta ? 0 : Math.Max(0, previsti - registrati - pianificati);

    public static DateOnly? Scadenza(DateOnly? entroIl, DateOnly? consegnaPrevista) => entroIl ?? consegnaPrevista;

    /// <summary>
    /// Il maggiore tra il "non prima del" e l'arrivo del veicolo. Null se il veicolo non ha una data di arrivo, né
    /// prevista né reale.
    /// </summary>
    public static DateOnly? Inizio(DateOnly? nonPrimaDel, DateOnly? arrivatoIl, DateOnly? arrivoPrevisto)
    {
        if ((arrivatoIl ?? arrivoPrevisto) is not { } arrivo) return null;
        return nonPrimaDel > arrivo ? nonPrimaDel : arrivo;
    }
}
