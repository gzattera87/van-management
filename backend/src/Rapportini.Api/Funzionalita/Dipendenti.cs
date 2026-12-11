using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Auth;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

public record DipendenteDto(int Id, string Nome, string Cognome, string Email, RuoloDipendente Ruolo, bool RegistraOre,
    decimal? CostoOrario, decimal? CostoInternoOrario, bool Attivo, bool Collegato, decimal OreGiornata);

public record DipendenteRequest(string Nome, string Cognome, string Email, RuoloDipendente Ruolo, bool RegistraOre,
    decimal? CostoOrario, decimal? CostoInternoOrario, decimal OreGiornata = 8m);

public sealed class DipendenteValidator : AbstractValidator<DipendenteRequest>
{
    public DipendenteValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Cognome).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Ruolo).IsInEnum();
        RuleFor(x => x.CostoOrario).NotNull().When(x => x.RegistraOre)
            .WithMessage("Il costo orario è obbligatorio per chi registra le ore");
        RuleFor(x => x.CostoOrario).Importo(10, 2);
        RuleFor(x => x.CostoInternoOrario).Importo(10, 2);
        RuleFor(x => x.OreGiornata).GreaterThan(0m).LessThanOrEqualTo(24m).WithMessage("Tra 0 e 24 ore")
            .PrecisionScale(4, 2, true).WithMessage("Al massimo 2 decimali");
    }
}

public static class DipendentiEndpoints
{
    public const string UltimoAmministratore = "Deve restare almeno un amministratore attivo";
    private const string EmailDuplicata = "Email già usata da un altro dipendente dell'azienda";

    public static void MapDipendenti(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (bool? attivi, RapportiniDbContext db, CancellationToken ct) =>
            await db.Dipendenti.AsNoTracking()
                .Where(d => attivi == null || d.Attivo == attivi)
                .OrderBy(d => d.Cognome).ThenBy(d => d.Nome)
                .Select(Dto).ToListAsync(ct));

        g.MapGet("/{id:int}", async (int id, RapportiniDbContext db, CancellationToken ct) =>
            await db.Dipendenti.AsNoTracking().Where(d => d.Id == id).Select(Dto).FirstOrDefaultAsync(ct)
                is { } d ? Results.Ok(d) : Results.NotFound());

        g.MapPost("/", async (DipendenteRequest req, RapportiniDbContext db, ContestoRichiesta ctx,
            CacheAccessi cache, CancellationToken ct) =>
        {
            var email = req.Email.Trim().ToLowerInvariant();
            if (await db.Dipendenti.AnyAsync(d => d.Email == email, ct)) return Esiti.Conflitto(EmailDuplicata);

            var d = new Dipendente { Email = email, ModificatoDaId = ctx.DipendenteId };
            Applica(d, req);
            await CollegaAsync(d, db, ct);
            db.Dipendenti.Add(d);
            await db.SaveChangesAsync(ct);
            cache.InvalidaAzienda(ctx.AziendaId);
            return Results.Created($"/api/v1/aziende/{ctx.AziendaId}/admin/dipendenti/{d.Id}", DtoDi(d));
        }).Valida<DipendenteRequest>();

        g.MapPut("/{id:int}", async (int id, DipendenteRequest req, RapportiniDbContext db, ContestoRichiesta ctx,
            CacheAccessi cache, TimeProvider clock, CancellationToken ct) =>
        {
            var d = await db.Dipendenti.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (d is null) return Results.NotFound();

            var email = req.Email.Trim().ToLowerInvariant();
            var cambioEmail = email != d.Email;
            if (cambioEmail && await db.Dipendenti.AnyAsync(x => x.Email == email && x.Id != id, ct))
                return Esiti.Conflitto(EmailDuplicata);
            if (d is { Attivo: true, Ruolo: RuoloDipendente.Amministratore } && req.Ruolo != RuoloDipendente.Amministratore
                && !await AltroAmministratoreAsync(db, id, ct))
                return Esiti.Conflitto(UltimoAmministratore);

            Applica(d, req);
            if (cambioEmail)
            {
                // Il collegamento all'account riparte dalla nuova email.
                d.Email = email;
                d.UtenteId = null;
                await CollegaAsync(d, db, ct);
                await RevocaInvitiAsync(db, id, clock, ct);
            }
            d.ModificatoDaId = ctx.DipendenteId;
            await db.SaveChangesAsync(ct);
            cache.InvalidaAzienda(ctx.AziendaId);
            return Results.Ok(DtoDi(d));
        }).Valida<DipendenteRequest>();

