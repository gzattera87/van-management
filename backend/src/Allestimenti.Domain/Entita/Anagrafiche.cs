namespace Allestimenti.Domain.Entita;

/// <summary>
/// Unità di misura dell'azienda. Quella di sistema (ore) esiste in ogni azienda e non si modifica.
/// </summary>
public class UnitaMisura : IDiAzienda, IConAudit
{
    public const string SiglaOre = "h";

    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Sigla { get; set; } = "";
    public string? Descrizione { get; set; }
    public short Ordine { get; set; }
    /// <summary>Decimali ammessi nelle quantità (0..3).</summary>
    public short Decimali { get; set; }
    public bool Sistema { get; set; }
    public bool Attivo { get; set; } = true;
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
