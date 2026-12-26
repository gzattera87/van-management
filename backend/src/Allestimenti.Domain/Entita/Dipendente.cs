namespace Allestimenti.Domain.Entita;

/// <summary>Come è pagata la persona; cosa può fare lo dice il <see cref="RuoloDipendente"/>.</summary>
public enum RapportoPersona : short
{
    /// <summary>Assunto: stipendi, prospetto per il consulente, ferie e permessi.</summary>
    Dipendente = 1,
    /// <summary>Professionista a partita IVA: fattura come il fornitore a cui è collegato.</summary>
    Collaboratore = 2,
}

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
    public RapportoPersona Rapporto { get; set; } = RapportoPersona.Dipendente;
    /// <summary>Il fornitore che fattura per un collaboratore; null per un dipendente.</summary>
    public int? SoggettoId { get; set; }
    public Soggetto? Soggetto { get; set; }
    public bool RegistraOre { get; set; } = true;
    public bool Attivo { get; set; } = true;
    /// <summary>Ore di lavoro al giorno (0 &lt; x &lt;= 24).</summary>
    public decimal OreGiornata { get; set; } = 8m;
    /// <summary>Ricorda di registrare le ore; ciascuno può spegnerlo.</summary>
    public bool PromemoriaAttivi { get; set; } = true;
    /// <summary>Giorno dell'ultimo promemoria inviato: al più uno al giorno.</summary>
    public DateOnly? UltimoPromemoriaIl { get; set; }
    /// <summary>Segreto del link al calendario personale; rigenerarlo revoca il precedente.</summary>
    public string? TokenCalendario { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
