namespace Rapportini.Domain.Entita;

public enum StatoLavoroPianificato : short
{
    Pianificato = 1,
    Annullato = 2,
}

/// <summary>
/// Lavoro da fare presso un cliente in una data, assegnato a uno o più dipendenti. Non ha prezzi: gli importi nascono
/// solo con gli interventi che ciascun assegnato registra.
/// </summary>
public class LavoroPianificato : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public DateOnly Data { get; set; }
    /// <summary>null = giornata intera.</summary>
    public TimeOnly? OraInizio { get; set; }
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public int IndirizzoClienteId { get; set; }
    public IndirizzoCliente? IndirizzoCliente { get; set; }
    public string? Note { get; set; }
    /// <summary>Voce della lista lavori da cui nasce; null se pianificato direttamente.</summary>
    public int? LavoroDaFareId { get; set; }
    public LavoroDaFare? LavoroDaFare { get; set; }
    public StatoLavoroPianificato Stato { get; set; } = StatoLavoroPianificato.Pianificato;
    /// <summary>SEQUENCE iCalendar: cresce a ogni modifica salvata, così i calendari aggiornano l'evento.</summary>
    public int Sequenza { get; set; }
    public List<AssegnazioneLavoro> Assegnazioni { get; set; } = [];
    public List<AttivitaPrevista> Attivita { get; set; } = [];
    public int CreatoDaId { get; set; }
    public int ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Un dipendente assegnato a un lavoro; è svolto per lui quando ha un intervento collegato.</summary>
public class AssegnazioneLavoro : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int LavoroPianificatoId { get; set; }
    public LavoroPianificato? Lavoro { get; set; }
    public int DipendenteId { get; set; }
    public Dipendente? Dipendente { get; set; }
    public int? InterventoId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Attività prevista di un lavoro (riga figlia: l'azienda è quella del lavoro).</summary>
public class AttivitaPrevista : IConAudit
{
    public int Id { get; set; }
    public int LavoroPianificatoId { get; set; }
    public int TipoAttivitaId { get; set; }
    public TipoAttivita? TipoAttivita { get; set; }
    public int? Minuti { get; set; }
    public string? Descrizione { get; set; }
    public short Ordine { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
