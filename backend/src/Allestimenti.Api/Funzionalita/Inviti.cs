using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Allestimenti.Api.Auth;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record InvitoDto(int Id, string Link, DateTimeOffset ScadeIl, DateTimeOffset CreatoIl, string CreatoDaNome);

public record AnteprimaInvitoDto(int AziendaId, string RagioneSociale, string NomeDipendente, string InvitanteNome,
    DateTimeOffset ScadeIl, bool GiaCollegato);

public record InvitoAccettatoDto(int AziendaId);

/// <summary>Inviti personali dei dipendenti: gestione (Amministratore), anteprima e accettazione (chi ha il link).</summary>
public static class InvitiEndpoints
{
    public const string PolicyLimite = "inviti";
    public const int TentativiAlMinuto = 10;
    private const string GiaCollegato = "Il dipendente ha già un account collegato";
    private const string Disattivato = "Il dipendente è disattivato";
    private const string AccountGiaDipendente = "Il tuo account è già collegato a un altro dipendente di questa azienda";
    private const string EmailGiaUsata = "Email già usata da un altro dipendente dell'azienda";

    /// <summary>Limite contro i tentativi ripetuti: per utente Firebase o, in mancanza, per IP.</summary>
    public static IServiceCollection AddLimiteInviti(this IServiceCollection services)
        => services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (c, _) => await Results.Problem(statusCode: StatusCodes.Status429TooManyRequests,
                title: "Troppi tentativi: riprova tra un minuto", type: "troppi-tentativi").ExecuteAsync(c.HttpContext);
            o.AddPolicy(PolicyLimite, http => RateLimitPartition.GetFixedWindowLimiter(
                http.User.FindFirstValue("sub") ?? http.Connection.RemoteIpAddress?.ToString() ?? "",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = TentativiAlMinuto, Window = TimeSpan.FromMinutes(1) }));
        });

    /// <summary>/aziende/{aziendaId}/admin/dipendenti/{id}/invito.</summary>
    public static void MapInvitoDipendente(this RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}/invito", async (int id, HttpContext http, AllestimentiDbContext db, LinkApp link,
            TimeProvider clock, CancellationToken ct) =>
        {
            if (!await db.Dipendenti.AnyAsync(d => d.Id == id, ct)) return Results.NotFound();
            var adesso = clock.GetUtcNow();
            var invito = await db.InvitiDipendenti.AsNoTracking().Include(i => i.CreatoDa)
                .Where(i => i.DipendenteId == id && i.UsatoIl == null && i.RevocatoIl == null && i.ScadeIl > adesso
                    && i.Dipendente!.Attivo && i.Dipendente.UtenteId == null)
                .FirstOrDefaultAsync(ct);
            return invito is null ? Results.NoContent() : Results.Ok(Dto(invito, invito.CreatoDa!, http, link));
        });

        g.MapPost("/{id:int}/invito", async (int id, HttpContext http, AllestimentiDbContext db, ContestoRichiesta ctx,
            LinkApp link, TimeProvider clock, CancellationToken ct) =>
        {
            var d = await db.Dipendenti.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (d is null) return Results.NotFound();
            if (d.UtenteId is not null) return Esiti.Conflitto(GiaCollegato);
            if (!d.Attivo) return Esiti.Conflitto(Disattivato);

            var adesso = clock.GetUtcNow();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // La revoca precede l'inserimento: l'indice univoco ammette un solo invito aperto per dipendente.
            await RevocaApertiAsync(db, id, adesso, ct);
            var invito = new InvitoDipendente
            {
                DipendenteId = id, CreatoDaId = ctx.DipendenteId,
                Codice = GeneratoreCodici.Nuovo(InvitoDipendente.LunghezzaCodice * 3 / 4),
                ScadeIl = adesso + InvitoDipendente.Validita,
            };
            db.InvitiDipendenti.Add(invito);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            var autore = await db.Dipendenti.AsNoTracking().FirstAsync(x => x.Id == ctx.DipendenteId, ct);
            return Results.Created($"/api/v1/aziende/{ctx.AziendaId}/admin/dipendenti/{id}/invito",
                Dto(invito, autore, http, link));
        });

        g.MapDelete("/{id:int}/invito", async (int id, AllestimentiDbContext db, TimeProvider clock, CancellationToken ct) =>
            await RevocaApertiAsync(db, id, clock.GetUtcNow(), ct) > 0 ? Results.NoContent() : Results.NotFound());
    }

    /// <summary>/inviti: fuori dal gruppo azienda, quindi le query ignorano il filtro sull'azienda corrente.</summary>
    public static void MapInviti(this RouteGroupBuilder g)
    {
        g.MapGet("/{codice}", async (string codice, AllestimentiDbContext db, ContestoRichiesta ctx, TimeProvider clock,
            CancellationToken ct) =>
        {
            var utenteId = ctx.UtenteId;
            // Vale anche per chi è già collegato a quel dipendente (es. per email, al primo accesso): l'app offre "Apri".
            var invito = await Aperti(db, codice, clock.GetUtcNow())
                .Where(i => i.Dipendente!.UtenteId == null || i.Dipendente.UtenteId == utenteId)
                .Select(i => new
                {
                    i.AziendaId,
                    db.Aziende.First(a => a.Id == i.AziendaId).RagioneSociale,
                    i.Dipendente!.Nome, i.Dipendente.Cognome,
                    InvitanteNome = i.CreatoDa!.Nome, InvitanteCognome = i.CreatoDa.Cognome,
                    i.ScadeIl,
                    GiaCollegato = i.Dipendente.UtenteId == utenteId,
                })
                .FirstOrDefaultAsync(ct);
            return invito is null ? NonValido() : Results.Ok(new AnteprimaInvitoDto(invito.AziendaId, invito.RagioneSociale,
                NomeCompleto(invito.Nome, invito.Cognome), NomeCompleto(invito.InvitanteNome, invito.InvitanteCognome),
                invito.ScadeIl, invito.GiaCollegato));
        });

        g.MapPost("/{codice}/accetta", async (string codice, AllestimentiDbContext db, ContestoRichiesta ctx,
            CacheAccessi cache, TimeProvider clock, CancellationToken ct) =>
        {
            var adesso = clock.GetUtcNow();
            var utenteId = ctx.UtenteId;
            var email = ctx.Email.ToLowerInvariant();
            var invito = await Aperti(db, codice, adesso).Where(i => i.Dipendente!.UtenteId == null)
                .Select(i => new { i.Id, i.AziendaId, i.DipendenteId })
                .FirstOrDefaultAsync(ct);
            if (invito is null) return NonValido();

            // Questi conflitti non consumano l'invito.
            var altri = db.Dipendenti.IgnoreQueryFilters()
                .Where(d => d.AziendaId == invito.AziendaId && d.Id != invito.DipendenteId);
            if (await altri.AnyAsync(d => d.UtenteId == utenteId, ct)) return Esiti.Conflitto(AccountGiaDipendente);
            if (await altri.AnyAsync(d => d.Email == email, ct)) return Esiti.Conflitto(EmailGiaUsata);

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // Aggiornamenti condizionati: di due accettazioni insieme, la seconda non trova più la riga.
            var usati = await db.InvitiDipendenti.IgnoreQueryFilters()
                .Where(i => i.Id == invito.Id && i.UsatoIl == null && i.RevocatoIl == null && i.ScadeIl > adesso)
                .ExecuteUpdateAsync(u => u.SetProperty(i => i.UsatoIl, adesso)
                    .SetProperty(i => i.UsatoDaUtenteId, utenteId).SetProperty(i => i.ModificatoIl, adesso), ct);
            if (usati == 0) return NonValido();
            try
            {
                var collegati = await db.Dipendenti.IgnoreQueryFilters()
                    .Where(d => d.Id == invito.DipendenteId && d.UtenteId == null && d.Attivo)
                    .ExecuteUpdateAsync(u => u.SetProperty(d => d.UtenteId, utenteId)
                        .SetProperty(d => d.Email, email).SetProperty(d => d.ModificatoIl, adesso), ct);
                if (collegati == 0) return NonValido();
            }
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                return Esiti.Conflitto(e.ConstraintName?.Contains("Email") == true ? EmailGiaUsata : AccountGiaDipendente);
            }
            await tx.CommitAsync(ct);
            cache.InvalidaAzienda(invito.AziendaId);
            return Results.Ok(new InvitoAccettatoDto(invito.AziendaId));
        });
    }

    /// <summary>Revoca l'invito aperto del dipendente, anche se scaduto; restituisce quanti ne ha revocati.</summary>
    private static Task<int> RevocaApertiAsync(AllestimentiDbContext db, int dipendenteId, DateTimeOffset adesso,
        CancellationToken ct)
        => db.InvitiDipendenti.Where(i => i.DipendenteId == dipendenteId && i.UsatoIl == null && i.RevocatoIl == null)
            .ExecuteUpdateAsync(u => u.SetProperty(i => i.RevocatoIl, adesso).SetProperty(i => i.ModificatoIl, adesso), ct);

    /// <summary>Invito con quel codice, utilizzabile: aperto, non scaduto, dipendente e azienda attivi.</summary>
    private static IQueryable<InvitoDipendente> Aperti(AllestimentiDbContext db, string codice, DateTimeOffset adesso)
        => db.InvitiDipendenti.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.Codice == codice && i.UsatoIl == null && i.RevocatoIl == null && i.ScadeIl > adesso
                && i.Dipendente!.Attivo && db.Aziende.Any(a => a.Id == i.AziendaId && a.Attiva));

    /// <summary>Lo stesso 410 per ogni caso, codice inesistente compreso: non si distinguono i codici veri.</summary>
    private static IResult NonValido()
        => Results.Problem(statusCode: StatusCodes.Status410Gone, title: "Invito non più valido", type: "invito-non-valido");

    private static InvitoDto Dto(InvitoDipendente i, Dipendente autore, HttpContext http, LinkApp link)
        => new(i.Id, link.Invito(http.Request.Headers.Origin, i.Codice), i.ScadeIl, i.CreatoIl,
            NomeCompleto(autore.Nome, autore.Cognome));

    private static string NomeCompleto(string nome, string cognome) => $"{nome} {cognome}".Trim();
}
