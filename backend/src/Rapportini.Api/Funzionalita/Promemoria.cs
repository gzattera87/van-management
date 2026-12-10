using System.Globalization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rapportini.Domain.Calendario;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Notifiche;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

public static class NotificheServiceCollectionExtensions
{
    /// <summary>Notifiche: provider "Firebase" (FCM reale) o "Fake" (solo log, per lo sviluppo locale).</summary>
    public static IServiceCollection AddNotifiche(this IServiceCollection s, IConfiguration cfg)
    {
        var opzioni = new OpzioniNotifiche
        {
            Provider = cfg["Notifiche:Provider"] is { Length: > 0 } p ? p : OpzioniNotifiche.Firebase,
            ProjectId = cfg["Firebase:ProjectId"],
            UrlApp = cfg["Notifiche:UrlApp"],
        };
        s.AddSingleton(opzioni);
        if (opzioni.Provider == OpzioniNotifiche.Fake) s.AddSingleton<IClientFcm, FakeClientFcm>();
        else s.AddSingleton<IClientFcm, FirebaseClientFcm>();
        s.AddScoped<ServizioNotifiche>();
        s.AddScoped<EsecuzionePromemoria>();
        return s;
    }
}

public record DispositivoRequest(string TokenFcm);
public record PreferenzeDto(bool PromemoriaAttivi);
/// <summary>Esito di un'esecuzione pianificata: quante notifiche preparate e quanti messaggi consegnati a FCM.</summary>
public record EsecuzionePromemoriaDto(int Notifiche, int Inviati);

public sealed class DispositivoValidator : AbstractValidator<DispositivoRequest>
{
    public DispositivoValidator()
    {
        RuleFor(x => x.TokenFcm).NotEmpty().MaximumLength(512)
            .Matches("^[A-Za-z0-9:_-]+$").WithMessage("Token non valido");
    }
}

/// <summary>/api/v1/dispositivi: i dispositivi dell'utente che ricevono le notifiche (fuori dall'azienda).</summary>
public static class DispositiviEndpoints
{
    public static void MapDispositivi(this RouteGroupBuilder g)
    {
        // Upsert: un token già noto passa all'utente corrente (stesso telefono, altro account).
        g.MapPost("/", async (DispositivoRequest req, HttpContext http, RapportiniDbContext db, ContestoRichiesta ctx,
            TimeProvider clock, CancellationToken ct) =>
        {
            var userAgent = http.Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua[..Math.Min(ua.Length, 200)] : null;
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
                catch (DbUpdateException e) when (tentativo == 0 && e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
                {
                    // Due registrazioni concorrenti dello stesso token: si rilegge e si aggiorna.
                    db.ChangeTracker.Clear();
                }
            }
        }).Valida<DispositivoRequest>();

        // Logout o promemoria disattivati sul dispositivo: si elimina solo un token proprio; 204 in ogni caso.
        g.MapDelete("/{tokenFcm}", async (string tokenFcm, RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            await db.DispositiviNotifiche.Where(d => d.TokenFcm == tokenFcm && d.UtenteId == ctx.UtenteId).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        });
    }
}

/// <summary>/aziende/{aziendaId}/preferenze: preferenze del dipendente corrente in quell'azienda.</summary>
public static class PreferenzeEndpoints
{
    public static void MapPreferenze(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
            new PreferenzeDto(await db.Dipendenti.Where(d => d.Id == ctx.DipendenteId).Select(d => d.PromemoriaAttivi).FirstAsync(ct)));

        g.MapPut("/", async (PreferenzeDto req, RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var d = await db.Dipendenti.FirstAsync(x => x.Id == ctx.DipendenteId, ct);
            d.PromemoriaAttivi = req.PromemoriaAttivi;
            await db.SaveChangesAsync(ct);
            return new PreferenzeDto(d.PromemoriaAttivi);
        });
    }
}

