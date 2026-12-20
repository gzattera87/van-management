using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record UnitaMisuraDto(int Id, string Sigla, string? Descrizione, short Ordine, short Decimali, bool Sistema, bool Attivo);
/// <summary>Ordine, Decimali e Attivo assenti: restano quelli di prima (alla creazione: in fondo, 0, attiva).</summary>
public record UnitaMisuraRequest(string Sigla, string? Descrizione, bool? Attivo, short? Decimali = null, short? Ordine = null);

public sealed class UnitaMisuraValidator : AbstractValidator<UnitaMisuraRequest>
{
    public UnitaMisuraValidator()
    {
        // I limiti valgono sul testo salvato, cioè senza spazi ai bordi.
        RuleFor(x => x.Sigla).NotEmpty().Must(s => s is null || s.Trim().Length <= 15)
            .WithMessage("La sigla ha al massimo 15 caratteri");
        RuleFor(x => x.Descrizione).Must(d => d is null || d.Trim().Length <= 60)
            .WithMessage("La descrizione ha al massimo 60 caratteri");
        RuleFor(x => x.Decimali).Must(d => d is null or (>= 0 and <= 3)).WithMessage("I decimali vanno da 0 a 3");
        RuleFor(x => x.Ordine).Must(o => o is null or >= 0).WithMessage("L'ordine non può essere negativo");
    }
}

public static class UnitaMisuraEndpoints
{
    private const string SiglaDuplicata = "Esiste già un'unità attiva con questa sigla";
    private const string OreNonModificabili = "L'unità delle ore non è modificabile";

    private static readonly Ordinamenti<UnitaMisura> Ordinamenti = new Ordinamenti<UnitaMisura>(x => x.Id)
        .Campo("ordine", x => x.Ordine, x => x.Sigla)
        .Campo("sigla", x => x.Sigla)
        .Campo("descrizione", x => x.Descrizione, x => x.Sigla)
        .Campo("decimali", x => x.Decimali, x => x.Sigla);

    public static void MapUnitaMisura(this RouteGroupBuilder g)
    {
        g.MapGet("/", ([AsParameters] ParametriElenco p, AllestimentiDbContext db, CancellationToken ct) =>
            db.UnitaMisura.AsNoTracking()
                .Where(x => !p.SoloAttivi || x.Attivo)
                .Cerca(p.Q, x => x.Sigla, x => x.Descrizione)
                .PaginaAsync(p, Ordinamenti, x => new UnitaMisuraDto(x.Id, x.Sigla, x.Descrizione, x.Ordine,
                    x.Decimali, x.Sistema, x.Attivo), ct));

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.UnitaMisura.AsNoTracking().Where(x => x.Id == id)
                .Select(x => new UnitaMisuraDto(x.Id, x.Sigla, x.Descrizione, x.Ordine, x.Decimali, x.Sistema, x.Attivo))
                .FirstOrDefaultAsync(ct) is { } dto ? Results.Ok(dto) : Results.NotFound());

        g.MapPost("/", async (UnitaMisuraRequest req, AllestimentiDbContext db, CancellationToken ct) =>
        {
            var x = new UnitaMisura { Ordine = await ProssimoOrdineAsync(db, ct) };
            return await SalvaAsync(x, req, db, ct);
        }).Valida<UnitaMisuraRequest>();

        g.MapPut("/{id:int}", async (int id, UnitaMisuraRequest req, AllestimentiDbContext db, CancellationToken ct) =>
        {
            if (await db.UnitaMisura.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
            return x.Sistema ? Esiti.Campo("sigla", OreNonModificabili) : await SalvaAsync(x, req, db, ct);
        }).Valida<UnitaMisuraRequest>();

        // In uso → disattivazione (200 { disattivato: true }); mai usata → cancellazione (204).
        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, IVerificaUtilizzo verifica, CancellationToken ct) =>
        {
            if (await db.UnitaMisura.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
            if (x.Sistema) return Esiti.Campo("id", OreNonModificabili);
            if (await verifica.InUsoAsync(TipoAnagrafica.UnitaMisura, id, ct))
            {
                x.Attivo = false;
                await db.SaveChangesAsync(ct);
                return Results.Ok(new { disattivato = true });
            }
            db.UnitaMisura.Remove(x);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    private static async Task<IResult> SalvaAsync(UnitaMisura x, UnitaMisuraRequest req, AllestimentiDbContext db,
        CancellationToken ct)
    {
        var sigla = req.Sigla.Trim();
        var attivo = req.Attivo ?? x.Attivo;
        if (attivo && await db.UnitaMisura.AnyAsync(u => u.Attivo && u.Id != x.Id && u.Sigla.ToLower() == sigla.ToLower(), ct))
            return Esiti.Conflitto(SiglaDuplicata);

        x.Sigla = sigla;
        x.Descrizione = string.IsNullOrWhiteSpace(req.Descrizione) ? null : req.Descrizione.Trim();
        x.Attivo = attivo;
        x.Decimali = req.Decimali ?? x.Decimali;
        x.Ordine = req.Ordine ?? x.Ordine;

        var nuova = x.Id == 0;
        if (nuova) db.UnitaMisura.Add(x);
        await db.SaveChangesAsync(ct);
        var dto = new UnitaMisuraDto(x.Id, x.Sigla, x.Descrizione, x.Ordine, x.Decimali, x.Sistema, x.Attivo);
        return nuova ? Results.Created((string?)null, dto) : Results.Ok(dto);
    }

    internal static async Task<short> ProssimoOrdineAsync(AllestimentiDbContext db, CancellationToken ct)
        => (short)((await db.UnitaMisura.MaxAsync(x => (short?)x.Ordine, ct) ?? -1) + 1);
}
