using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record CategoriaArticoloDto(int Id, string Nome, int? CategoriaPadreId, short Ordine, bool Attivo);

/// <summary>Ordine assente: in fondo alla creazione, invariato in modifica.</summary>
public record CategoriaArticoloRequest(string Nome, int? CategoriaPadreId = null, short? Ordine = null, bool? Attivo = null);

public sealed class CategoriaArticoloValidator : AbstractValidator<CategoriaArticoloRequest>
{
    public CategoriaArticoloValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(60);
        // La barra separa categoria e sottocategoria nell'importazione.
        RuleFor(x => x.Nome).Must(n => n is null || !n.Contains('/')).WithMessage("Il nome non può contenere \"/\"");
        RuleFor(x => x.Ordine).Must(o => o is null or >= 0).WithMessage("L'ordine non può essere negativo");
    }
}

public static class CategorieArticoloEndpoints
{
    private const string Duplicata = "Esiste già una categoria attiva con questo nome";

    private static CategoriaArticoloDto Dto(CategoriaArticolo x) =>
        new(x.Id, x.Nome, x.CategoriaPadreId, x.Ordine, x.Attivo);

    public static void MapCategorieArticolo(this RouteGroupBuilder g)
    {
        // Senza paginazione: sono poche e il client le mostra ad albero.
        g.MapGet("/", async (bool? attivi, AllestimentiDbContext db, CancellationToken ct) =>
            await db.CategorieArticolo.AsNoTracking()
                .Where(x => attivi == false || x.Attivo)
                .OrderBy(x => x.Ordine).ThenBy(x => x.Nome).ThenBy(x => x.Id)
                .Select(x => new CategoriaArticoloDto(x.Id, x.Nome, x.CategoriaPadreId, x.Ordine, x.Attivo))
                .ToListAsync(ct));

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.CategorieArticolo.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? Results.Ok(Dto(x))
                : Results.NotFound());

        g.MapPost("/", async (CategoriaArticoloRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
        {
            var x = new CategoriaArticolo { Ordine = await ProssimoOrdineAsync(db, ct) };
            return await SalvaAsync(x, req, db, ctx, ct);
        }).Valida<CategoriaArticoloRequest>();

        g.MapPut("/{id:int}", async (int id, CategoriaArticoloRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
            await db.CategorieArticolo.FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? await SalvaAsync(x, req, db, ctx, ct)
                : Results.NotFound()).Valida<CategoriaArticoloRequest>();

        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx, IVerificaUtilizzo verifica,
            CancellationToken ct) =>
        {
            if (await db.CategorieArticolo.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
            if (await db.CategorieArticolo.AnyAsync(c => c.CategoriaPadreId == id && c.Attivo, ct))
                return Esiti.Campo("id", "La categoria ha sottocategorie attive: eliminale prima");
            if (await verifica.InUsoAsync(TipoAnagrafica.CategoriaArticolo, id, ct))
            {
                x.Attivo = false;
                x.Firma(ctx, false);
                await db.SaveChangesAsync(ct);
                return Results.Ok(new { disattivato = true });
            }
            db.CategorieArticolo.Remove(x);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    internal static async Task<short> ProssimoOrdineAsync(AllestimentiDbContext db, CancellationToken ct)
        => (short)((await db.CategorieArticolo.MaxAsync(x => (short?)x.Ordine, ct) ?? -1) + 1);

    private static async Task<IResult> SalvaAsync(CategoriaArticolo x, CategoriaArticoloRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        var nuova = x.Id == 0;
        var nome = req.Nome.Trim();
        var attivo = req.Attivo ?? x.Attivo;
        var padreId = req.CategoriaPadreId;

        if (padreId is not null)
        {
            var padre = await db.CategorieArticolo.AsNoTracking().FirstOrDefaultAsync(c => c.Id == padreId, ct);
            if (padre is null || padre.Id == x.Id) return Esiti.Campo("categoriaPadreId", "Categoria non valida");
            if (padre.CategoriaPadreId is not null
                || (!nuova && await db.CategorieArticolo.AnyAsync(c => c.CategoriaPadreId == x.Id, ct)))
                return Esiti.Campo("categoriaPadreId", "Le categorie hanno al massimo due livelli");
            if (attivo && !padre.Attivo) return Esiti.Campo("categoriaPadreId", "La categoria superiore è disattivata");
        }
        if (!attivo && !nuova && await db.CategorieArticolo.AnyAsync(c => c.CategoriaPadreId == x.Id && c.Attivo, ct))
            return Esiti.Campo("attivo", "La categoria ha sottocategorie attive: disattivale prima");
        if (attivo && await db.CategorieArticolo.AnyAsync(c => c.Attivo && c.Id != x.Id && c.CategoriaPadreId == padreId
                && c.Nome.ToLower() == nome.ToLower(), ct))
            return Esiti.Conflitto(Duplicata);

        x.Nome = nome;
        x.CategoriaPadreId = padreId;
        x.Ordine = req.Ordine ?? x.Ordine;
        x.Attivo = attivo;
        x.Firma(ctx, nuova);
        if (nuova) db.CategorieArticolo.Add(x);
        if (await db.SalvaOConflittoAsync(Duplicata, ct) is { } conflitto) return conflitto;
        return nuova ? Results.Created((string?)null, Dto(x)) : Results.Ok(Dto(x));
    }
}
