namespace Allestimenti.Domain.Entita;

public enum TipoMovimento : short { Carico = 1, Prelievo = 2, Reso = 3, Rettifica = 4, Storno = 5 }

/// <summary>Variazione di giacenza: si inserisce soltanto. Un errore si corregge con uno storno.</summary>
public class MovimentoMagazzino : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int ArticoloId { get; set; }
    public TipoMovimento Tipo { get; set; }
    public DateOnly Data { get; set; }
    /// <summary>Con segno: positiva se entra.</summary>
    public decimal Quantita { get; set; }
    /// <summary>Null = sconosciuto, diverso da 0.</summary>
    public decimal? CostoUnitario { get; set; }
    /// <summary>Quantità × costo unitario, con segno; null se manca il costo.</summary>
    public decimal? Valore { get; set; }
    public int? CommessaId { get; set; }
    /// <summary>Solo per lo storno: il movimento annullato.</summary>
    public int? StornoDiId { get; set; }
    /// <summary>Fotografia dopo il movimento: serve al valore del magazzino a una data.</summary>
    public decimal? CostoMedioDopo { get; set; }
    public decimal GiacenzaDopo { get; set; }
    public string? Causale { get; set; }
    /// <summary>Generata dal dispositivo: un invio ripetuto non crea un secondo movimento.</summary>
    public Guid? ChiaveClient { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Riepilogo dei movimenti di un articolo, aggiornato nella stessa transazione con la riga bloccata.</summary>
public class SaldoMagazzino : IDiAzienda, IConAudit
{
    public int ArticoloId { get; set; }
    public int AziendaId { get; set; }
    public decimal Giacenza { get; set; }
    public decimal? CostoMedio { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
