using System.Text;
using Microsoft.EntityFrameworkCore;
using Rapportini.Domain;
using Rapportini.Domain.Calendario;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Notifiche;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

public record AgendaVoceDto(int LavoroId, DateOnly Data, TimeOnly? OraInizio, int ClienteId, string ClienteNome,
    int IndirizzoClienteId, string Indirizzo, string? IndirizzoEtichetta, string IndirizzoCompleto,
    List<AttivitaPrevistaDto> Attivita, string? Note, List<string> Colleghi, StatoAssegnazione Stato, int? InterventoId);

public record LinkCalendarioDto(string Url, string WebcalUrl, string GoogleUrl);

/// <summary>Agenda del dipendente, link e feed del suo calendario: solo i propri lavori, senza importi.</summary>
public static class CalendarioDipendenteEndpoints
{
    public const int GiorniAgenda = 14;
    public const int GiorniFeedPassati = 30;
    public const int GiorniFeedFuturi = 90;
    private const int DurataSenzaAttivita = 60;
    private const string TipoCalendario = "text/calendar; charset=utf-8";

    /// <summary>/aziende/{aziendaId}/agenda.</summary>
    public static void MapAgenda(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (DateOnly? dal, DateOnly? al, RapportiniDbContext db, ContestoRichiesta ctx, TimeProvider clock,
            CancellationToken ct) =>
        {
            var oggi = await LavoriPianificatiEndpoints.OggiAsync(db, ctx.AziendaId, clock, ct);
            var da = dal ?? oggi;
            var a = al ?? da.AddDays(GiorniAgenda);
            if (a < da) return Esiti.Campo("al", "La data finale precede quella iniziale");
            if (a.DayNumber - da.DayNumber >= InterventiEndpoints.GiorniMassimiElenco)
                return Esiti.Campo("al", $"Al massimo {InterventiEndpoints.GiorniMassimiElenco} giorni alla volta");

            var lavori = await LavoriDi(db, ctx.DipendenteId).Where(l => l.Data >= da && l.Data <= a).ToListAsync(ct);
            return Results.Ok(LavoriPianificatiEndpoints.Ordinati(lavori).Select(l => Voce(l, ctx.DipendenteId, oggi)).ToList());
        });

