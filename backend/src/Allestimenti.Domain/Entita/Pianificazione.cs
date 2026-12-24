namespace Allestimenti.Domain.Entita;

/// <summary>Una persona, un giorno, una fase. Una squadra sono più righe.</summary>
public class LavoroPianificato : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int FaseId { get; set; }
    public int DipendenteId { get; set; }
    public DateOnly Data { get; set; }
    /// <summary>Null = nessun orario preciso.</summary>
    public TimeOnly? OraInizio { get; set; }
    public int Minuti { get; set; }
    public string? Note { get; set; }
    /// <summary>SEQUENCE iCalendar: cresce a ogni modifica, così i calendari aggiornano l'evento.</summary>
    public int Sequenza { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>
/// Dispositivo su cui l'utente riceve le notifiche (token Firebase Cloud Messaging). È dell'Utente, non di un'azienda:
/// un telefono riceve le notifiche di tutte le aziende in cui l'utente lavora.
/// </summary>
public class DispositivoNotifiche : IConAudit
{
    public int Id { get; set; }
    public int UtenteId { get; set; }
    public string TokenFcm { get; set; } = "";
    public string? UserAgent { get; set; }
    public DateTimeOffset UltimoUsoIl { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
