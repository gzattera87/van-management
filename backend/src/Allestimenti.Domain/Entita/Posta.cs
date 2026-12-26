namespace Allestimenti.Domain.Entita;

public enum ProviderPosta : short { Gmail = 1, Microsoft365 = 2 }

/// <summary>Casella da cui l'azienda spedisce, via SMTP. Una sola per azienda.</summary>
public class ImpostazioniPosta : IDiAzienda, IConAudit, IConAutore
{
    public static readonly int[] PorteAmmesse = [587, 465];

    public int Id { get; set; }
    public int AziendaId { get; set; }
    public ProviderPosta Provider { get; set; }
    public string Server { get; set; } = "";
    public int Porta { get; set; }
    public string Utente { get; set; } = "";
    /// <summary>Cifrata: non esce mai dall'API.</summary>
    public byte[] PasswordCifrata { get; set; } = [];
    public string Mittente { get; set; } = "";
    public string? NomeMittente { get; set; }
    /// <summary>Riceve copia nascosta di ogni preventivo spedito.</summary>
    public string? Ccn { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Invio riuscito di un preventivo; non si modifica né si elimina. <see cref="CreatoIl"/> è il momento dell'invio.</summary>
public class InvioPreventivo : IConAudit, IConAutore
{
    public int Id { get; set; }
    public int PreventivoId { get; set; }
    public string Destinatario { get; set; } = "";
    public string Oggetto { get; set; } = "";
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