/// <summary>/internal/promemoria: chiamati da Cloud Scheduler (token OIDC del service account configurato).</summary>
public static class PromemoriaInterniEndpoints
{
    public static void MapPromemoriaInterni(this RouteGroupBuilder g)
    {
        g.MapPost("/esegui", async (EsecuzionePromemoria e, CancellationToken ct) => await e.GiornalieroAsync(ct));
        g.MapPost("/chiusura-mese", async (EsecuzionePromemoria e, CancellationToken ct) => await e.ChiusuraMeseAsync(ct));
    }
}

/// <summary>Testi e rotte delle notifiche.</summary>
public static class TestiNotifiche
{
    public const string Titolo = "green-sheets";
    public const string PromemoriaGiornaliero = "Non hai ancora registrato il lavoro di oggi";

    /// <summary>Con più aziende il titolo è il nome dell'azienda, così si capisce a quale si riferisce.</summary>
    public static string TitoloPer(string ragioneSociale, bool piuAziende) => piuAziende ? ragioneSociale : Titolo;

    public static string Giornaliero(string ragioneSociale, bool piuAziende)
        => piuAziende ? $"{PromemoriaGiornaliero} ({ragioneSociale})" : PromemoriaGiornaliero;

    /// <summary>"Novembre non è ancora chiuso".</summary>
    public static string ChiusuraMese(int mese, string ragioneSociale, bool piuAziende)
    {
        var nome = CultureInfo.GetCultureInfo("it-IT").DateTimeFormat.GetMonthName(mese);
        var testo = $"{char.ToUpperInvariant(nome[0])}{nome[1..]} non è ancora chiuso";
        return piuAziende ? $"{testo} ({ragioneSociale})" : testo;
    }

    /// <summary>"Luca ti ha indicato da Giulia Verdi (3 h 30): conferma".</summary>
    public static string Proposta(string mittente, string cliente, int minuti) => $"{mittente} ti ha indicato da {cliente} ({Durata(minuti)}): conferma";

    /// <summary>"3 h 30", "3 h", "45 min".</summary>
    public static string Durata(int minuti) => (minuti / 60, minuti % 60) switch
    {
        (0, var m) => $"{m} min",
        (var h, 0) => $"{h} h",
        var (h, m) => $"{h} h {m:00}",
    };

    /// <summary>"Nuovo lavoro: Giulia Verdi · gio 12/12 8:00".</summary>
    public static string LavoroAssegnato(string cliente, DateOnly data, TimeOnly? ora) => $"Nuovo lavoro: {cliente} · {Quando(data, ora)}";
    public static string LavoroSpostato(string cliente, DateOnly data, TimeOnly? ora) => $"Lavoro spostato: {cliente} · {Quando(data, ora)}";
    public static string LavoroAnnullato(string cliente, DateOnly data) => $"Lavoro annullato: {cliente} · {Quando(data, null)}";

    private static string Quando(DateOnly data, TimeOnly? ora)
    {
        var it = CultureInfo.GetCultureInfo("it-IT");
        var giorno = data.ToString("ddd dd/MM", it);
        return ora is { } o ? $"{giorno} {o.ToString("H:mm", it)}" : giorno;
    }

    public static string LinkNuovoIntervento(int aziendaId) => $"/oggi/nuovo?azienda={aziendaId}";
    public static string LinkOggi(int aziendaId, DateOnly data) => $"/oggi?azienda={aziendaId}&data={data:yyyy-MM-dd}";
    public static string LinkMese(int aziendaId) => $"/mese?azienda={aziendaId}";
}

