using System.Globalization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Allestimenti.Domain.Calendario;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Notifiche;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public static class NotificheServiceCollectionExtensions
{
    /// <summary>Notifiche: provider "Firebase" (FCM reale) o "Fake" (solo log, per lo sviluppo locale).</summary>
    public static IServiceCollection AddNotifiche(this IServiceCollection s, IConfiguration cfg)
    {
        var opzioni = new OpzioniNotifiche
        {
            Provider = cfg["Notifiche:Provider"] is { Length: > 0 } p ? p : OpzioniNotifiche.Firebase,
            ProjectId = cfg["Firebase:ProjectId"],
            UrlApp = cfg["App:Url"],
        };
        s.AddSingleton(opzioni);
        if (opzioni.Provider == OpzioniNotifiche.Fake) s.AddSingleton<IClientFcm, FakeClientFcm>();
        else s.AddSingleton<IClientFcm, FirebaseClientFcm>();
        s.AddScoped<ServizioNotifiche>();
        s.AddScoped<NotificheLavori>();
        s.AddScoped<EsecuzionePromemoria>();
        return s;
    }
}

public record DispositivoRequest(string TokenFcm);
public record PreferenzeDto(bool PromemoriaAttivi);
/// <summary>Quante notifiche sono state preparate e quanti messaggi consegnati a FCM.</summary>
public record EsecuzionePromemoriaDto(int Notifiche, int Inviati);

public sealed class DispositivoValidator : AbstractValidator<DispositivoRequest>
{
    public DispositivoValidator()
        => RuleFor(x => x.TokenFcm).NotEmpty().MaximumLength(512)
            .Matches("^[A-Za-z0-9:_-]+$").WithMessage("Token non valido");
}

/// <summary>/aziende/{aziendaId}/dispositivi e /preferenze: le notifiche del dipendente corrente.</summary>
public static class NotificheEndpoints
{
    public static void MapDispositivi(this RouteGroupBuilder g)
    {
        // Un token già noto passa all'utente corrente (stesso telefono, altro account).
        g.MapPost("/", async (DispositivoRequest req, HttpRequest http, AllestimentiDbContext db, ContestoRichiesta ctx,
            TimeProvider clock, CancellationToken ct) =>
        {
            var userAgent = http.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua[..Math.Min(ua.Length, 200)] : null;
            for (var tentativo = 0; ; tentativo++)
            {
                var d = await db.DispositiviNotifiche.FirstOrDefaultAsync(x => x.TokenFcm == req.TokenFcm, ct);
                if (d is null) db.DispositiviNotifiche.Add(d = new DispositivoNotifiche { TokenFcm = req.TokenFcm });
                d.UtenteId = ctx.UtenteId;
                d.UserAgent = userAgent;
                d.UltimoUsoIl = clock.GetUtcNow();
                try
                {
                    await db.SaveChangesAsync(ct);
                    return Results.NoContent();
                }
                catch (DbUpdateException e) when (tentativo == 0
                    && e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
                {
                    // Due registrazioni insieme dello stesso token: si rilegge e si aggiorna.
                    db.ChangeTracker.Clear();
                }
            }
        }).Valida<DispositivoRequest>();

        // Si elimina solo un token proprio; 204 in ogni caso.
        g.MapDelete("/{tokenFcm}", async (string tokenFcm, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            await db.DispositiviNotifiche.Where(d => d.TokenFcm == tokenFcm && d.UtenteId == ctx.UtenteId).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        });
    }

    public static void MapPreferenze(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
            new PreferenzeDto(await db.Dipendenti.Where(d => d.Id == ctx.DipendenteId).Select(d => d.PromemoriaAttivi).FirstAsync(ct)));

        g.MapPut("/", async (PreferenzeDto req, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var d = await db.Dipendenti.FirstAsync(x => x.Id == ctx.DipendenteId, ct);
            d.PromemoriaAttivi = req.PromemoriaAttivi;
            await db.SaveChangesAsync(ct);
            return new PreferenzeDto(d.PromemoriaAttivi);
        });
    }

    /// <summary>/internal/promemoria: solo Cloud Scheduler, con il token OIDC dell'account di servizio configurato.</summary>
    public static void MapPromemoriaInterni(this RouteGroupBuilder g)
    {
        g.MapPost("/esegui", async (EsecuzionePromemoria e, CancellationToken ct) => await e.GiornalieroAsync(ct));
        g.MapPost("/chiusura-mese", async (EsecuzionePromemoria e, CancellationToken ct) => await e.ChiusuraMeseAsync(ct));
    }
}

/// <summary>Rotte dell'app aperte dalle notifiche.</summary>
public static class TestiNotifiche
{
    public const string PromemoriaGiornaliero = "Non hai ancora registrato le ore di oggi";

    public static string LinkAgenda(int aziendaId, DateOnly data) => $"/officina/oggi?azienda={aziendaId}&data={data:yyyy-MM-dd}";
    public static string LinkRegistra(int aziendaId) => $"/officina/registra?azienda={aziendaId}";
    public static string LinkMese(int aziendaId, int anno, int mese) => $"/gestione/ore?azienda={aziendaId}&anno={anno}&mese={mese}";

