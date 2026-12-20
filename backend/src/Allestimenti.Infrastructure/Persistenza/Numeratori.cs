using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Infrastructure.Persistenza;

public static class Numeratori
{
    /// <summary>
    /// Il numero successivo per azienda, tipo e anno. Va chiamato nella transazione che crea il documento: la riga del
    /// numeratore resta bloccata fino al commit, quindi due creazioni contemporanee non ricevono lo stesso numero.
    /// </summary>
    public static async Task<int> ProssimoNumeroAsync(this AllestimentiDbContext db, int aziendaId,
        TipoDocumento tipo, short anno, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Il numero si assegna dentro la transazione di creazione.");
        var numeri = await db.Database.SqlQuery<int>($"""
            INSERT INTO "Numeratori" AS n ("AziendaId", "TipoDocumento", "Anno", "Ultimo")
            VALUES ({aziendaId}, {(short)tipo}, {anno}, 1)
            ON CONFLICT ("AziendaId", "TipoDocumento", "Anno") DO UPDATE SET "Ultimo" = n."Ultimo" + 1
            RETURNING "Ultimo" AS "Value"
            """).ToListAsync(ct);
        return numeri.Single();
    }
}
