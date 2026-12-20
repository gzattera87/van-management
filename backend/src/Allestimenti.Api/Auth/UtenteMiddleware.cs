using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;
using System.Security.Claims;
using Npgsql;

namespace Allestimenti.Api.Auth;

/// <summary>
/// Dopo l'autenticazione: verifica l'email, crea/aggiorna l'Utente, collega i Dipendenti
/// con la stessa email, esegue il bootstrap della prima azienda.
/// </summary>
public sealed class UtenteMiddleware(RequestDelegate next)
{
    public const string ClaimGestore = "gestore_piattaforma";

    public async Task InvokeAsync(HttpContext ctx, AllestimentiDbContext db, ContestoRichiesta contesto,
        CacheAccessi cache, IConfiguration config, IDatiInizialiAzienda datiIniziali, TimeProvider clock)
    {
        if (ctx.User.Identity?.IsAuthenticated != true || !ctx.Request.Path.StartsWithSegments("/api"))
        {
            await next(ctx);
            return;
        }

        var uid = ctx.User.FindFirstValue("user_id") ?? ctx.User.FindFirstValue("sub");
        var email = ctx.User.FindFirstValue("email");
        var verificata = string.Equals(ctx.User.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrEmpty(uid) || string.IsNullOrEmpty(email))
        {
            await Rifiuta(ctx, 401, "Token privo di identità", "token-non-valido");
            return;
        }
        if (!verificata)
        {
            await Rifiuta(ctx, 403, "Email non verificata: conferma l'indirizzo e riprova", "email-non-verificata");
            return;
        }

        var nome = ctx.User.FindFirstValue("name");
        var ct = ctx.RequestAborted;
        var info = await cache.UtenteAsync(uid, () => SincronizzaAsync(db, config, datiIniziali, clock, uid, email, nome, ct));

        contesto.ImpostaUtente(info.Id, info.Email, info.GestorePiattaforma);
        if (info.GestorePiattaforma)
            ctx.User.AddIdentity(new ClaimsIdentity([new Claim(ClaimGestore, "true")]));

        await next(ctx);
    }

    private static async Task<UtenteInfo> SincronizzaAsync(AllestimentiDbContext db, IConfiguration config,
        IDatiInizialiAzienda datiIniziali, TimeProvider clock, string uid, string email, string? nome, CancellationToken ct)
    {
        var utente = await db.Utenti.FirstOrDefaultAsync(u => u.FirebaseUid == uid, ct);
        if (utente is null)
        {
            utente = new Utente { FirebaseUid = uid, Email = email, NomeVisualizzato = Taglia(nome, 100) };
            db.Utenti.Add(utente);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Primo accesso con più richieste insieme: l'utente l'ha appena creato un'altra richiesta.
                db.ChangeTracker.Clear();
                utente = await db.Utenti.FirstAsync(u => u.FirebaseUid == uid, ct);
            }
        }
        else if (utente.Email != email || (nome is not null && utente.NomeVisualizzato != Taglia(nome, 100)))
        {
            utente.Email = email;
            if (nome is not null) utente.NomeVisualizzato = Taglia(nome, 100);
            await db.SaveChangesAsync(ct);
        }

        var emailMin = email.ToLowerInvariant();
        var ora = clock.GetUtcNow();
        // Collega i dipendenti senza utente con la stessa email, in tutte le aziende.
        // Se l'utente è già collegato a un dipendente della stessa azienda, l'indice univoco
        // (AziendaId, UtenteId) impedisce il secondo collegamento: si salta quell'azienda.
        var daCollegare = await db.Dipendenti.IgnoreQueryFilters()
            .Where(d => d.UtenteId == null && d.Email == emailMin)
            .Where(d => !db.Dipendenti.IgnoreQueryFilters().Any(x => x.AziendaId == d.AziendaId && x.UtenteId == utente.Id))
            .Select(d => d.Id).ToListAsync(ct);
        if (daCollegare.Count > 0)
            await db.Dipendenti.IgnoreQueryFilters().Where(d => daCollegare.Contains(d.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.UtenteId, utente.Id).SetProperty(d => d.ModificatoIl, ora), ct);

        var bootstrap = config["Bootstrap:AdminEmail"];
        if (!string.IsNullOrWhiteSpace(bootstrap)
            && string.Equals(bootstrap, email, StringComparison.OrdinalIgnoreCase)
            && !await db.Aziende.AnyAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var azienda = new Azienda { RagioneSociale = "La mia azienda" };
            db.Aziende.Add(azienda);
            await db.SaveChangesAsync(ct);
            // L'eventuale dipendente con la stessa email non esiste: nessuna azienda esisteva.
            db.Dipendenti.Add(new Dipendente
            {
                AziendaId = azienda.Id, UtenteId = utente.Id, Email = emailMin,
                Nome = Taglia(nome?.Split(' ', 2)[0], 60) ?? "Amministratore",
                Cognome = Taglia(nome?.Split(' ', 2) is { Length: 2 } p ? p[1] : null, 60) ?? "",
                Ruolo = RuoloDipendente.Amministratore, RegistraOre = true,
            });
            utente.GestorePiattaforma = true;
            await db.SaveChangesAsync(ct);
            await datiIniziali.CreaAsync(azienda.Id, ct);
            await tx.CommitAsync(ct);
        }

        return new UtenteInfo(utente.Id, utente.Email, utente.GestorePiattaforma);
    }

    private static string? Taglia(string? s, int max) => s is null ? null : s.Length <= max ? s : s[..max];

    private static Task Rifiuta(HttpContext ctx, int status, string titolo, string tipo)
    {
        ctx.Response.StatusCode = status;
        return ctx.Response.WriteAsJsonAsync(new Microsoft.AspNetCore.Mvc.ProblemDetails
        {
            Status = status, Title = titolo, Type = tipo,
        }, options: null, contentType: "application/problem+json");
    }
}
