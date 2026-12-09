namespace Rapportini.Domain.Entita;

public enum TipoAssenza : short
{
    Ferie = 1,
    Permesso = 2,
    Malattia = 3,
    /// <summary>Giornata (o ore) di lavoro all'aperto persa per il tempo.</summary>
    Maltempo = 4,
    Infortunio = 5,
    Altro = 6,
}

/// <summary>
/// Giornata o ore non lavorate di un dipendente in una data: serve al prospetto per le paghe e a non segnalare come
/// "giorno senza ore" chi era assente. Una giornata intera vale <see cref="Azienda.OreGiornata"/> ore.
/// </summary>
public class Assenza : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int DipendenteId { get; set; }
    public Dipendente? Dipendente { get; set; }
    public DateOnly Data { get; set; }
    public TipoAssenza Tipo { get; set; }
    public bool GiornataIntera { get; set; }
    /// <summary>Solo per le assenze a ore (null se <see cref="GiornataIntera"/>).</summary>
    public int? Minuti { get; set; }
    public string? Note { get; set; }

    public int CreatoDaId { get; set; }
    public int ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }

    /// <summary>Minuti che l'assenza vale nel prospetto: la giornata intera vale le ore giornaliere dell'azienda.</summary>
    public int MinutiEffettivi(decimal oreGiornata) => GiornataIntera ? Azienda.MinutiGiornata(oreGiornata) : Minuti ?? 0;
}
