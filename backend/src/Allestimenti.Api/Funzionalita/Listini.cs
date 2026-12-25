using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record ListinoElencoDto(int Id, string Nome, string? Descrizione, bool Attivo, int NumeroPrezzi);

public record ListinoDto(int Id, string Nome, string? Descrizione, bool Attivo, uint Xmin);

/// <param name="Attivo">Assente: attivo alla creazione, invariato in modifica.</param>
public record ListinoRequest(string Nome, string? Descrizione = null, bool? Attivo = null, uint Xmin = 0);

/// <param name="Prezzo">Null se nel listino l'articolo non ha un prezzo: vale il prezzo base.</param>
/// <param name="Margine">Percentuale sul prezzo che vale per il listino.</param>
public record PrezzoListinoDto(int ArticoloId, string Codice, string Descrizione, string Unita, decimal PrezzoBase,
    decimal? Prezzo, decimal? Costo, decimal? Margine);

public record PrezzoListinoRequest(decimal? Prezzo);

public sealed class ListinoValidator : AbstractValidator<ListinoRequest>
{
    public ListinoValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Indica il nome").MaximumLength(100);
        RuleFor(x => x.Descrizione).MaximumLength(500);
    }
}

public sealed class PrezzoListinoValidator : AbstractValidator<PrezzoListinoRequest>
{
    public PrezzoListinoValidator()
    {
        RuleFor(x => x.Prezzo).NotNull().WithMessage("Indica il prezzo");
        RuleFor(x => x.Prezzo).Importo(12, 2);
    }
}

/// <summary>/aziende/{aziendaId}/gestione/listini: anagrafica dei listini di vendita e loro prezzi.</summary>
public static class ListiniEndpoints
{
    private const string Duplicato = "Esiste già un listino con questo nome (anche tra i disattivati)";
    private const string Cambiato = "Il listino è cambiato nel frattempo: ricaricalo";

    private static readonly Ordinamenti<ListinoVendita> Ordinamenti = new Ordinamenti<ListinoVendita>(x => x.Id)
        .Campo("nome", x => x.Nome);

    private static readonly Ordinamenti<Articolo> OrdinamentiPrezzi = new Ordinamenti<Articolo>(x => x.Id)
        .Campo("codice", x => x.Codice)
        .Campo("descrizione", x => x.Descrizione, x => x.Codice);

    public static void MapListini(this RouteGroupBuilder g)
    {
        g.MapGet("/", ([AsParameters] ParametriElenco p, AllestimentiDbContext db, CancellationToken ct) =>
            db.ListiniVendita.AsNoTracking()
                .Where(x => !p.SoloAttivi || x.Attivo)
                .Cerca(p.Q, x => x.Nome, x => x.Descrizione)
                .PaginaAsync(p, Ordinamenti,
                    x => new ListinoElencoDto(x.Id, x.Nome, x.Descrizione, x.Attivo, x.Prezzi.Count), ct));

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await SchedaAsync(db, id, ct) is { } x ? Results.Ok(x) : Results.NotFound());

        g.MapPost("/", (ListinoRequest req, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
            SalvaAsync(new ListinoVendita(), req, db, ctx, ct)).Valida<ListinoRequest>();

        g.MapPut("/{id:int}", async (int id, ListinoRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
        {
            if (await db.ListiniVendita.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
            if (db.Entry(x).Property<uint>(AllestimentiDbContext.Xmin).CurrentValue != req.Xmin)
                return Esiti.Conflitto(Cambiato);
            return await SalvaAsync(x, req, db, ctx, ct);
        }).Valida<ListinoRequest>();

        // Usato da un cliente o da un documento → disattivazione; mai usato → cancellazione con i suoi prezzi.
        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx, IVerificaUtilizzo verifica,
            CancellationToken ct) =>
        {
            if (await db.ListiniVendita.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
            if (await verifica.InUsoAsync(TipoAnagrafica.ListinoVendita, id, ct))
            {
                x.Attivo = false;
                x.Firma(ctx, false);
            }
            else db.ListiniVendita.Remove(x);
            return await db.SalvaOConflittoAsync(Cambiato, ct) ?? Results.NoContent();
        });

        g.MapGet("/{id:int}/prezzi", PrezziAsync);
        g.MapPut("/{id:int}/prezzi/{articoloId:int}", ImpostaAsync).Valida<PrezzoListinoRequest>();
        g.MapDelete("/{id:int}/prezzi/{articoloId:int}", async (int id, int articoloId, AllestimentiDbContext db,
            CancellationToken ct) =>
        {
            if (!await db.ListiniVendita.AnyAsync(x => x.Id == id, ct)) return Results.NotFound();
            await db.PrezziListinoVendita.Where(p => p.ListinoId == id && p.ArticoloId == articoloId).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        });
    }

    private static async Task<ListinoDto?> SchedaAsync(AllestimentiDbContext db, int id, CancellationToken ct)
        => await db.ListiniVendita.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new ListinoDto(x.Id, x.Nome, x.Descrizione, x.Attivo,
                EF.Property<uint>(x, AllestimentiDbContext.Xmin)))
            .FirstOrDefaultAsync(ct);

