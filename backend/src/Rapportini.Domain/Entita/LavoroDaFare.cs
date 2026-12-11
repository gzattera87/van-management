namespace Rapportini.Domain.Entita;

/// <summary>
/// Voce della lista lavori: un lavoro "da fare" presso un cliente, con la stima in ore-persona. Le ore già pianificate
/// e lo stato non si salvano: si derivano dai lavori pianificati collegati e da <see cref="Chiuso"/>.
/// </summary>
public class LavoroDaFare : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int TipoAttivitaId { get; set; }
    public TipoAttivita? TipoAttivita { get; set; }
    public string Descrizione { get; set; } = "";
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public int IndirizzoClienteId { get; set; }
    public IndirizzoCliente? IndirizzoCliente { get; set; }
    public int? DipendentePreferitoId { get; set; }
    public Dipendente? DipendentePreferito { get; set; }
    /// <summary>Stima in minuti-persona.</summary>
    public int StimaMinuti { get; set; }
    public DateOnly? NonPrimaDel { get; set; }
    public DateOnly? EntroIl { get; set; }
    public string? Note { get; set; }
    public bool Chiuso { get; set; }
    public DateTimeOffset? ChiusoIl { get; set; }
    /// <summary>Riaperta a mano: ignora la chiusura dalle ore registrate finché non viene richiusa a mano.</summary>
    public bool Riaperta { get; set; }
    public int CreatoDaId { get; set; }
    public int ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
