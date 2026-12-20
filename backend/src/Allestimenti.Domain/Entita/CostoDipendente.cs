namespace Allestimenti.Domain.Entita;

/// <summary>Costo aziendale orario di un dipendente, valido da <see cref="Dal"/> fino alla decorrenza successiva.</summary>
public class CostoDipendente : IDiAzienda, IConAudit
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int DipendenteId { get; set; }
    public DateOnly Dal { get; set; }
    public decimal CostoOrario { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

public static class CostoInVigore
{
    /// <summary>
    /// Costo del dipendente alla data: la decorrenza più recente non successiva. Null (mai zero) se a quella data non
    /// ce n'è nessuna. Le query passate devono riguardare un solo dipendente.
    /// </summary>
    public static IQueryable<CostoDipendente> Alla(this IQueryable<CostoDipendente> costi, DateOnly data)
        => costi.Where(c => c.Dal <= data).OrderByDescending(c => c.Dal).Take(1);

    public static decimal? Alla(IEnumerable<CostoDipendente> costi, DateOnly data)
        => costi.AsQueryable().Alla(data).Select(c => (decimal?)c.CostoOrario).FirstOrDefault();
}