    private static async Task<IResult> SalvaAsync(ListinoVendita x, ListinoRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        var nuovo = x.Id == 0;
        var nome = req.Nome.Trim();
        if (await db.ListiniVendita.AnyAsync(l => l.Id != x.Id && l.Nome.ToLower() == nome.ToLower(), ct))
            return Esiti.Conflitto(Duplicato);

        x.Nome = nome;
        x.Descrizione = string.IsNullOrWhiteSpace(req.Descrizione) ? null : req.Descrizione.Trim();
        x.Attivo = req.Attivo ?? x.Attivo;
        x.Firma(ctx, nuovo);
        if (nuovo) db.ListiniVendita.Add(x);
        if (await db.SalvaOConflittoAsync(Duplicato, ct) is { } conflitto) return conflitto;
        var dto = await SchedaAsync(db, x.Id, ct);
        return nuovo ? Results.Created((string?)null, dto) : Results.Ok(dto);
    }

    /// <summary>Gli articoli attivi, più quelli disattivati che hanno ancora un prezzo nel listino.</summary>
    private static async Task<IResult> PrezziAsync(int id, [AsParameters] ParametriElenco p, [FromQuery] int? categoriaId,
        [FromQuery] bool? soloImpostati, AllestimentiDbContext db, CancellationToken ct)
    {
        if (!await db.ListiniVendita.AnyAsync(x => x.Id == id, ct)) return Results.NotFound();
        var impostati = db.PrezziListinoVendita.Where(z => z.ListinoId == id);
        var q = db.Articoli.AsNoTracking()
            .Where(a => a.Attivo || impostati.Any(z => z.ArticoloId == a.Id))
            .DellaCategoria(db, categoriaId)
            .CercaArticolo(db, p.Q);
        if (soloImpostati == true) q = q.Where(a => impostati.Any(z => z.ArticoloId == a.Id));
        return await q.PaginaAsync(p, OrdinamentiPrezzi, Riga(db, id), ct);
    }

    private static System.Linq.Expressions.Expression<Func<Articolo, PrezzoListinoDto>> Riga(AllestimentiDbContext db, int id)
        => a => new PrezzoListinoDto(a.Id, a.Codice, a.Descrizione,
            db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).First(), a.PrezzoListino,
            db.PrezziListinoVendita.Where(z => z.ListinoId == id && z.ArticoloId == a.Id)
                .Select(z => (decimal?)z.Prezzo).FirstOrDefault(),
            a.Costo,
            Listino.Margine(db.PrezziListinoVendita.Where(z => z.ListinoId == id && z.ArticoloId == a.Id)
                .Select(z => (decimal?)z.Prezzo).FirstOrDefault() ?? a.PrezzoListino, a.Costo));

    private static async Task<IResult> ImpostaAsync(int id, int articoloId, PrezzoListinoRequest req,
        AllestimentiDbContext db, CancellationToken ct)
    {
        if (!await db.ListiniVendita.AnyAsync(x => x.Id == id, ct)) return Results.NotFound();
        if (!await db.Articoli.AnyAsync(a => a.Id == articoloId, ct)) return Esiti.Campo("articoloId", "Articolo non valido");

        var riga = await db.PrezziListinoVendita.FirstOrDefaultAsync(z => z.ListinoId == id && z.ArticoloId == articoloId, ct);
        if (riga is null)
        {
            riga = new PrezzoListinoVendita { ListinoId = id, ArticoloId = articoloId };
            db.PrezziListinoVendita.Add(riga);
        }
        riga.Prezzo = req.Prezzo!.Value;
        if (await db.SalvaOConflittoAsync("Il prezzo è stato impostato nel frattempo: riprova", ct) is { } conflitto)
            return conflitto;
        return Results.Ok(await db.Articoli.AsNoTracking().Where(a => a.Id == articoloId).Select(Riga(db, id)).FirstAsync(ct));
    }
}
