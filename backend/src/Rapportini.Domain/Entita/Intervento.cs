namespace Rapportini.Domain.Entita;

/// <summary>
/// Visita di un dipendente presso un indirizzo di un cliente in una data: righe di attività, attrezzature usate,
/// mezzo e importi calcolati dal server con i prezzi in vigore al salvataggio (storicizzati).
/// </summary>
public class Intervento : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int DipendenteId { get; set; }
    public Dipendente? Dipendente { get; set; }
    public DateOnly Data { get; set; }
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public int IndirizzoClienteId { get; set; }
    public IndirizzoCliente? IndirizzoCliente { get; set; }
    /// <summary>Null = "nessuno" (passeggero di un collega): niente trasferta.</summary>
    public int? MezzoId { get; set; }
    public Mezzo? Mezzo { get; set; }
    public decimal? KmManuali { get; set; }
    public string? Note { get; set; }
    /// <summary>
    /// Chiave generata dal dispositivo per un intervento creato offline: un invio ripetuto con la stessa chiave
    /// restituisce l'intervento già salvato invece di crearne un altro. Identificativo esterno, UNIQUE, mai FK.
    /// </summary>
    public Guid? ChiaveClient { get; set; }

    // Valori calcolati dal server.
    public int MinutiTotali { get; set; }
    /// <summary>Km addebitabili; null se c'è un mezzo ma l'indirizzo non ha distanza (<see cref="DistanzaMancante"/>).</summary>
    public decimal? KmTrasferta { get; set; }
    public decimal? CostoKmApplicato { get; set; }
    public bool DistanzaMancante { get; set; }
    public decimal ImportoManodopera { get; set; }
    public decimal ImportoAttrezzature { get; set; }
    public decimal ImportoTrasferta { get; set; }
    public decimal ImportoTotale { get; set; }

    public int CreatoDaId { get; set; }
    public int ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }

    public List<RigaAttivita> Attivita { get; set; } = [];
    public List<UtilizzoAttrezzatura> Attrezzature { get; set; } = [];
    /// <summary>Proposte ai colleghi presenti (lavoro di squadra).</summary>
    public List<PropostaIntervento> Proposte { get; set; } = [];
}

/// <summary>Tipo di attività e durata; eredita l'azienda dall'intervento.</summary>
public class RigaAttivita : IConAudit
{
    public int Id { get; set; }
    public int InterventoId { get; set; }
    public int TipoAttivitaId { get; set; }
    public TipoAttivita? TipoAttivita { get; set; }
    public int Minuti { get; set; }
    public string? Descrizione { get; set; }
    public decimal TariffaApplicata { get; set; }
    public decimal Importo { get; set; }
    public short Ordine { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Attrezzatura o materiale usato: ore per i costi orari, unità per quelli unitari.</summary>
public class UtilizzoAttrezzatura : IConAudit
{
    public int Id { get; set; }
    public int InterventoId { get; set; }
    public int AttrezzaturaId { get; set; }
    public Attrezzatura? Attrezzatura { get; set; }
    public decimal Quantita { get; set; }
    public TipoCosto TipoCostoApplicato { get; set; }
    public decimal CostoApplicato { get; set; }
    public decimal Importo { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
