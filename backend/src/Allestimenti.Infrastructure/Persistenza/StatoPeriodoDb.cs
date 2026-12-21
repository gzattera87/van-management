using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Infrastructure.Persistenza;

/// <summary>
/// Stato dei mesi dell'azienda corrente letto da PeriodiMensili (filtro per azienda del DbContext), con cache per
/// richiesta: un salvataggio che controlla due date dello stesso mese fa una sola query.
/// </summary>
public sealed class StatoPeriodoDb(AllestimentiDbContext db) : IStatoPeriodo
{
    private readonly Dictionary<(int, int), StatoPeriodo> _cache = [];

    public async Task<StatoPeriodo> StatoDiAsync(DateOnly data, CancellationToken ct)
    {
        var chiave = (data.Year, data.Month);
        if (_cache.TryGetValue(chiave, out var s)) return s;
        var stato = await db.PeriodiMensili.AsNoTracking()
            .Where(p => p.Anno == data.Year && p.Mese == data.Month)
            .Select(p => (StatoPeriodo?)p.Stato).FirstOrDefaultAsync(ct) ?? StatoPeriodo.Aperto;
        return _cache[chiave] = stato;
    }

    public void Invalida() => _cache.Clear();
}
