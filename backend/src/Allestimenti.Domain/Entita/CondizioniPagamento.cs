namespace Allestimenti.Domain.Entita;

/// <summary>Quando si paga: una o più rate. Le rate di una condizione usata su un documento non cambiano più.</summary>
public class CondizionePagamento : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Nome { get; set; } = "";
    /// <summary>Testo per i documenti; se manca si usa il nome.</summary>
    public string? Descrizione { get; set; }
    public bool Predefinita { get; set; }
    public bool Attivo { get; set; } = true;
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
    public List<RataCondizione> Rate { get; set; } = [];

    public string Testo => Descrizione ?? Nome;

    public List<RataPagamento> RateOrdinate()
        => [.. Rate.OrderBy(r => r.Ordine).Select(r => new RataPagamento(r.Percentuale, r.Giorni, r.FineMese, r.GiorniDopo))];
}

/// <summary>Riga figlia: l'azienda è quella della condizione.</summary>
public class RataCondizione
{
    public int Id { get; set; }
    public int CondizioneId { get; set; }
    public decimal Percentuale { get; set; }
    public short Giorni { get; set; }
    public bool FineMese { get; set; }
    /// <summary>Giorni del mese successivo; solo con <see cref="FineMese"/>.</summary>
    public short GiorniDopo { get; set; }
    public short Ordine { get; set; }
}

/// <summary>Come si paga, con il codice richiesto dalla fattura elettronica.</summary>
public class ModalitaPagamento : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Nome { get; set; } = "";
    public string Codice { get; set; } = "";
    public bool Predefinita { get; set; }
    public bool Attivo { get; set; } = true;
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
