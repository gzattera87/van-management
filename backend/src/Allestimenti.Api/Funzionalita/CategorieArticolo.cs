using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <param name="PrefissoModificabile">Falso dopo il primo codice assegnato.</param>
public record CategoriaArticoloDto(int Id, string Nome, int? CategoriaPadreId, short Ordine, bool Attivo, string Prefisso,
    bool PrefissoModificabile);

/// <summary>Ordine assente: in fondo alla creazione, invariato in modifica.</summary>
public record CategoriaArticoloRequest(string Nome, string? Prefisso = null, int? CategoriaPadreId = null,
    short? Ordine = null, bool? Attivo = null);

public sealed class CategoriaArticoloValidator : AbstractValidator<CategoriaArticoloRequest>
{
    public CategoriaArticoloValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(60);
        // La barra separa categoria e sottocategoria nell'importazione.
        RuleFor(x => x.Nome).Must(n => n is null || !n.Contains('/')).WithMessage("Il nome non può contenere \"/\"");
        RuleFor(x => x.Prefisso).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Indica il prefisso")
            .Must(p => CodiceArticolo.PrefissoValido(CodiceArticolo.Normalizza(p)))
            .WithMessage("Il prefisso ha da 1 a 6 lettere dalla A alla Z");
        RuleFor(x => x.Ordine).Must(o => o is null or >= 0).WithMessage("L'ordine non può essere negativo");
    }
}

public static class CategorieArticoloEndpoints
{
    private const string Duplicata = "Esiste già una categoria attiva con questo nome";
    private const string PrefissoUsato = "Il prefisso è già in un codice articolo: non si può più cambiare";
    private const string PrefissoOccupato = "Il prefisso è appena stato assegnato a un'altra categoria";
    private const string IndicePrefisso = "UX_CategorieArticolo_Prefisso";

    private static CategoriaArticoloDto Dto(CategoriaArticolo x) =>
        new(x.Id, x.Nome, x.CategoriaPadreId, x.Ordine, x.Attivo, x.Prefisso, x.UltimoNumero == 0);

    public static void MapCategorieArticolo(this RouteGroupBuilder g)
    {
        // Senza paginazione: sono poche e il client le mostra ad albero.
        g.MapGet("/", async (bool? attivi, AllestimentiDbContext db, CancellationToken ct) =>
            (await db.CategorieArticolo.AsNoTracking()
                .Where(x => attivi == false || x.Attivo)
                .OrderBy(x => x.Ordine).ThenBy(x => x.Nome).ThenBy(x => x.Id)
                .ToListAsync(ct)).Select(Dto).ToList());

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
            // Chi ha assegnato codici resta, anche senza più articoli: il suo prefisso non va dato a un'altra, che
            // ripartendo da 1 riuserebbe quei numeri.
            if (x.UltimoNumero > 0 || await verifica.InUsoAsync(TipoAnagrafica.CategoriaArticolo, id, ct))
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
        var prefisso = CodiceArticolo.Normalizza(req.Prefisso);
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

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!nuova && prefisso != x.Prefisso)
        {
            // La riga resta bloccata fino al commit: una creazione contemporanea non può usare il prefisso vecchio.
            var ultimo = await db.Database.SqlQuery<long>($"""
                SELECT "UltimoNumero" AS "Value" FROM "CategorieArticolo"
                WHERE "AziendaId" = {x.AziendaId} AND "Id" = {x.Id} FOR UPDATE
                """).ToListAsync(ct);
            if (ultimo.Single() > 0) return Esiti.Conflitto(PrefissoUsato);
        }
        // Anche tra le disattivate: riattivandole il prefisso non deve essere di un'altra.
        if (await db.CategorieArticolo.Where(c => c.Id != x.Id && c.Prefisso == prefisso)
                .Select(c => c.Nome).FirstOrDefaultAsync(ct) is { } altra)
            return Esiti.Conflitto($"Il prefisso {prefisso} è già della categoria \"{altra}\"");

        x.Nome = nome;
        x.Prefisso = prefisso;
        x.CategoriaPadreId = padreId;
        x.Ordine = req.Ordine ?? x.Ordine;
        x.Attivo = attivo;
        x.Firma(ctx, nuova);
        if (nuova) db.CategorieArticolo.Add(x);
        if (await db.SalvaOConflittoAsync(v => v == IndicePrefisso ? PrefissoOccupato : Duplicata, ct) is { } conflitto)
            return conflitto;
        await tx.CommitAsync(ct);
        return nuova ? Results.Created((string?)null, Dto(x)) : Results.Ok(Dto(x));
    }
}
