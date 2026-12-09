namespace Rapportini.Domain.Entita;

/// <summary>Persona dentro un'azienda, collegata (per email) a un Utente.</summary>
public class Dipendente : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public Azienda? Azienda { get; set; }
    public int? UtenteId { get; set; }
    public Utente? Utente { get; set; }
    public string Nome { get; set; } = "";
    public string Cognome { get; set; } = "";
    /// <summary>Sempre minuscola: il confronto è case-insensitive.</summary>
    public string Email { get; set; } = "";
    public RuoloDipendente Ruolo { get; set; }
    public bool RegistraOre { get; set; } = true;
    public bool Attivo { get; set; } = true;
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
