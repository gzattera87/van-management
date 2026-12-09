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

    public static readonly short[] ArrotondamentiAmmessi = [5, 10, 15, 30];
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
