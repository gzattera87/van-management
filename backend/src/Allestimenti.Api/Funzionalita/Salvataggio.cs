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

    /// <summary>La data di oggi nel fuso orario dell'azienda.</summary>
    public static async Task<DateOnly> OggiAsync(this AllestimentiDbContext db, int aziendaId, TimeProvider clock,
        CancellationToken ct)
    {
        var fuso = await db.Aziende.Where(a => a.Id == aziendaId).Select(a => a.FusoOrario).FirstAsync(ct);
        var adesso = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(fuso));
        return DateOnly.FromDateTime(adesso.DateTime);
    }

    /// <summary>
    /// Salva; una scrittura concorrente (indice unico violato o riga cambiata nel frattempo) risponde 409. Null se è
    /// andata bene.
    /// </summary>
    public static Task<IResult?> SalvaOConflittoAsync(this AllestimentiDbContext db, string duplicato, CancellationToken ct)
        => db.SalvaOConflittoAsync(_ => duplicato, ct);

    /// <param name="duplicato">Il messaggio in base al nome dell'indice unico violato.</param>
    public static async Task<IResult?> SalvaOConflittoAsync(this AllestimentiDbContext db, Func<string?, string> duplicato,
        CancellationToken ct)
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
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg)
        {
            return Esiti.Conflitto(duplicato(pg.ConstraintName));
        }
    }
}
