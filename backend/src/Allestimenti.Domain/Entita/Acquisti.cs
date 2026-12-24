namespace Allestimenti.Domain.Entita;

/// <summary>"Ricevuto in parte" non è uno stato salvato: si ricava dagli arrivi.</summary>
public enum StatoOrdine : short { Bozza = 1, Inviato = 2, Chiuso = 3, Annullato = 4 }

/// <summary>Ordine a un fornitore: si modifica solo in bozza.</summary>
public class OrdineFornitore : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public short Anno { get; set; }
    public int Numero { get; set; }
    public int FornitoreId { get; set; }
    public StatoOrdine Stato { get; set; } = StatoOrdine.Bozza;
    public DateOnly Data { get; set; }
    public DateOnly? ConsegnaPrevista { get; set; }
    public string? Note { get; set; }
    /// <summary>IVA esclusa.</summary>
    public decimal Totale { get; set; }
    /// <summary>Percorso del PDF conservato nell'archivio.</summary>
    public string? ChiavePdf { get; set; }
    public DateTimeOffset? InviatoIl { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<RigaOrdineFornitore> Righe { get; set; } = [];
}

/// <summary>Riga con i valori copiati al momento della scelta; l'azienda è quella dell'ordine.</summary>
public class RigaOrdineFornitore : IConAudit
{
    public int Id { get; set; }
    public int OrdineId { get; set; }
    /// <summary>Null per una riga libera.</summary>
    public int? ArticoloId { get; set; }
    public int? CommessaId { get; set; }
    public string? CodiceFornitore { get; set; }
    public string Descrizione { get; set; } = "";
    public string? UnitaMisura { get; set; }
    public decimal Quantita { get; set; }
    public decimal PrezzoUnitario { get; set; }
    public decimal ScontoPercento { get; set; }
    public decimal Importo { get; set; }
    public short Ordine { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Merce arrivata: non si modifica, si annulla stornando ciò che ha generato.</summary>
public class ArrivoMerce : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int OrdineId { get; set; }
    public DateOnly Data { get; set; }
    public string? RiferimentoDdt { get; set; }
    public bool Annullato { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<RigaArrivo> Righe { get; set; } = [];
}

public class RigaArrivo : IConAudit
{
    public int Id { get; set; }
    public int ArrivoId { get; set; }
    public int RigaOrdineId { get; set; }
    public decimal Quantita { get; set; }
    /// <summary>Netto di sconto.</summary>
    public decimal CostoUnitario { get; set; }
    /// <summary>Il carico generato, per gli articoli gestiti a magazzino.</summary>
    public int? MovimentoId { get; set; }
    /// <summary>Il costo di acquisto diretto generato, per il resto se legato a una commessa.</summary>
    public int? CostoCommessaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
