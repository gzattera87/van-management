namespace Allestimenti.Domain.Entita;

/// <summary>Il numero è il codice TD del tracciato: Fattura TD01, Acconto TD02, NotaCredito TD04.</summary>
public enum TipoFattura : short { Fattura = 1, Acconto = 2, NotaCredito = 3 }

public enum StatoFattura : short { Bozza = 1, Emessa = 2, Caricata = 3, Scartata = 4 }

public enum TipoRigaFattura : short { Normale = 1, Sconto = 2, StornoAcconto = 3, Descrittiva = 4 }

public enum VersoScadenza : short { Incasso = 1, Pagamento = 2 }

/// <summary>Fattura o nota di credito. Numero e XML esistono solo dall'emissione.</summary>
public class Fattura : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public TipoFattura Tipo { get; set; } = TipoFattura.Fattura;
    public StatoFattura Stato { get; set; } = StatoFattura.Bozza;
    public short Anno { get; set; }
    /// <summary>Null in bozza.</summary>
    public int? Numero { get; set; }
    /// <summary>Prefisso, numero e anno come nell'XML (es. "FT 15/2027").</summary>
    public string? NumeroStampato { get; set; }
    public DateOnly Data { get; set; }
    public int SoggettoId { get; set; }
    /// <summary>Null per una fattura libera.</summary>
    public int? CommessaId { get; set; }
    /// <summary>Obbligatorio per una nota di credito.</summary>
    public int? FatturaOrigineId { get; set; }
    /// <summary>Fotografia dei dati fiscali del cliente all'emissione (JSON).</summary>
    public string? DatiCliente { get; set; }
    public string? Causale { get; set; }
    /// <summary>Solo nel PDF.</summary>
    public string? Note { get; set; }
    public string ModalitaPagamento { get; set; } = "MP05";
    public bool BolloVirtuale { get; set; }
    /// <summary>Sempre positivi, anche per una nota di credito.</summary>
    public decimal Imponibile { get; set; }
    public decimal Iva { get; set; }
    public decimal Totale { get; set; }
    /// <summary>Nome del file XML; cambia a ogni nuova emissione di una scartata.</summary>
    public string? NomeFile { get; set; }
    public string? ChiaveXml { get; set; }
    public string? ChiavePdf { get; set; }
    public DateTimeOffset? EmessaIl { get; set; }
    public DateOnly? CaricataIl { get; set; }
    public string? MotivoScarto { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<RigaFattura> Righe { get; set; } = [];
}

/// <summary>Riga con valori copiati: cambiare un'anagrafica non la altera. Lo Sconto e lo storno hanno importo negativo.</summary>
public class RigaFattura : IConAudit
{
    public int Id { get; set; }
    public int FatturaId { get; set; }
    public TipoRigaFattura Tipo { get; set; } = TipoRigaFattura.Normale;
    public string Descrizione { get; set; } = "";
    public string? UnitaMisura { get; set; }
    public decimal Quantita { get; set; }
    public decimal PrezzoUnitario { get; set; }
    public decimal ScontoPercento { get; set; }
    public int? AliquotaIvaId { get; set; }
    public decimal PercentualeIva { get; set; }
    public string? NaturaIva { get; set; }
    public string? RiferimentoNormativo { get; set; }
    public decimal Importo { get; set; }
    /// <summary>Per lo storno: l'acconto che si scomputa.</summary>
    public int? FatturaAccontoId { get; set; }
    public short Ordine { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Scadenza di incasso (e, con add-scadenzario, di pagamento).</summary>
public class Scadenza : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public VersoScadenza Verso { get; set; }
    public int? FatturaId { get; set; }
    public int SoggettoId { get; set; }
    public string Descrizione { get; set; } = "";
    public DateOnly Data { get; set; }
    /// <summary>Negativa per una nota di credito.</summary>
    public decimal Importo { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
