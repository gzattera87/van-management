using Microsoft.EntityFrameworkCore;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>
/// L'unico punto che decide il prezzo di vendita di un articolo: quello del listino scelto, altrimenti il prezzo base.
/// </summary>
public static class PrezziVendita
{
    /// <summary>Il prezzo di ciascuno degli articoli dell'azienda richiesti.</summary>
    public static async Task<Dictionary<int, decimal>> CaricaAsync(AllestimentiDbContext db, int? listinoId,
        IReadOnlyCollection<int> articoliIds, CancellationToken ct)
    {
        var prezzi = await db.Articoli.AsNoTracking().Where(a => articoliIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, a => a.PrezzoListino, ct);
        if (listinoId is { } listino)
            foreach (var (chiave, prezzo) in await DaListiniAsync(db, [listino], articoliIds, ct))
                prezzi[chiave.ArticoloId] = prezzo;
        return prezzi;
    }

    /// <summary>I soli prezzi impostati nei listini indicati: per leggere più documenti con una sola query.</summary>
    public static async Task<Dictionary<(int ListinoId, int ArticoloId), decimal>> DaListiniAsync(AllestimentiDbContext db,
        IReadOnlyCollection<int> listiniIds, IReadOnlyCollection<int> articoliIds, CancellationToken ct)
    {
        if (listiniIds.Count == 0 || articoliIds.Count == 0) return [];
        // Si passa dal listino: è lui ad avere l'azienda.
        return await db.ListiniVendita.AsNoTracking().Where(l => listiniIds.Contains(l.Id))
            .SelectMany(l => l.Prezzi).Where(p => articoliIds.Contains(p.ArticoloId))
            .ToDictionaryAsync(p => (p.ListinoId, p.ArticoloId), p => p.Prezzo, ct);
    }

    /// <summary>
    /// 400 se il listino non è dell'azienda o è disattivato; uno disattivato resta solo se era già quello di
    /// <paramref name="attuale"/>.
    /// </summary>
    public static async Task<IResult?> VerificaListinoAsync(this AllestimentiDbContext db, int? listinoId, int? attuale,
        CancellationToken ct)
        => listinoId is { } id && !await db.ListiniVendita.AnyAsync(l => l.Id == id && (l.Attivo || l.Id == attuale), ct)
            ? Esiti.Campo("listinoId", "Listino non valido")
            : null;

    public static Task<string?> NomeListinoAsync(this AllestimentiDbContext db, int? listinoId, CancellationToken ct)
        => listinoId is { } id
            ? db.ListiniVendita.Where(l => l.Id == id).Select(l => (string?)l.Nome).FirstOrDefaultAsync(ct)
            : Task.FromResult<string?>(null);
}
