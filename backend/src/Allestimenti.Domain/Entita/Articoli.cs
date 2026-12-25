namespace Allestimenti.Domain.Entita;

/// <summary>Entità inserita dagli utenti: chi l'ha creata e modificata (null per i dati iniziali).</summary>
public interface IConAutore
{
    int? CreatoDaId { get; set; }
    int? ModificatoDaId { get; set; }
}

/// <summary>Categoria di articolo, su due livelli al massimo.</summary>
public class CategoriaArticolo : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Nome { get; set; } = "";
    public int? CategoriaPadreId { get; set; }
    public short Ordine { get; set; }
    public bool Attivo { get; set; } = true;
    /// <summary>Inizio dei codici degli articoli, unico per azienda anche tra le disattivate (vedi <see cref="CodiceArticolo"/>).</summary>
    public string Prefisso { get; set; } = "";
    /// <summary>Ultimo numero assegnato a un codice: oltre lo 0 il prefisso non cambia più.</summary>
    public long UltimoNumero { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Aliquota IVA. La natura c'è se e solo se la percentuale è 0; al più una per azienda è la predefinita.</summary>
public class AliquotaIva : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Codice { get; set; } = "";
    public string Descrizione { get; set; } = "";
    public decimal Percentuale { get; set; }
    public string? Natura { get; set; }
    public string? RiferimentoNormativo { get; set; }
    public bool Predefinita { get; set; }
    public bool Attivo { get; set; } = true;
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Lavorazione di officina: tariffa di vendita e costo orario standard.</summary>
public class TipoLavorazione : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Nome { get; set; } = "";
    public decimal TariffaOraria { get; set; }
    public decimal CostoOrarioStandard { get; set; }
    public int AliquotaIvaId { get; set; }
    public short Ordine { get; set; }
    public bool Attivo { get; set; } = true;
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

public enum TipoArticolo : short { Materiale = 1, Servizio = 2, Assieme = 3 }

public class Articolo : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Codice { get; set; } = "";
    public string Descrizione { get; set; } = "";
    public string? DescrizioneEstesa { get; set; }
    public TipoArticolo Tipo { get; set; } = TipoArticolo.Materiale;
    public int? CategoriaId { get; set; }
    public int UnitaMisuraId { get; set; }
    public decimal PrezzoListino { get; set; }
    /// <summary>Null = sconosciuto, diverso da 0.</summary>
    public decimal? Costo { get; set; }
    public int AliquotaIvaId { get; set; }
    public decimal? PesoKg { get; set; }
    public string? CodiceBarre { get; set; }
    /// <summary>Solo per i materiali.</summary>
    public bool GestitoAMagazzino { get; set; }
    public decimal? ScortaMinima { get; set; }
    public bool Attivo { get; set; } = true;
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
