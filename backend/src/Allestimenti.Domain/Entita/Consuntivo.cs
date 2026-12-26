namespace Allestimenti.Domain.Entita;

public enum TipoCostoCommessa : short { LavorazioneEsterna = 1, AcquistoDiretto = 2, Altro = 3 }

/// <summary>Costo esterno della commessa: lavorazione di terzi, acquisto diretto o altro, IVA esclusa.</summary>
public class CostoCommessa : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int CommessaId { get; set; }
    public TipoCostoCommessa Tipo { get; set; }
    public string Descrizione { get; set; } = "";
    public int? FornitoreId { get; set; }
    /// <summary>
    /// Valorizzato per il compenso a corpo di un collaboratore: le sue ore su questa commessa non costano altro.
    /// </summary>
    public int? CollaboratoreId { get; set; }
    public DateOnly Data { get; set; }
    public decimal Importo { get; set; }
    public string? Riferimento { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>
/// Fotografia del consuntivo alla chiusura: una riga per commessa. Contiene il costo reale della manodopera, che si
/// legge solo dalle rotte dell'Amministratore; accanto c'è la stima a costi standard per l'Ufficio.
/// </summary>
public class ConsuntivoCommessa : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int CommessaId { get; set; }
    /// <summary>False dopo una riapertura: i valori tornano calcolati.</summary>
    public bool Chiuso { get; set; }
    public DateTimeOffset ChiusoIl { get; set; }
    public int ChiusoDaId { get; set; }
    public decimal Ricavo { get; set; }
    public decimal CostoManodopera { get; set; }
    public decimal CostoManodoperaStandard { get; set; }
    public decimal CostoMateriali { get; set; }
    public decimal CostoAltro { get; set; }
    public int Minuti { get; set; }
    public bool Parziale { get; set; }
    public bool ParzialeStandard { get; set; }
    public List<string> Mancanze { get; set; } = [];
    public List<string> MancanzeStandard { get; set; } = [];
    public DateTimeOffset? RiapertoIl { get; set; }
    public int? RiapertoDaId { get; set; }
    public string? MotivoRiapertura { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
