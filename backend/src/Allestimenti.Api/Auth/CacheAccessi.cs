using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace Allestimenti.Api.Auth;

public sealed record UtenteInfo(int Id, string Email, bool GestorePiattaforma);
public sealed record MembroInfo(int DipendenteId, Domain.Entita.RuoloDipendente Ruolo, bool RegistraOre);

/// <summary>Cache in memoria (TTL breve) di utenti e appartenenze, con invalidazione per azienda.</summary>
public sealed class CacheAccessi(IMemoryCache cache, IConfiguration config)
{
    private readonly ConcurrentDictionary<int, CancellationTokenSource> _perAzienda = new();
    private TimeSpan Ttl => TimeSpan.FromSeconds(config.GetValue("Cache:TtlSecondi", 60));

    public async Task<UtenteInfo> UtenteAsync(string uid, Func<Task<UtenteInfo>> carica)
        => await Get($"u:{uid}", carica, null);

    public async Task<MembroInfo?> MembroAsync(int utenteId, int aziendaId, Func<Task<MembroInfo?>> carica)
    {
        var cts = _perAzienda.GetOrAdd(aziendaId, _ => new CancellationTokenSource());
        return await Get($"m:{utenteId}:{aziendaId}", carica, cts.Token);
    }

    /// <summary>Da chiamare quando cambiano dipendenti o stato dell'azienda.</summary>
    public void InvalidaAzienda(int aziendaId)
    {
        if (_perAzienda.TryRemove(aziendaId, out var cts)) cts.Cancel();
    }

    private async Task<T> Get<T>(string chiave, Func<Task<T>> carica, CancellationToken? token)
    {
        if (Ttl <= TimeSpan.Zero) return await carica();
        if (cache.TryGetValue(chiave, out T? v)) return v!;
        var valore = await carica();
        // Non si memorizza l'assenza di appartenenza: un nuovo dipendente deve vedere l'effetto subito.
        if (valore is not null)
        {
            var opt = new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = Ttl };
            if (token is { } t) opt.AddExpirationToken(new Microsoft.Extensions.Primitives.CancellationChangeToken(t));
            cache.Set(chiave, valore, opt);
        }
        return valore;
    }
}
