using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>
/// Contatti e diario di un soggetto. Le righe figlie non hanno il filtro per azienda: si passa sempre dal soggetto, che
/// ce l'ha (404 se è di un'altra azienda).
/// </summary>
public static class ContattiDiarioEndpoints
{
    private const string PrincipaleCambiato = "Il contatto principale è cambiato nel frattempo: ricarica e riprova";

    public static void MapContattiENote(this RouteGroupBuilder g)
    {
        var s = g.MapGroup("/{id:int}").AddEndpointFilter(async (ctx, next) =>
        {
            var id = int.Parse((string)ctx.HttpContext.Request.RouteValues["id"]!);
            var db = ctx.HttpContext.RequestServices.GetRequiredService<AllestimentiDbContext>();
            return await db.Soggetti.AnyAsync(x => x.Id == id, ctx.HttpContext.RequestAborted)
                ? await next(ctx)
                : Results.NotFound();
        });

        s.MapGet("/contatti", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.ContattiSoggetto.AsNoTracking().Where(c => c.SoggettoId == id)
                .OrderByDescending(c => c.Principale).ThenBy(c => c.Nome).ThenBy(c => c.Id)
                .Select(c => new ContattoDto(c.Id, c.Nome, c.Ruolo, c.Telefono, c.Email, c.Principale))
                .ToListAsync(ct));

        s.MapPost("/contatti", (int id, ContattoRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
            SalvaContattoAsync(new ContattoSoggetto { SoggettoId = id }, req, db, ctx, ct)).Valida<ContattoRequest>();

        s.MapPut("/contatti/{contattoId:int}", async (int id, int contattoId, ContattoRequest req, AllestimentiDbContext db,
            ContestoRichiesta ctx, CancellationToken ct) =>
            await db.ContattiSoggetto.FirstOrDefaultAsync(c => c.Id == contattoId && c.SoggettoId == id, ct) is { } c
                ? await SalvaContattoAsync(c, req, db, ctx, ct)
                : Results.NotFound()).Valida<ContattoRequest>();

        s.MapDelete("/contatti/{contattoId:int}", async (int id, int contattoId, AllestimentiDbContext db,
            CancellationToken ct) =>
            await db.ContattiSoggetto.Where(c => c.Id == contattoId && c.SoggettoId == id).ExecuteDeleteAsync(ct) > 0
                ? Results.NoContent()
                : Results.NotFound());

        // La più recente in cima.
        s.MapGet("/note", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.NoteSoggetto.AsNoTracking().Where(n => n.SoggettoId == id)
                .OrderByDescending(n => n.Data).ThenByDescending(n => n.Id)
                .Select(n => new NotaDto(n.Id, n.Data, n.Testo,
                    db.Dipendenti.Where(d => d.Id == n.CreatoDaId).Select(d => d.Nome + " " + d.Cognome).FirstOrDefault()))
                .ToListAsync(ct));

        s.MapPost("/note", async (int id, NotaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            TimeProvider clock, CancellationToken ct) =>
        {
            var nota = new NotaSoggetto
            {
                SoggettoId = id, Data = clock.GetUtcNow(), Testo = req.Testo.Trim(), CreatoDaId = ctx.DipendenteId,
            };
            db.NoteSoggetto.Add(nota);
            await db.SaveChangesAsync(ct);
            var autore = await db.Dipendenti.Where(d => d.Id == nota.CreatoDaId).Select(d => d.Nome + " " + d.Cognome)
                .FirstOrDefaultAsync(ct);
            return Results.Created((string?)null, new NotaDto(nota.Id, nota.Data, nota.Testo, autore));
        }).Valida<NotaRequest>();
    }

    private static async Task<IResult> SalvaContattoAsync(ContattoSoggetto c, ContattoRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        var nuovo = c.Id == 0;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Il precedente si libera prima: l'indice unico non ammette due principali, neanche per un istante.
        if (req.Principale && !c.Principale)
            await db.ContattiSoggetto.Where(x => x.SoggettoId == c.SoggettoId && x.Principale)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Principale, false), ct);

        c.Nome = req.Nome.Trim();
        c.Ruolo = Pulito(req.Ruolo);
        c.Telefono = Pulito(req.Telefono);
        c.Email = Pulito(req.Email);
        c.Principale = req.Principale;
        c.Firma(ctx, nuovo);
        if (nuovo) db.ContattiSoggetto.Add(c);
        if (await db.SalvaOConflittoAsync(PrincipaleCambiato, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        var dto = new ContattoDto(c.Id, c.Nome, c.Ruolo, c.Telefono, c.Email, c.Principale);
        return nuovo ? Results.Created((string?)null, dto) : Results.Ok(dto);
    }
}
