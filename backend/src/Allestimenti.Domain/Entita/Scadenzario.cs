namespace Allestimenti.Domain.Entita;

public enum MetodoPagamento : short { Bonifico = 1, Contanti = 2, Carta = 3, Altro = 4 }

/// <summary>
/// Scadenza di incasso o di pagamento: nasce da una fattura emessa, da una fattura ricevuta o è libera. Residuo e stato
/// non si salvano: si calcolano dai pagamenti.
/// </summary>
public class Scadenza : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public VersoScadenza Verso { get; set; }
    public int? FatturaId { get; set; }
    public int? FatturaFornitoreId { get; set; }
    /// <summary>Facoltativo solo per le scadenze libere.</summary>
    public int? SoggettoId { get; set; }
    public string Descrizione { get; set; } = "";
    public DateOnly Data { get; set; }
    /// <summary>Negativa per una nota di credito.</summary>
    public decimal Importo { get; set; }
    /// <summary>Comune alle scadenze nate dalla stessa ripetizione mensile.</summary>
    public Guid? SerieId { get; set; }
    public DateOnly? SollecitataIl { get; set; }
    public string? Note { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Incasso o pagamento, anche parziale; l'azienda è quella della scadenza.</summary>
public class Pagamento : IConAudit, IConAutore
{
    public int Id { get; set; }
    public int ScadenzaId { get; set; }
    public DateOnly Data { get; set; }
    /// <summary>Con il segno della scadenza; il segno opposto è un rimborso.</summary>
    public decimal Importo { get; set; }
    public MetodoPagamento Metodo { get; set; } = MetodoPagamento.Bonifico;
    public string? Note { get; set; }
    /// <summary>Comune ai due pagamenti opposti di una compensazione: si eliminano insieme.</summary>
    public Guid? CompensazioneId { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Fattura o nota di credito ricevuta. Gli importi sono positivi anche per una nota (TD04).</summary>
public class FatturaFornitore : IDiAzienda, IConAudit, IConAutore
{
    public const int LunghezzaNumero = 20;
    public const string NotaCredito = "TD04";

    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int FornitoreId { get; set; }
    public string TipoDocumento { get; set; } = "TD01";
    public string Numero { get; set; } = "";
    public DateOnly Data { get; set; }
    public decimal Imponibile { get; set; }
    public decimal Iva { get; set; }
    public decimal Totale { get; set; }
    /// <summary>Il file ricevuto, nell'archivio; null se inserita a mano.</summary>
    public string? ChiaveXml { get; set; }
    public int? OrdineId { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
