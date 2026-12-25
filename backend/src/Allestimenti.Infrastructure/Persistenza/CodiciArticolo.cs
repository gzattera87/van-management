using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;

namespace Allestimenti.Infrastructure.Persistenza;

/// <summary>La categoria non ha più numeri a 10 cifre da assegnare.</summary>
public sealed class NumeratoreEsauritoException() : Exception("Numerazione esaurita per questa categoria: usane un'altra");

public static class CodiciArticolo
{
    private sealed record Blocco(string Prefisso, long UltimoNumero);

    /// <summary>
    /// I prossimi <paramref name="quanti"/> codici della categoria, saltando quelli già di un articolo (scritti a mano
    /// prima della numerazione automatica). Va chiamato nella transazione che crea gli articoli: la riga della categoria
    /// resta bloccata fino al commit, quindi due creazioni contemporanee non ricevono lo stesso numero (design D4).
    /// </summary>
    public static async Task<List<string>> AssegnaAsync(this AllestimentiDbContext db, int aziendaId, int categoriaId,
        int quanti, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Il codice si assegna dentro la transazione di creazione.");
        var codici = new List<string>(quanti);
        while (codici.Count < quanti)
        {
            var mancanti = quanti - codici.Count;
            var blocchi = await db.Database.SqlQuery<Blocco>($"""
                UPDATE "CategorieArticolo" SET "UltimoNumero" = "UltimoNumero" + {mancanti}
                WHERE "AziendaId" = {aziendaId} AND "Id" = {categoriaId}
                    AND "UltimoNumero" + {mancanti} <= {CodiceArticolo.MassimoNumero}
                RETURNING "Prefisso", "UltimoNumero"
                """).ToListAsync(ct);
            if (blocchi is not [var blocco]) throw new NumeratoreEsauritoException();

            var candidati = Enumerable.Range(0, mancanti)
                .Select(i => CodiceArticolo.Componi(blocco.Prefisso, blocco.UltimoNumero - mancanti + 1 + i))
                .ToList();
            var minuscoli = candidati.Select(c => c.ToLowerInvariant()).ToList();
            var presi = (await db.Articoli.IgnoreQueryFilters()
                    .Where(a => a.AziendaId == aziendaId && minuscoli.Contains(a.Codice.ToLower()))
                    .Select(a => a.Codice.ToLower())
                    .ToListAsync(ct))
                .ToHashSet();
            codici.AddRange(candidati.Where(c => !presi.Contains(c.ToLowerInvariant())));
        }
        return codici;
    }
}
