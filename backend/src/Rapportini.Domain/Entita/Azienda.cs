namespace Rapportini.Domain.Entita;

/// <summary>Radice dei dati: ogni dato di dominio appartiene a una sola azienda.</summary>
public class Azienda : IConAudit
{
    public int Id { get; set; }
    public string RagioneSociale { get; set; } = "";
    public string? PartitaIva { get; set; }
    public bool Attiva { get; set; } = true;

    // Parametri di calcolo
    public decimal CostoKmPredefinito { get; set; } = 0.400m;
    public decimal AliquotaIva { get; set; } = 22.00m;
    /// <summary>Passo delle durate in minuti: uno di <see cref="ArrotondamentiAmmessi"/>.</summary>
    public short ArrotondamentoMinuti { get; set; } = 15;
    public bool ContaAndataRitorno { get; set; } = true;
    /// <summary>Ore convenzionali di una giornata di lavoro: quanto vale un'assenza a giornata intera nel prospetto ore.</summary>
    public decimal OreGiornata { get; set; } = 8m;

    // Promemoria: ora locale (nel fuso dell'azienda) dopo cui si ricorda a chi non ha registrato nulla.
    public TimeOnly OrarioPromemoria { get; set; } = OrarioPromemoriaPredefinito;
    /// <summary>Fuso orario IANA dell'azienda (es. Europe/Rome).</summary>
    public string FusoOrario { get; set; } = FusoOrarioPredefinito;

    public static readonly TimeOnly OrarioPromemoriaPredefinito = new(18, 30);
    public const string FusoOrarioPredefinito = "Europe/Rome";

    // Sede: origine delle distanze degli indirizzi dei clienti di questa azienda.
    public string? SedeVia { get; set; }
    public string? SedeCap { get; set; }
    public string? SedeComune { get; set; }
    public string? SedeProvincia { get; set; }
    public decimal? SedeLatitudine { get; set; }
    public decimal? SedeLongitudine { get; set; }
    /// <summary>Ultimo cambio dell'indirizzo della sede: le distanze calcolate prima vanno ricalcolate.</summary>
    public DateTimeOffset? SedeModificataIl { get; set; }

    public static readonly short[] ArrotondamentiAmmessi = [5, 10, 15, 30];

    public static int MinutiGiornata(decimal oreGiornata) => (int)Math.Round(oreGiornata * 60m, MidpointRounding.AwayFromZero);
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
