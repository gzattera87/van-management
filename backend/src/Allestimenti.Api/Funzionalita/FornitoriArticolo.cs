using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record FornitoreArticoloDto(int SoggettoId, string Fornitore, string? CodiceFornitore, decimal Prezzo,
    short? GiorniConsegna, bool Preferito, DateOnly AggiornatoIl);

public record FornitoreArticoloRequest(string? CodiceFornitore, decimal? Prezzo, short? GiorniConsegna = null,
    bool Preferito = false);

public sealed class FornitoreArticoloValidator : AbstractValidator<FornitoreArticoloRequest>
{
    public FornitoreArticoloValidator()
    {
        RuleFor(x => x.CodiceFornitore).MaximumLength(40);
        RuleFor(x => x.Prezzo).NotNull().WithMessage("Indica il prezzo di acquisto");
        RuleFor(x => x.Prezzo).Importo(12, 4);
        RuleFor(x => x.GiorniConsegna).Must(g => g is null or >= 0).WithMessage("I giorni non possono essere negativi");
    }
}

/// <summary>/aziende/{aziendaId}/gestione/articoli/{id}/fornitori: al più uno è il preferito.</summary>
public static class FornitoriArticoloEndpoints
{
    private const string Cambiati = "I fornitori dell'articolo sono cambiati nel frattempo: ricarica e riprova";

    public static void MapFornitoriArticolo(this RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}/fornitori", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.Articoli.AnyAsync(a => a.Id == id, ct)
                ? Results.Ok(await Dto(db, id).ToListAsync(ct))
                : Results.NotFound());

        g.MapPut("/{id:int}/fornitori/{soggettoId:int}", async (int id, int soggettoId, FornitoreArticoloRequest req,
            AllestimentiDbContext db, ContestoRichiesta ctx, TimeProvider clock, CancellationToken ct) =>
        {
            if (!await db.Articoli.AnyAsync(a => a.Id == id, ct)) return Results.NotFound();
            // Il filtro per azienda esclude i soggetti delle altre.
            if (!await db.Soggetti.AnyAsync(s => s.Id == soggettoId && s.Fornitore, ct))
                return Esiti.Campo("soggettoId", "Fornitore non valido");

            var x = await db.ArticoliFornitori.FirstOrDefaultAsync(f => f.ArticoloId == id && f.SoggettoId == soggettoId, ct);
            var nuovo = x is null;
            x ??= new ArticoloFornitore { ArticoloId = id, SoggettoId = soggettoId };

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // Il precedente preferito si libera prima: l'indice unico non ne ammette due.
            if (req.Preferito && !x.Preferito)
                await db.ArticoliFornitori.Where(f => f.ArticoloId == id && f.Preferito)
                    .ExecuteUpdateAsync(u => u.SetProperty(f => f.Preferito, false)
                        .SetProperty(f => f.ModificatoDaId, ctx.DipendenteId), ct);

            x.CodiceFornitore = string.IsNullOrWhiteSpace(req.CodiceFornitore) ? null : req.CodiceFornitore.Trim();
            x.Prezzo = req.Prezzo!.Value;
            x.GiorniConsegna = req.GiorniConsegna;
            x.Preferito = req.Preferito;
            x.AggiornatoIl = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            x.Firma(ctx, nuovo);
            if (nuovo) db.ArticoliFornitori.Add(x);
            if (await db.SalvaOConflittoAsync(Cambiati, ct) is { } conflitto) return conflitto;
            await tx.CommitAsync(ct);
            return Results.Ok(await Dto(db, id).ToListAsync(ct));
        }).Valida<FornitoreArticoloRequest>();

        g.MapDelete("/{id:int}/fornitori/{soggettoId:int}", async (int id, int soggettoId, AllestimentiDbContext db,
            CancellationToken ct) =>
            await db.ArticoliFornitori.Where(f => f.ArticoloId == id && f.SoggettoId == soggettoId)
                .ExecuteDeleteAsync(ct) > 0
                ? Results.NoContent()
                : Results.NotFound());
    }

    private static IQueryable<FornitoreArticoloDto> Dto(AllestimentiDbContext db, int articoloId) =>
        from f in db.ArticoliFornitori.AsNoTracking()
        join s in db.Soggetti on f.SoggettoId equals s.Id
        where f.ArticoloId == articoloId
        orderby f.Preferito descending, s.NomeCompleto, s.Id
        select new FornitoreArticoloDto(s.Id, s.NomeCompleto, f.CodiceFornitore, f.Prezzo, f.GiorniConsegna, f.Preferito,
            f.AggiornatoIl);
}
