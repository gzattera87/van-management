namespace Rapportini.Domain.Entita;

/// <summary>
/// Dispositivo su cui l'utente riceve le notifiche push (token Firebase Cloud Messaging). Appartiene all'Utente, non a
/// un'azienda: un telefono riceve i promemoria di tutte le aziende in cui l'utente lavora.
/// </summary>
public class DispositivoNotifiche : IConAudit
{
    public int Id { get; set; }
    public int UtenteId { get; set; }
    public Utente? Utente { get; set; }
    public string TokenFcm { get; set; } = "";
    public string? UserAgent { get; set; }
    /// <summary>Ultima registrazione del token dall'app: i dispositivi abbandonati si riconoscono da qui.</summary>
    public DateTimeOffset UltimoUsoIl { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
