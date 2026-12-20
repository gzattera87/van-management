using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Auth;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record NuovoAmministratore(string Nome, string Cognome, string Email);
public record NuovaAziendaRequest(string RagioneSociale, NuovoAmministratore Amministratore);
public record AziendaPiattaformaDto(int Id, string RagioneSociale, bool Attiva, int DipendentiAttivi, DateTimeOffset CreatoIl);

public sealed class NuovaAziendaValidator : AbstractValidator<NuovaAziendaRequest>
{
    public NuovaAziendaValidator()
    {
        RuleFor(x => x.RagioneSociale).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Amministratore).NotNull().DependentRules(() =>
        {
            RuleFor(x => x.Amministratore.Nome).NotEmpty().MaximumLength(60);
            RuleFor(x => x.Amministratore.Cognome).NotEmpty().MaximumLength(60);
            RuleFor(x => x.Amministratore.Email).NotEmpty().EmailAddress().MaximumLength(256);
        });
    }
}

public static class PiattaformaEndpoints
{
    public static void MapPiattaforma(this RouteGroupBuilder g)
    {
        g.MapGet("/aziende", async (AllestimentiDbContext db, CancellationToken ct) =>
            await db.Aziende.AsNoTracking().OrderBy(a => a.RagioneSociale)
                .Select(a => new AziendaPiattaformaDto(a.Id, a.RagioneSociale, a.Attiva,
                    db.Dipendenti.IgnoreQueryFilters().Count(d => d.AziendaId == a.Id && d.Attivo), a.CreatoIl))
                .ToListAsync(ct));

        g.MapPost("/aziende", async (NuovaAziendaRequest req, IValidator<NuovaAziendaRequest> validator,
            AllestimentiDbContext db, IDatiInizialiAzienda dati, CancellationToken ct) =>
        {
            var v = await validator.ValidateAsync(req, ct);
            if (!v.IsValid) return Results.ValidationProblem(v.ToDictionary());

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var azienda = new Azienda { RagioneSociale = req.RagioneSociale.Trim() };
            db.Aziende.Add(azienda);
            await db.SaveChangesAsync(ct);
            // Non collegato: il collegamento avviene al primo accesso con quell'email.
            db.Dipendenti.Add(new Dipendente
            {
                AziendaId = azienda.Id,
                Nome = req.Amministratore.Nome.Trim(), Cognome = req.Amministratore.Cognome.Trim(),
                Email = req.Amministratore.Email.Trim().ToLowerInvariant(),
                Ruolo = RuoloDipendente.Amministratore, RegistraOre = true,
            });
            await db.SaveChangesAsync(ct);
            await dati.CreaAsync(azienda.Id, ct);
            await tx.CommitAsync(ct);
            return Results.Created($"/api/v1/piattaforma/aziende/{azienda.Id}",
                new AziendaPiattaformaDto(azienda.Id, azienda.RagioneSociale, true, 1, azienda.CreatoIl));
        });

        g.MapPost("/aziende/{id:int}/disattiva", (int id, AllestimentiDbContext db, CacheAccessi cache, CancellationToken ct)
            => Imposta(id, false, db, cache, ct));
        g.MapPost("/aziende/{id:int}/riattiva", (int id, AllestimentiDbContext db, CacheAccessi cache, CancellationToken ct)
            => Imposta(id, true, db, cache, ct));
    }

    private static async Task<IResult> Imposta(int id, bool attiva, AllestimentiDbContext db, CacheAccessi cache, CancellationToken ct)
    {
        var azienda = await db.Aziende.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (azienda is null) return Results.NotFound();
        azienda.Attiva = attiva;
        await db.SaveChangesAsync(ct);
        cache.InvalidaAzienda(id);
        return Results.NoContent();
    }
}
