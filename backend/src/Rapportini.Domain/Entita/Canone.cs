namespace Rapportini.Domain.Entita;

/// <summary>
/// Contratto di canone mensile di un cliente: importo fisso, periodo di validità (mesi interi) e cosa comprende. Per un
/// cliente i periodi non si sovrappongono (vincolo EXCLUDE nel database).
/// </summary>
public class ContrattoCanone : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public decimal ImportoMensile { get; set; }
    /// <summary>Primo giorno del primo mese di validità.</summary>
    public DateOnly Dal { get; set; }
    /// <summary>Ultimo giorno dell'ultimo mese di validità; null = a tempo indeterminato.</summary>
    public DateOnly? Al { get; set; }
    public bool ComprendeTrasferte { get; set; } = true;
    public bool ComprendeAttrezzature { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }

    public List<ContrattoCanoneAttivita> Attivita { get; set; } = [];

    /// <summary>Il contratto vale nel mese che inizia il <paramref name="dal"/> e finisce il <paramref name="al"/>.</summary>
    public bool ValeNel(DateOnly dal, DateOnly al) => Dal <= al && (Al is null || Al >= dal);
}

/// <summary>Attività compresa nel canone; eredita l'azienda dal contratto.</summary>
public class ContrattoCanoneAttivita
{
    public int Id { get; set; }
    public int ContrattoCanoneId { get; set; }
    public int TipoAttivitaId { get; set; }
    public TipoAttivita? TipoAttivita { get; set; }
}