/// <summary>
/// Esecuzioni pianificate. Scorrono le aziende attive una alla volta con filtri espliciti (IgnoreQueryFilters: qui non c'è
/// un'azienda corrente). Sono idempotenti: il job può arrivare in ritardo o ripetersi.
/// </summary>
public sealed class EsecuzionePromemoria(RapportiniDbContext db, ServizioNotifiche notifiche, TimeProvider clock,
    ILogger<EsecuzionePromemoria> log)
{
    /// <summary>
    /// Promemoria giornaliero: nei giorni lavorativi, passato l'orario dell'azienda (nel suo fuso), a chi registra ore,
    /// li vuole e oggi non ha né interventi né assenze. <see cref="Dipendente.UltimoPromemoriaIl"/> si aggiorna prima
    /// dell'invio con un UPDATE condizionato: due esecuzioni concorrenti non mandano due promemoria.
    /// </summary>
    public async Task<EsecuzionePromemoriaDto> GiornalieroAsync(CancellationToken ct)
    {
        var adesso = clock.GetUtcNow();
        var aziende = await AziendeAttiveAsync(ct);
        var piuAziende = await UtentiConPiuAziendeAsync(ct);
        int totale = 0, inviati = 0;

        foreach (var a in aziende)
        {
            var locale = TimeZoneInfo.ConvertTime(adesso, Fuso(a.FusoOrario)).DateTime;
            var oggi = DateOnly.FromDateTime(locale);
            if (!FestivitaItaliane.ELavorativo(oggi) || TimeOnly.FromDateTime(locale) < a.OrarioPromemoria) continue;

            try
            {
                var candidati = await db.Dipendenti.IgnoreQueryFilters()
                    .Where(d => d.AziendaId == a.Id && d.Attivo && d.RegistraOre && d.PromemoriaAttivi && d.UtenteId != null
                                && (d.UltimoPromemoriaIl == null || d.UltimoPromemoriaIl < oggi)
                                && !db.Interventi.IgnoreQueryFilters().Any(i => i.AziendaId == a.Id && i.DipendenteId == d.Id && i.Data == oggi)
                                && !db.Assenze.IgnoreQueryFilters().Any(x => x.AziendaId == a.Id && x.DipendenteId == d.Id && x.Data == oggi))
                    .Select(d => new { d.Id, UtenteId = d.UtenteId!.Value })
                    .ToListAsync(ct);

                var lista = new List<Notifica>();
                foreach (var c in candidati)
                {
                    var preso = await db.Dipendenti.IgnoreQueryFilters()
                        .Where(d => d.Id == c.Id && (d.UltimoPromemoriaIl == null || d.UltimoPromemoriaIl < oggi))
                        .ExecuteUpdateAsync(s => s.SetProperty(d => d.UltimoPromemoriaIl, oggi), ct);
                    if (preso == 0) continue;
                    var multi = piuAziende.Contains(c.UtenteId);
                    lista.Add(new Notifica(c.UtenteId, TestiNotifiche.TitoloPer(a.RagioneSociale, multi),
                        TestiNotifiche.Giornaliero(a.RagioneSociale, multi), TestiNotifiche.LinkNuovoIntervento(a.Id)));
                }
                totale += lista.Count;
                inviati += await notifiche.InviaAsync(lista, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "Promemoria giornaliero dell'azienda {AziendaId} non riuscito", a.Id);
            }
        }
        return new EsecuzionePromemoriaDto(totale, inviati);
    }

    /// <summary>
    /// Chiusura del mese (job del giorno 3): agli amministratori di ogni azienda il cui mese precedente (nel fuso
    /// dell'azienda) non è Chiuso. Si salta il mese in cui l'azienda non esisteva ancora.
    /// </summary>
    public async Task<EsecuzionePromemoriaDto> ChiusuraMeseAsync(CancellationToken ct)
    {
        var adesso = clock.GetUtcNow();
        var aziende = await AziendeAttiveAsync(ct);
        var piuAziende = await UtentiConPiuAziendeAsync(ct);
        int totale = 0, inviati = 0;

        foreach (var a in aziende)
        {
            var oggi = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(adesso, Fuso(a.FusoOrario)).DateTime);
            var precedente = oggi.AddMonths(-1);
            var (_, fine) = PeriodoMensile.Intervallo(precedente.Year, precedente.Month);
            if (DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(a.CreatoIl, Fuso(a.FusoOrario)).DateTime) > fine) continue;

            try
            {
                var stato = await db.PeriodiMensili.IgnoreQueryFilters()
                    .Where(p => p.AziendaId == a.Id && p.Anno == precedente.Year && p.Mese == precedente.Month)
                    .Select(p => (StatoPeriodo?)p.Stato).FirstOrDefaultAsync(ct) ?? StatoPeriodo.Aperto;
                if (stato == StatoPeriodo.Chiuso) continue;

                var amministratori = await db.Dipendenti.IgnoreQueryFilters()
                    .Where(d => d.AziendaId == a.Id && d.Attivo && d.Ruolo == RuoloDipendente.Amministratore && d.UtenteId != null)
                    .Select(d => d.UtenteId!.Value).ToListAsync(ct);
                var lista = amministratori.Select(u => new Notifica(u,
                    TestiNotifiche.TitoloPer(a.RagioneSociale, piuAziende.Contains(u)),
                    TestiNotifiche.ChiusuraMese(precedente.Month, a.RagioneSociale, piuAziende.Contains(u)),
                    TestiNotifiche.LinkMese(a.Id))).ToList();
                totale += lista.Count;
                inviati += await notifiche.InviaAsync(lista, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "Promemoria di chiusura dell'azienda {AziendaId} non riuscito", a.Id);
            }
        }
        return new EsecuzionePromemoriaDto(totale, inviati);
    }

    private sealed record AziendaPromemoria(int Id, string RagioneSociale, TimeOnly OrarioPromemoria, string FusoOrario, DateTimeOffset CreatoIl);

    private Task<List<AziendaPromemoria>> AziendeAttiveAsync(CancellationToken ct) => db.Aziende.AsNoTracking()
        .Where(a => a.Attiva).OrderBy(a => a.Id)
        .Select(a => new AziendaPromemoria(a.Id, a.RagioneSociale, a.OrarioPromemoria, a.FusoOrario, a.CreatoIl))
        .ToListAsync(ct);

    /// <summary>Utenti dipendenti attivi di più aziende attive: nelle loro notifiche compare il nome dell'azienda.</summary>
    private async Task<HashSet<int>> UtentiConPiuAziendeAsync(CancellationToken ct) => (await db.Dipendenti.IgnoreQueryFilters()
        .Where(d => d.UtenteId != null && d.Attivo && d.Azienda!.Attiva)
        .GroupBy(d => d.UtenteId!.Value).Where(x => x.Count() > 1).Select(x => x.Key)
        .ToListAsync(ct)).ToHashSet();

    /// <summary>Fuso IANA dell'azienda; uno non riconosciuto (validato in scrittura) ricade sul predefinito.</summary>
    public static TimeZoneInfo Fuso(string id)
        => TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz) ? tz : TimeZoneInfo.FindSystemTimeZoneById(Azienda.FusoOrarioPredefinito);
}

