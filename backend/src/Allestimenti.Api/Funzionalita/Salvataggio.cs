using Microsoft.EntityFrameworkCore;
using Npgsql;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public static class Salvataggio
{
    /// <summary>Segna chi crea (se l'entità è nuova) e chi modifica.</summary>
    public static void Firma(this IConAutore x, ContestoRichiesta ctx, bool nuovo)
    {
        if (nuovo) x.CreatoDaId = ctx.DipendenteId;
        x.ModificatoDaId = ctx.DipendenteId;
    }

    /// <summary>
    /// Salva; una scrittura concorrente (indice unico violato o riga cambiata nel frattempo) risponde 409. Null se è
    /// andata bene.
    /// </summary>
    public static async Task<IResult?> SalvaOConflittoAsync(this AllestimentiDbContext db, string duplicato, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Esiti.Conflitto("I dati sono cambiati nel frattempo: ricarica e riprova");
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Esiti.Conflitto(duplicato);
        }
    }
}