        g.MapGet("/{lavoroId:int}/ics", async (int lavoroId, RapportiniDbContext db, ContestoRichiesta ctx,
            OpzioniNotifiche opzioni, CancellationToken ct) =>
        {
            var l = await LavoriDi(db, ctx.DipendenteId).FirstOrDefaultAsync(x => x.Id == lavoroId, ct);
            if (l is null) return Results.NotFound();
            var ics = await CalendarioAsync(db, ctx.AziendaId, ctx.DipendenteId, [l], opzioni.UrlApp, ct);
            return Results.File(Encoding.UTF8.GetBytes(ics), TipoCalendario, $"lavoro-{l.Id}.ics");
        });
    }

    /// <summary>/aziende/{aziendaId}/admin/agenda: i lavori pianificati di un dipendente, nel formato dell'agenda personale.</summary>
    public static void MapAgendaAdmin(this RouteGroupBuilder g)
        => g.MapGet("/", async (int? dipendenteId, DateOnly? dal, DateOnly? al, RapportiniDbContext db, ContestoRichiesta ctx,
            TimeProvider clock, CancellationToken ct) =>
        {
            if (dipendenteId is not { } dip) return Esiti.Campo("dipendenteId", "Indica il dipendente");
            if (!await db.Dipendenti.AnyAsync(d => d.Id == dip, ct)) return Esiti.Campo("dipendenteId", "Dipendente non trovato");

            var oggi = await LavoriPianificatiEndpoints.OggiAsync(db, ctx.AziendaId, clock, ct);
            var da = dal ?? oggi;
            var a = al ?? da.AddDays(GiorniAgenda);
            if (a < da) return Esiti.Campo("al", "La data finale precede quella iniziale");
            if (a.DayNumber - da.DayNumber >= InterventiEndpoints.GiorniMassimiElenco)
                return Esiti.Campo("al", $"Al massimo {InterventiEndpoints.GiorniMassimiElenco} giorni alla volta");

            var lavori = await LavoriDi(db, dip).Where(l => l.Data >= da && l.Data <= a).ToListAsync(ct);
            return Results.Ok(LavoriPianificatiEndpoints.Ordinati(lavori).Select(l => Voce(l, dip, oggi)).ToList());
        });

    /// <summary>/aziende/{aziendaId}/calendario: il link del proprio feed. Chi non registra ore non ha lavori: 404.</summary>
    public static void MapCalendario(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (HttpContext http, RapportiniDbContext db, ContestoRichiesta ctx, IConfiguration cfg,
            TimeProvider clock, CancellationToken ct) =>
        {
            if (!ctx.RegistraOre) return Results.NotFound();
            // Creato alla prima richiesta con un UPDATE condizionato: due richieste insieme ottengono lo stesso link.
            var nuovo = NuovoToken();
            var adesso = clock.GetUtcNow();
            await db.Dipendenti.Where(d => d.Id == ctx.DipendenteId && d.TokenCalendario == null)
                .ExecuteUpdateAsync(u => u.SetProperty(d => d.TokenCalendario, nuovo).SetProperty(d => d.ModificatoIl, adesso), ct);
            var token = await db.Dipendenti.Where(d => d.Id == ctx.DipendenteId).Select(d => d.TokenCalendario).FirstAsync(ct);
            return Results.Ok(Link(token!, http, cfg));
        });

        g.MapPost("/rigenera", async (HttpContext http, RapportiniDbContext db, ContestoRichiesta ctx, IConfiguration cfg,
            CancellationToken ct) =>
        {
            if (!ctx.RegistraOre) return Results.NotFound();
            var d = await db.Dipendenti.FirstAsync(x => x.Id == ctx.DipendenteId, ct);
            d.TokenCalendario = NuovoToken();
            await db.SaveChangesAsync(ct);
            return Results.Ok(Link(d.TokenCalendario, http, cfg));
        });
    }

    /// <summary>/aziende/{aziendaId}/admin/dipendenti/{id}/calendario: l'Amministratore revoca il link di un dipendente.</summary>
    public static void MapRevocaCalendario(this RouteGroupBuilder g)
        => g.MapDelete("/{id:int}/calendario", async (int id, RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var d = await db.Dipendenti.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (d is null) return Results.NotFound();
            d.TokenCalendario = null;
            d.ModificatoDaId = ctx.DipendenteId;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

    /// <summary>
    /// GET /calendario/{token}.ics, anonimo. Token sconosciuto, dipendente o azienda disattivati: lo stesso 404.
    /// </summary>
    public static void MapFeedCalendario(this WebApplication app)
        => app.MapGet("/calendario/{token}.ics", async (string token, HttpContext http, RapportiniDbContext db,
            ContestoRichiesta ctx, TimeProvider clock, OpzioniNotifiche opzioni, CancellationToken ct) =>
        {
            var d = await db.Dipendenti.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.TokenCalendario == token && x.Attivo && x.Azienda!.Attiva)
                .Select(x => new { x.Id, x.AziendaId, x.Ruolo, x.RegistraOre })
                .FirstOrDefaultAsync(ct);
            if (d is null) return Results.NotFound();
            ctx.ImpostaAzienda(d.AziendaId, d.Id, d.Ruolo, d.RegistraOre);

            var oggi = await LavoriPianificatiEndpoints.OggiAsync(db, d.AziendaId, clock, ct);
            var da = oggi.AddDays(-GiorniFeedPassati);
            var a = oggi.AddDays(GiorniFeedFuturi);
            var lavori = await LavoriDi(db, d.Id).Where(l => l.Data >= da && l.Data <= a).ToListAsync(ct);
            http.Response.Headers.CacheControl = "private, max-age=900";
            return Results.Text(
                await CalendarioAsync(db, d.AziendaId, d.Id, LavoriPianificatiEndpoints.Ordinati(lavori), opzioni.UrlApp, ct),
                TipoCalendario);
        }).AllowAnonymous();

    /// <summary>Lavori non annullati a cui il dipendente è assegnato.</summary>
    private static IQueryable<LavoroPianificato> LavoriDi(RapportiniDbContext db, int dipendenteId)
        => LavoriPianificatiEndpoints.ConDettagli(db).AsNoTracking()
            .Where(l => l.Stato == StatoLavoroPianificato.Pianificato && l.Assegnazioni.Any(a => a.DipendenteId == dipendenteId));

    private static List<string> Colleghi(LavoroPianificato l, int dipendenteId)
        => l.Assegnazioni.Where(a => a.DipendenteId != dipendenteId).Select(a => a.Dipendente!.Nome).Order().ToList();

    private static AgendaVoceDto Voce(LavoroPianificato l, int dipendenteId, DateOnly oggi)
    {
        var mia = l.Assegnazioni.First(a => a.DipendenteId == dipendenteId);
        var ind = l.IndirizzoCliente!;
        return new AgendaVoceDto(l.Id, l.Data, l.OraInizio, l.ClienteId, l.Cliente!.Nome, l.IndirizzoClienteId,
            ind.IndirizzoCompleto, ind.Etichetta, ind.IndirizzoCompleto, LavoriPianificatiEndpoints.Attivita(l), l.Note,
            Colleghi(l, dipendenteId), LavoriPianificatiEndpoints.Stato(mia, l.Data, oggi), mia.InterventoId);
    }

    /// <summary>Stesso contenuto e stesso UID per il feed e per il file del singolo lavoro.</summary>
    private static async Task<string> CalendarioAsync(RapportiniDbContext db, int aziendaId, int dipendenteId,
        IReadOnlyList<LavoroPianificato> lavori, string? urlApp, CancellationToken ct)
    {
        var azienda = await db.Aziende.Where(a => a.Id == aziendaId).Select(a => new { a.RagioneSociale, a.FusoOrario }).FirstAsync(ct);
        return ScrittoreICalendar.Scrivi($"Lavori · {azienda.RagioneSociale}", EsecuzionePromemoria.Fuso(azienda.FusoOrario),
            lavori.Select(l => Evento(l, dipendenteId, urlApp)));
    }

    private static EventoCalendario Evento(LavoroPianificato l, int dipendenteId, string? urlApp)
    {
        var righe = LavoriPianificatiEndpoints.Attivita(l)
            .Select(a => (a.Minuti is { } m ? $"{a.Nome} {TestiNotifiche.Durata(m)}" : a.Nome)
                         + (a.Descrizione is null ? "" : $": {a.Descrizione}"))
            .ToList();
        if (l.Note is not null) righe.Add(l.Note);
        var colleghi = Colleghi(l, dipendenteId);
        if (colleghi.Count > 0) righe.Add("Con: " + string.Join(", ", colleghi));

        var minuti = l.Attivita.Sum(a => a.Minuti ?? 0);
        var etichetta = l.IndirizzoCliente!.Etichetta;
        return new EventoCalendario($"lavoro-{l.Id}@rapportini", l.Sequenza, l.ModificatoIl, l.Data, l.OraInizio,
            minuti > 0 ? minuti : DurataSenzaAttivita,
            string.IsNullOrEmpty(etichetta) ? l.Cliente!.Nome : $"{l.Cliente!.Nome} · {etichetta}",
            l.IndirizzoCliente.IndirizzoCompleto, string.Join('\n', righe),
            string.IsNullOrWhiteSpace(urlApp) ? null : urlApp.TrimEnd('/') + TestiNotifiche.LinkOggi(l.AziendaId, l.Data));
    }

    private static string NuovoToken() => GeneratoreCodici.Nuovo(32);

    /// <summary>URL pubblico dalla configurazione (Calendario:UrlBase), altrimenti dalla richiesta.</summary>
    private static LinkCalendarioDto Link(string token, HttpContext http, IConfiguration cfg)
    {
        var radice = cfg["Calendario:UrlBase"] is { Length: > 0 } configurata
            ? configurata.TrimEnd('/')
            : $"{http.Request.Scheme}://{http.Request.Host}";
        var url = $"{radice}/calendario/{token}.ics";
        var webcal = "webcal" + url[url.IndexOf("://", StringComparison.Ordinal)..];
        return new LinkCalendarioDto(url, webcal, "https://calendar.google.com/calendar/r?cid=" + Uri.EscapeDataString(webcal));
    }
}
