namespace Allestimenti.Domain.Entita;

/// <summary>Radice dei dati: ogni dato di dominio appartiene a una sola azienda.</summary>
public class Azienda : IConAudit
{
    public int Id { get; set; }
    public string RagioneSociale { get; set; } = "";
    public string? PartitaIva { get; set; }
    public string? CodiceFiscale { get; set; }
    public bool Attiva { get; set; } = true;

    // Sede e contatti: compaiono nei documenti.
    public string? SedeVia { get; set; }
    public string? SedeCap { get; set; }
    public string? SedeComune { get; set; }
    public string? SedeProvincia { get; set; }
    public string? Telefono { get; set; }
    public string? Email { get; set; }
    public string? Pec { get; set; }
    /// <summary>Senza spazi e in maiuscolo.</summary>
    public string? Iban { get; set; }
    public string? NotePiePagina { get; set; }

    /// <summary>Passo delle durate in minuti: uno di <see cref="ArrotondamentiAmmessi"/>.</summary>
    public short ArrotondamentoMinuti { get; set; } = 15;
    /// <summary>Ore convenzionali di una giornata di lavoro.</summary>
    public decimal OreGiornata { get; set; } = 8m;
    /// <summary>Fuso orario IANA dell'azienda (es. Europe/Rome).</summary>
    public string FusoOrario { get; set; } = FusoOrarioPredefinito;

    public const string FusoOrarioPredefinito = "Europe/Rome";
    public static readonly short[] ArrotondamentiAmmessi = [5, 10, 15, 30];

    /// <summary>Veicoli che l'officina può ospitare; null = nessun controllo.</summary>
    public short? PostiOfficina { get; set; }
    /// <summary>Ora locale da cui si ricorda di registrare le ore.</summary>
    public TimeOnly OrarioPromemoria { get; set; } = OrarioPromemoriaPredefinito;

    public static readonly TimeOnly OrarioPromemoriaPredefinito = new(17, 30);

    // Fattura elettronica.
    public string RegimeFiscale { get; set; } = "RF01";
    /// <summary>Sigla della provincia dell'ufficio del registro delle imprese.</summary>
    public string? ReaUfficio { get; set; }
    public string? ReaNumero { get; set; }
    public decimal? CapitaleSociale { get; set; }
    public bool? SocioUnico { get; set; }
    public bool InLiquidazione { get; set; }
    /// <summary>Premesso al numero nel documento, per esempio "FT".</summary>
    public string? PrefissoFattura { get; set; }
    /// <summary>Giorni di pagamento predefiniti dalla data della fattura.</summary>
    public short GiorniPagamento { get; set; } = 30;

    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
