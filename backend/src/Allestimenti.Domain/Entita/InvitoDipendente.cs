namespace Allestimenti.Domain.Entita;

/// <summary>Invito personale (link o QR code) che collega un account a un dipendente già censito.</summary>
public class InvitoDipendente : IDiAzienda, IConAudit
{
    public const int LunghezzaCodice = 32;
    public static readonly TimeSpan Validita = TimeSpan.FromDays(7);

    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int DipendenteId { get; set; }
    public Dipendente? Dipendente { get; set; }
    /// <summary>Segreto del link: casuale, unico, mai riusato.</summary>
    public string Codice { get; set; } = "";
    public DateTimeOffset ScadeIl { get; set; }
    public DateTimeOffset? UsatoIl { get; set; }
    public int? UsatoDaUtenteId { get; set; }
    public DateTimeOffset? RevocatoIl { get; set; }
    /// <summary>L'Amministratore che ha generato l'invito.</summary>
    public int CreatoDaId { get; set; }
    public Dipendente? CreatoDa { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }

    /// <summary>Non usato, non revocato e non scaduto (lo stato di dipendente e azienda si controlla a parte).</summary>
    public bool Valido(DateTimeOffset adesso) => UsatoIl is null && RevocatoIl is null && ScadeIl > adesso;
}
