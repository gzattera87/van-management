namespace Allestimenti.Domain.Entita;

/// <summary>Account di accesso, globale (non appartiene a un'azienda).</summary>
public class Utente : IConAudit
{
    public int Id { get; set; }
    public string FirebaseUid { get; set; } = "";
    public string Email { get; set; } = "";
    public string? NomeVisualizzato { get; set; }
    public bool GestorePiattaforma { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
