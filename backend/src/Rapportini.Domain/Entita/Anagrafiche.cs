namespace Rapportini.Domain.Entita;

public enum TipoCosto : short
{
    /// <summary>Costo per ora di utilizzo (unità di misura "h").</summary>
    Orario = 1,
    /// <summary>Costo per unità (pz, sacco, viaggio...).</summary>
    Unitario = 2,
}

/// <summary>Tipo di lavoro (tosatura, potatura...); la tariffa, se presente, prevale su quella del dipendente.</summary>
public class TipoAttivita : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Nome { get; set; } = "";
    public short Ordine { get; set; }
    public decimal? TariffaOraria { get; set; }
    public bool Attivo { get; set; } = true;
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>
/// Unità di misura di attrezzature e materiali. Quella di sistema (ore) esiste in ogni azienda e non si modifica.
/// </summary>
public class UnitaMisura : IDiAzienda, IConAudit
{
    public const string SiglaOre = "h";

    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Sigla { get; set; } = "";
    public string? Descrizione { get; set; }
    public short Ordine { get; set; }
    public bool Sistema { get; set; }
    public bool Attivo { get; set; } = true;
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Attrezzatura o materiale: il calcolo è sempre quantità × costo.</summary>
public class Attrezzatura : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Nome { get; set; } = "";
    public TipoCosto TipoCosto { get; set; }
    public decimal Costo { get; set; }
    public int UnitaMisuraId { get; set; }
    public UnitaMisura? UnitaMisura { get; set; }
    public short Ordine { get; set; }
    public bool Attivo { get; set; } = true;
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Veicolo aziendale; senza CostoKm vale il costo al km predefinito dell'azienda.</summary>
public class Mezzo : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Nome { get; set; } = "";
    public string? Targa { get; set; }
    public decimal? CostoKm { get; set; }
    public bool Attivo { get; set; } = true;
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