    /// <summary>"Marzo non è ancora chiuso".</summary>
    public static string ChiusuraMese(int mese)
    {
        var nome = CultureInfo.GetCultureInfo("it-IT").DateTimeFormat.GetMonthName(mese);
        return $"{char.ToUpperInvariant(nome[0])}{nome[1..]} non è ancora chiuso";
    }
}

/// <summary>
/// Esecuzioni pianificate. Scorrono le aziende attive una alla volta con filtri espliciti (qui non c'è un'azienda
/// corrente). Il titolo della notifica è la ragione sociale, così chi ha più aziende capisce a quale si riferisce.
/// </summary>
public sealed class EsecuzionePromemoria(AllestimentiDbContext db, ServizioNotifiche notifiche, TimeProvider clock)
{
    /// <summary>
    /// Nei giorni lavorativi, passato l'orario dell'azienda, ricorda le ore a chi non ha né ore né assenze; a un
    /// collaboratore solo se quel giorno ha un lavoro pianificato. Il giorno
    /// dell'ultimo invio si segna prima di inviare: una seconda esecuzione non ripete.
    /// </summary>
    public async Task<EsecuzionePromemoriaDto> GiornalieroAsync(CancellationToken ct)
    {
        var daInviare = new List<Notifica>();
        foreach (var azienda in await AziendeAsync(ct))
        {
            var (oggi, ora) = Adesso(azienda.FusoOrario);
            if (!FestivitaItaliane.ELavorativo(oggi) || ora < azienda.OrarioPromemoria) continue;

            var candidati = await db.Dipendenti.IgnoreQueryFilters().AsNoTracking()
                .Where(d => d.AziendaId == azienda.Id && d.Attivo && d.RegistraOre && d.PromemoriaAttivi && d.UtenteId != null
                            && (d.UltimoPromemoriaIl == null || d.UltimoPromemoriaIl < oggi))
                .Where(d => !db.RegistrazioniOre.IgnoreQueryFilters().Any(r => r.DipendenteId == d.Id && r.Data == oggi))
                .Where(d => !db.Assenze.IgnoreQueryFilters().Any(a => a.DipendenteId == d.Id && a.Data == oggi))
                .Where(d => d.Rapporto != RapportoPersona.Collaboratore
                    || PianificazioneEndpoints.Previsti(db).IgnoreQueryFilters().Any(l => l.DipendenteId == d.Id && l.Data == oggi))
                .Select(d => new { d.Id, UtenteId = d.UtenteId!.Value })
                .ToListAsync(ct);
            foreach (var d in candidati)
            {
                var segnati = await db.Dipendenti.IgnoreQueryFilters()
                    .Where(x => x.Id == d.Id && (x.UltimoPromemoriaIl == null || x.UltimoPromemoriaIl < oggi))
                    .ExecuteUpdateAsync(u => u.SetProperty(x => x.UltimoPromemoriaIl, oggi), ct);
                if (segnati == 1)
                    daInviare.Add(new(d.UtenteId, azienda.RagioneSociale, TestiNotifiche.PromemoriaGiornaliero,
                        TestiNotifiche.LinkRegistra(azienda.Id)));
            }
        }
        return new(daInviare.Count, await notifiche.InviaAsync(daInviare, ct));
    }

    /// <summary>Il giorno 3 avvisa gli Amministratori se il mese precedente non è chiuso.</summary>
    public async Task<EsecuzionePromemoriaDto> ChiusuraMeseAsync(CancellationToken ct)
    {
        var daInviare = new List<Notifica>();
        foreach (var azienda in await AziendeAsync(ct))
        {
            var (oggi, _) = Adesso(azienda.FusoOrario);
            if (oggi.Day != 3) continue;
            var scorso = oggi.AddMonths(-1);
            if (await db.PeriodiMensili.IgnoreQueryFilters().AnyAsync(p => p.AziendaId == azienda.Id && p.Anno == scorso.Year
                    && p.Mese == scorso.Month && p.Stato == StatoPeriodo.Chiuso, ct)) continue;

            var amministratori = await db.Dipendenti.IgnoreQueryFilters().AsNoTracking()
                .Where(d => d.AziendaId == azienda.Id && d.Attivo && d.Ruolo == RuoloDipendente.Amministratore && d.UtenteId != null)
                .Select(d => d.UtenteId!.Value).ToListAsync(ct);
            daInviare.AddRange(amministratori.Select(u => new Notifica(u, azienda.RagioneSociale,
                TestiNotifiche.ChiusuraMese(scorso.Month), TestiNotifiche.LinkMese(azienda.Id, scorso.Year, scorso.Month))));
        }
        return new(daInviare.Count, await notifiche.InviaAsync(daInviare, ct));
    }

    private Task<List<Azienda>> AziendeAsync(CancellationToken ct)
        => db.Aziende.AsNoTracking().Where(a => a.Attiva).OrderBy(a => a.Id).ToListAsync(ct);

    private (DateOnly Oggi, TimeOnly Ora) Adesso(string fuso)
    {
        var locale = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(fuso)).DateTime;
        return (DateOnly.FromDateTime(locale), TimeOnly.FromDateTime(locale));
    }
}
