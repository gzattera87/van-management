namespace Allestimenti.Domain.Entita;

public enum EsitoCollaudo : short { Superato = 1, DaIntegrare = 2, Respinto = 3 }

public enum StatoVoce : short { DaFare = 1, Richiesta = 2, Presente = 3, NonApplicabile = 4 }

/// <summary>Elenco dei documenti di un tipo di pratica. Le modifiche non toccano i fascicoli già creati.</summary>
public class ModelloFascicolo : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Nome { get; set; } = "";
    public string? Descrizione { get; set; }
    public bool Attivo { get; set; } = true;
    /// <summary>Giorno della conferma con il tecnico; null = i fascicoli che lo usano mostrano l'avviso.</summary>
    public DateOnly? ConfermatoIl { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<VoceModello> Voci { get; set; } = [];
}

/// <summary>Riga del modello; l'azienda è quella del modello.</summary>
public class VoceModello : IConAudit
{
    public int Id { get; set; }
    public int ModelloId { get; set; }
    public string Titolo { get; set; } = "";
    public string? Descrizione { get; set; }
    public bool Obbligatoria { get; set; }
    public string? Riferimento { get; set; }
    public short Ordine { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Pratica di collaudo di una commessa: al più una per commessa.</summary>
public class Fascicolo : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int CommessaId { get; set; }
    /// <summary>Serve solo a sapere se l'elenco di partenza è confermato.</summary>
    public int ModelloId { get; set; }
    public string NomeModello { get; set; } = "";
    public DateOnly? DataCollaudo { get; set; }
    public EsitoCollaudo? Esito { get; set; }
    public string? Protocollo { get; set; }
    /// <summary>Riserva per persone e bagagli corretta a mano; null = quella proposta.</summary>
    public int? RiservaKg { get; set; }
    public string? Note { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<VoceFascicolo> Voci { get; set; } = [];
}

/// <summary>Copia della voce del modello, o voce aggiunta a mano.</summary>
public class VoceFascicolo : IConAudit
{
    public int Id { get; set; }
    public int FascicoloId { get; set; }
    public string Titolo { get; set; } = "";
    public string? Descrizione { get; set; }
    public bool Obbligatoria { get; set; }
    public string? Riferimento { get; set; }
    public short Ordine { get; set; }
    public StatoVoce Stato { get; set; } = StatoVoce.DaFare;
    public int? ResponsabileId { get; set; }
    public DateOnly? EntroIl { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<AllegatoFascicolo> Allegati { get; set; } = [];

    /// <summary>Obbligatoria e non ancora raccolta.</summary>
    public bool Manca => Obbligatoria && Stato is StatoVoce.DaFare or StatoVoce.Richiesta;
}

/// <summary>File di una voce, oppure collegamento a una foto della commessa (il file resta quello della foto).</summary>
public class AllegatoFascicolo : IConAudit
{
    public int Id { get; set; }
    public int VoceId { get; set; }
    public int? FotoId { get; set; }
    public string NomeFile { get; set; } = "";
    public string ChiaveFile { get; set; } = "";
    public string TipoContenuto { get; set; } = "";
    public int Byte { get; set; }
    public int? CreatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
