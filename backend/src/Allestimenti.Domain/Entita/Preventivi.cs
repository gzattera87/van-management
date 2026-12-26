namespace Allestimenti.Domain.Entita;

public enum TipoDocumento : short { Preventivo = 1, Commessa = 2, Fattura = 3, OrdineFornitore = 4, FileFattura = 5 }

/// <summary>Ultimo numero assegnato per azienda, tipo di documento e anno.</summary>
public class Numeratore : IDiAzienda
{
    public int AziendaId { get; set; }
    public TipoDocumento TipoDocumento { get; set; }
    public short Anno { get; set; }
    public int Ultimo { get; set; }
}

/// <summary>"Scaduto" non è uno stato salvato: è Inviato con la validità passata.</summary>
public enum StatoPreventivo : short { Bozza = 1, Inviato = 2, Accettato = 3, Rifiutato = 4, Superato = 5 }

/// <summary>Preventivo: si modifica solo in bozza; per cambiarlo dopo l'invio si crea una revisione.</summary>
public class Preventivo : IDiAzienda, IConAudit, IConAutore
{
    /// <summary>Listino di vendita; null = prezzo base.</summary>
    public int? ListinoId { get; set; }
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public short Anno { get; set; }
    public int Numero { get; set; }
    public short Revisione { get; set; }
    public StatoPreventivo Stato { get; set; } = StatoPreventivo.Bozza;
    /// <summary>Senza sezioni nell'editor e nel PDF.</summary>
    public bool Rapido { get; set; }
    public int SoggettoId { get; set; }
    public int? VeicoloId { get; set; }
    /// <summary>Valorizzato: il preventivo è una variante di quella commessa.</summary>
    public int? CommessaId { get; set; }
    public string Oggetto { get; set; } = "";
    public DateOnly Data { get; set; }
    public DateOnly ValidoFino { get; set; }
    public decimal ScontoPercento { get; set; }
    /// <summary>Testo libero: altri accordi sul pagamento.</summary>
    public string? CondizioniPagamento { get; set; }
    public int? CondizionePagamentoId { get; set; }
    public int? ModalitaPagamentoId { get; set; }
    /// <summary>Copiati dalla condizione e dalla modalità scelte.</summary>
    public string? CondizioneDescrizione { get; set; }
    public string? ModalitaNome { get; set; }
    public string? Note { get; set; }
    /// <summary>Mai nel PDF.</summary>
    public string? NoteInterne { get; set; }
    public decimal Imponibile { get; set; }
    public decimal Iva { get; set; }
    public decimal Totale { get; set; }
    public decimal CostoTotale { get; set; }
    /// <summary>Almeno una riga che conta è senza costo: il margine non è affidabile.</summary>
    public bool CostoParziale { get; set; }
    public DateTimeOffset? InviatoIl { get; set; }
    /// <summary>Giorno dell'accettazione o del rifiuto.</summary>
    public DateOnly? DecisoIl { get; set; }
    public string? MotivoRifiuto { get; set; }
    /// <summary>Percorso del PDF conservato nell'archivio.</summary>
    public string? ChiavePdf { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<SezionePreventivo> Sezioni { get; set; } = [];
}

/// <summary>Sezione; un preventivo rapido ne ha una sola, senza titolo.</summary>
public class SezionePreventivo : IConAudit
{
    public int Id { get; set; }
    public int PreventivoId { get; set; }
    public string? Titolo { get; set; }
    public bool Facoltativa { get; set; }
    /// <summary>Per le facoltative: se è stata scelta.</summary>
    public bool Selezionata { get; set; }
    public short Ordine { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<RigaPreventivo> Righe { get; set; } = [];
}

public enum TipoRiga : short { Articolo = 1, Manodopera = 2, Libera = 3, Nota = 4 }

/// <summary>Riga con i valori copiati al momento della scelta: cambiare un'anagrafica non la altera.</summary>
public class RigaPreventivo : IConAudit
{
    public int Id { get; set; }
    public int SezioneId { get; set; }
    public TipoRiga Tipo { get; set; }
    public int? ArticoloId { get; set; }
    /// <summary>Versione della distinta di un assieme al momento della scelta.</summary>
    public int? DistintaBaseId { get; set; }
    public int? TipoLavorazioneId { get; set; }
    public string Descrizione { get; set; } = "";
    public string? UnitaMisura { get; set; }
    public decimal Quantita { get; set; }
    public decimal PrezzoUnitario { get; set; }
    /// <summary>Null = sconosciuto, diverso da 0.</summary>
    public decimal? CostoUnitario { get; set; }
    public decimal ScontoPercento { get; set; }
    public int? AliquotaIvaId { get; set; }
    public decimal PercentualeIva { get; set; }
    public string? NaturaIva { get; set; }
    /// <summary>Nel PDF elenca i materiali dell'assieme.</summary>
    public bool MostraComponenti { get; set; }
    public decimal Importo { get; set; }
    public short Ordine { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
