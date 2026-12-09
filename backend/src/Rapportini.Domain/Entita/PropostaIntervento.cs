namespace Rapportini.Domain.Entita;

public enum StatoProposta : short
{
    InAttesa = 1,
    Confermata = 2,
    Ignorata = 3,
}

/// <summary>
/// Lavoro di squadra: chi registra un intervento indica un collega presente, che riceve la proposta di registrare lo
/// stesso lavoro. La proposta non copia nulla: alla conferma si leggono attività e durate dell'intervento d'origine
/// (eliminato quello, le proposte spariscono a cascata). Ognuno resta l'unico autore dei propri interventi.
/// </summary>
public class PropostaIntervento : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int InterventoOrigineId { get; set; }
    public Intervento? InterventoOrigine { get; set; }
    public int DestinatarioId { get; set; }
    public Dipendente? Destinatario { get; set; }
    public StatoProposta Stato { get; set; } = StatoProposta.InAttesa;
    /// <summary>Intervento creato dalla conferma; resta del destinatario anche se l'origine viene eliminata.</summary>
    public int? InterventoCreatoId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
