using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;
using System.Security.Claims;

namespace Rapportini.Api.Auth;

/// <summary>
/// Sul gruppo /aziende/{aziendaId}: l'utente deve essere Dipendente attivo di un'azienda
/// attiva, altrimenti 404. Valorizza IAziendaCorrente/IDipendenteCorrente e il claim di ruolo.
/// È un middleware (e non un endpoint filter) perché deve precedere UseAuthorization:
/// la policy "Amministratore" legge il claim di ruolo.
/// </summary>
public sealed class MembroAziendaMiddleware(RequestDelegate next)
{
    public const string ClaimRuolo = "ruolo_azienda";

    public async Task InvokeAsync(HttpContext ctx, RapportiniDbContext db, ContestoRichiesta contesto, CacheAccessi cache)
    {
        if (ctx.User.Identity?.IsAuthenticated != true
            || ctx.GetRouteValue("aziendaId") is not { } raw)
        {
            await next(ctx);
            return;
        }

        if (!int.TryParse(raw.ToString(), out var aziendaId) || contesto.UtenteId == 0)
        {
            await NonTrovato(ctx);
            return;
        }

        var utenteId = contesto.UtenteId;
        var membro = await cache.MembroAsync(utenteId, aziendaId, async () =>
            await db.Dipendenti.IgnoreQueryFilters()
                .Where(d => d.AziendaId == aziendaId && d.UtenteId == utenteId && d.Attivo && d.Azienda!.Attiva)
                .Select(d => new MembroInfo(d.Id, d.Ruolo, d.RegistraOre))
                .FirstOrDefaultAsync(ctx.RequestAborted));

        if (membro is null)
        {
            await NonTrovato(ctx);
            return;
        }

        contesto.ImpostaAzienda(aziendaId, membro.DipendenteId, membro.Ruolo, membro.RegistraOre);
        ctx.User.AddIdentity(new ClaimsIdentity([new Claim(ClaimRuolo, membro.Ruolo.ToString())]));
        await next(ctx);
    }

    private static Task NonTrovato(HttpContext ctx)
    {
        ctx.Response.StatusCode = 404;
        return ctx.Response.WriteAsJsonAsync(new Microsoft.AspNetCore.Mvc.ProblemDetails
        {
            Status = 404, Title = "Risorsa non trovata", Type = "non-trovato",
        }, options: null, contentType: "application/problem+json");
    }
}
