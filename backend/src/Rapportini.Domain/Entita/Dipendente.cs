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
    /// <summary>Tariffa addebitata al cliente per un'ora di lavoro; obbligatoria se RegistraOre.</summary>
    public decimal? CostoOrario { get; set; }
    /// <summary>Costo aziendale orario: serve solo per la marginalità.</summary>
    public decimal? CostoInternoOrario { get; set; }
    /// <summary>Ore di lavoro al giorno: capienza giornaliera nella pianificazione (0 &lt; x &lt;= 24).</summary>
    public decimal OreGiornata { get; set; } = 8m;
    /// <summary>Il dipendente vuole il promemoria giornaliero (lo decide dal proprio profilo).</summary>
    public bool PromemoriaAttivi { get; set; } = true;
    /// <summary>Data (locale dell'azienda) dell'ultimo promemoria giornaliero: al massimo uno al giorno.</summary>
    public DateOnly? UltimoPromemoriaIl { get; set; }
    /// <summary>Segreto del feed iCalendar personale; null = nessun link attivo.</summary>
    public string? TokenCalendario { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