/// <summary>Notifica di proposta di squadra: ai destinatari delle proposte appena create.</summary>
public static class NotificheProposte
{
    public static async Task InviaAsync(RapportiniDbContext db, ServizioNotifiche notifiche, Intervento origine,
        IReadOnlyCollection<int> destinatariIds, CancellationToken ct)
    {
        if (destinatariIds.Count == 0) return;
        var destinatari = await db.Dipendenti.AsNoTracking()
            .Where(d => destinatariIds.Contains(d.Id) && d.Attivo && d.UtenteId != null)
            .Select(d => new
            {
                UtenteId = d.UtenteId!.Value,
                // Aziende attive dell'utente: con più di una il titolo riporta il nome dell'azienda.
                Aziende = db.Dipendenti.IgnoreQueryFilters().Count(x => x.UtenteId == d.UtenteId && x.Attivo && x.Azienda!.Attiva),
            })
            .ToListAsync(ct);
        if (destinatari.Count == 0) return;
        var ragioneSociale = await db.Aziende.Where(a => a.Id == origine.AziendaId).Select(a => a.RagioneSociale).FirstAsync(ct);
        var testo = TestiNotifiche.Proposta(origine.Dipendente!.Nome, origine.Cliente!.Nome, origine.MinutiTotali);
        var link = TestiNotifiche.LinkOggi(origine.AziendaId, origine.Data);
        await notifiche.InviaAsync(destinatari
            .Select(d => new Notifica(d.UtenteId, TestiNotifiche.TitoloPer(ragioneSociale, d.Aziende > 1), testo, link)).ToList(), ct);
    }
}
