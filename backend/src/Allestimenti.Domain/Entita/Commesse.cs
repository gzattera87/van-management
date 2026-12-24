namespace Allestimenti.Domain.Entita;

public enum TipoCommessa : short { Allestimento = 1, Intervento = 2 }

public enum StatoCommessa : short
{
    DaIniziare = 1, InLavorazione = 2, Sospesa = 3, Completata = 4, Consegnata = 5, Annullata = 6,
}

public enum TipoVoceBudget : short { Materiale = 1, Manodopera = 2, Altro = 3 }

public enum StatoFase : short { DaFare = 1, InCorso = 2, Fatta = 3 }

public enum EventoRata : short { Conferma = 1, Arrivo = 2, Data = 3 }

public enum MomentoFoto : short { Arrivo = 1, Lavorazione = 2, Consegna = 3, Danno = 4 }

/// <summary>Ogni lavoro su un veicolo: Allestimento (da preventivo accettato) o Intervento (piccola manutenzione).</summary>
public class Commessa : IDiAzienda, IConAudit, IConAutore
{
    /// <summary>Listino di vendita; null = prezzo base.</summary>
    public int? ListinoId { get; set; }
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public short Anno { get; set; }
    public int Numero { get; set; }
    public TipoCommessa Tipo { get; set; }
    public StatoCommessa Stato { get; set; } = StatoCommessa.DaIniziare;
    /// <summary>Il committente: non cambia se il veicolo cambia proprietario.</summary>
    public int SoggettoId { get; set; }
    /// <summary>Può mancare finché la commessa è DaIniziare.</summary>
    public int? VeicoloId { get; set; }
    public int? PreventivoId { get; set; }
    public string Titolo { get; set; } = "";
    public DateOnly? ArrivoPrevisto { get; set; }
    public DateOnly? ConsegnaPrevista { get; set; }
    public DateOnly? ArrivatoIl { get; set; }
    public DateOnly? ConsegnatoIl { get; set; }
    public int? KmArrivo { get; set; }
    public string? NoteInterne { get; set; }
    /// <summary>Le sole note che vede l'Operatore.</summary>
    public string? NoteOfficina { get; set; }
    public string? MotivoAnnullo { get; set; }
    /// <summary>Costo del preventivo, più le varianti accettate.</summary>
    public decimal CostoPreventivato { get; set; }
    /// <summary>Imponibile del preventivo, più le varianti accettate.</summary>
    public decimal RicavoPrevisto { get; set; }
    /// <summary>Percorso della conferma d'ordine conservata nell'archivio.</summary>
    public string? ChiaveConferma { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<VoceBudget> Voci { get; set; } = [];
    public List<FaseCommessa> Fasi { get; set; } = [];
    public List<RataCommessa> Rate { get; set; } = [];
}

/// <summary>Voce di budget: sola lettura dopo la creazione; l'azienda è quella della commessa.</summary>
public class VoceBudget : IConAudit
{
    public int Id { get; set; }
    public int CommessaId { get; set; }
    /// <summary>Preventivo o variante da cui nasce.</summary>
    public int PreventivoId { get; set; }
    public TipoVoceBudget Tipo { get; set; }
    public int? ArticoloId { get; set; }
    public int? TipoLavorazioneId { get; set; }
    public string Descrizione { get; set; } = "";
    public string? UnitaMisura { get; set; }
    /// <summary>Negativa per una voce tolta da una variante.</summary>
    public decimal Quantita { get; set; }
    /// <summary>Solo per la manodopera.</summary>
    public int Minuti { get; set; }
    /// <summary>Null = sconosciuto, diverso da 0. Per la manodopera è il costo orario.</summary>
    public decimal? CostoUnitario { get; set; }
    /// <summary>Null se manca il costo unitario.</summary>
    public decimal? Costo { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Fase operativa: a differenza del budget si modifica.</summary>
public class FaseCommessa : IConAudit
{
    public int Id { get; set; }
    public int CommessaId { get; set; }
    public int? TipoLavorazioneId { get; set; }
    public string Descrizione { get; set; } = "";
    public int MinutiPrevisti { get; set; }
    public short Ordine { get; set; }
    public StatoFase Stato { get; set; } = StatoFase.DaFare;
    public DateTimeOffset? FattaIl { get; set; }
    public int? FattaDaId { get; set; }
    // Vincoli di pianificazione, tutti facoltativi.
    public DateOnly? NonPrimaDel { get; set; }
    /// <summary>Se manca vale la consegna prevista della commessa.</summary>
    public DateOnly? EntroIl { get; set; }
    public int? DipendentePreferitoId { get; set; }
    /// <summary>Fase della stessa commessa che va fatta prima; senza cicli.</summary>
    public int? DopoFaseId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Acconto: si salvano solo gli acconti, il saldo è la differenza.</summary>
public class RataCommessa : IConAudit
{
    public int Id { get; set; }
    public int CommessaId { get; set; }
    public string Descrizione { get; set; } = "";
    public decimal? Percentuale { get; set; }
    /// <summary>Imponibile, IVA esclusa.</summary>
    public decimal Importo { get; set; }
    public EventoRata Evento { get; set; }
    public DateOnly? DataPrevista { get; set; }
    public short Ordine { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

public class FotoCommessa : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int CommessaId { get; set; }
    public int? FaseId { get; set; }
    public MomentoFoto Momento { get; set; }
    public string? Didascalia { get; set; }
    public string ChiaveFile { get; set; } = "";
    public string ChiaveMiniatura { get; set; } = "";
    /// <summary>Occupazione sull'archivio: file e miniatura.</summary>
    public int Byte { get; set; }
    public DateTimeOffset ScattataIl { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
