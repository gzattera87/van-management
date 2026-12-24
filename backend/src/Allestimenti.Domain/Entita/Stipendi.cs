namespace Allestimenti.Domain.Entita;

public enum TipoCompenso : short { Ordinario = 1, Tredicesima = 2, Quattordicesima = 3, Altro = 4 }

/// <summary>
/// Quanto il consulente comunica per un dipendente in un mese: l'app non calcola paghe. Dato personale e riservato
/// all'Amministratore: senza documenti collegati, si elimina davvero.
/// </summary>
public class CompensoMensile : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int DipendenteId { get; set; }
    public short Anno { get; set; }
    public short Mese { get; set; }
    public TipoCompenso Tipo { get; set; }
    /// <summary>Da pagare al dipendente.</summary>
    public decimal Netto { get; set; }
    public decimal? Lordo { get; set; }
    /// <summary>Null finché il consulente non lo comunica: il compenso è incompleto.</summary>
    public decimal? CostoAzienda { get; set; }
    /// <summary>Null = da pagare.</summary>
    public DateOnly? PagatoIl { get; set; }
    public string? Note { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