        g.MapPost("/{id:int}/disattiva", (int id, RapportiniDbContext db, ContestoRichiesta ctx, CacheAccessi cache,
            TimeProvider clock, CancellationToken ct) => ImpostaAttivoAsync(id, false, db, ctx, cache, clock, ct));
        g.MapPost("/{id:int}/riattiva", (int id, RapportiniDbContext db, ContestoRichiesta ctx, CacheAccessi cache,
            TimeProvider clock, CancellationToken ct) => ImpostaAttivoAsync(id, true, db, ctx, cache, clock, ct));
    }

    private static readonly System.Linq.Expressions.Expression<Func<Dipendente, DipendenteDto>> Dto = d =>
        new DipendenteDto(d.Id, d.Nome, d.Cognome, d.Email, d.Ruolo, d.RegistraOre,
            d.CostoOrario, d.CostoInternoOrario, d.Attivo, d.UtenteId != null, d.OreGiornata);
    private static readonly Func<Dipendente, DipendenteDto> DtoDi = Dto.Compile();

    internal static void Applica(Dipendente d, DipendenteRequest req)
    {
        d.Nome = req.Nome.Trim();
        d.Cognome = req.Cognome.Trim();
        d.Ruolo = req.Ruolo;
        d.RegistraOre = req.RegistraOre;
        d.CostoOrario = req.CostoOrario;
        d.CostoInternoOrario = req.CostoInternoOrario;
        d.OreGiornata = req.OreGiornata;
    }

    private static async Task<IResult> ImpostaAttivoAsync(int id, bool attivo, RapportiniDbContext db,
        ContestoRichiesta ctx, CacheAccessi cache, TimeProvider clock, CancellationToken ct)
    {
        var d = await db.Dipendenti.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (d is null) return Results.NotFound();
        if (!attivo && d is { Attivo: true, Ruolo: RuoloDipendente.Amministratore } && !await AltroAmministratoreAsync(db, id, ct))
            return Esiti.Conflitto(UltimoAmministratore);

        d.Attivo = attivo;
        d.ModificatoDaId = ctx.DipendenteId;
        if (!attivo) await RevocaInvitiAsync(db, id, clock, ct);
        await db.SaveChangesAsync(ct);
        cache.InvalidaAzienda(ctx.AziendaId);
        return Results.NoContent();
    }

    /// <summary>Revoca l'invito aperto del dipendente con la stessa SaveChanges della modifica che la richiede.</summary>
    private static async Task RevocaInvitiAsync(RapportiniDbContext db, int dipendenteId, TimeProvider clock,
        CancellationToken ct)
    {
        var aperti = await db.InvitiDipendenti
            .Where(i => i.DipendenteId == dipendenteId && i.UsatoIl == null && i.RevocatoIl == null).ToListAsync(ct);
        foreach (var invito in aperti) invito.RevocatoIl = clock.GetUtcNow();
    }

    private static Task<bool> AltroAmministratoreAsync(RapportiniDbContext db, int escluso, CancellationToken ct)
        => db.Dipendenti.AnyAsync(x => x.Id != escluso && x.Attivo && x.Ruolo == RuoloDipendente.Amministratore, ct);

    /// <summary>
    /// Se esiste già un account con l'email del dipendente lo collega subito, invece di attendere il suo prossimo login;
    /// salvo che quell'account sia già collegato a un altro dipendente della stessa azienda.
    /// </summary>
    internal static async Task CollegaAsync(Dipendente d, RapportiniDbContext db, CancellationToken ct)
    {
        var utenteId = await db.Utenti.Where(u => u.Email.ToLower() == d.Email)
            .OrderBy(u => u.Id).Select(u => (int?)u.Id).FirstOrDefaultAsync(ct);
        if (utenteId is null) return;
        if (await db.Dipendenti.AnyAsync(x => x.UtenteId == utenteId && x.Id != d.Id, ct)) return;
        d.UtenteId = utenteId;
    }
}
