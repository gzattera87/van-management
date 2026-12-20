namespace Allestimenti.Domain.Entita;

public enum StatoDistinta : short { Bozza = 1, Attiva = 2, Archiviata = 3 }

/// <summary>Distinta base di un articolo Assieme. Solo la bozza si modifica.</summary>
public class DistintaBase : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int ArticoloId { get; set; }
    public short Versione { get; set; }
    public StatoDistinta Stato { get; set; } = StatoDistinta.Bozza;
    public string? Note { get; set; }
    public DateTimeOffset? AttivataIl { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<RigaDistinta> Righe { get; set; } = [];
    public List<FaseDistinta> Fasi { get; set; } = [];
}

/// <summary>Materiale (o sottoassieme) di una distinta: l'azienda è quella della distinta.</summary>
public class RigaDistinta : IConAudit
{
    public int Id { get; set; }
    public int DistintaBaseId { get; set; }
    public int ArticoloId { get; set; }
    public decimal Quantita { get; set; }
    public decimal ScartoPercento { get; set; }
    public string? Note { get; set; }
    public short Ordine { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Fase di lavoro di una distinta.</summary>
public class FaseDistinta : IConAudit
{
    public int Id { get; set; }
    public int DistintaBaseId { get; set; }
    public int TipoLavorazioneId { get; set; }
    public string? Descrizione { get; set; }
    public int Minuti { get; set; }
    public short Ordine { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
