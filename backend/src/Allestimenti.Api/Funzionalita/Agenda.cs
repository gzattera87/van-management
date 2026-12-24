using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Calendario;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Quanto serve a chi lavora: nessun prezzo né costo.</summary>
/// <param name="Registrati">Minuti delle ore già registrate a partire da questo lavoro.</param>
public record AgendaVoceDto(int LavoroId, DateOnly Data, TimeOnly? OraInizio, int Minuti, int CommessaId, short CommessaAnno,
    int CommessaNumero, string CommessaTitolo, string? Veicolo, int FaseId, string Fase, string? Note, int Registrati);

public record LinkCalendarioDto(string Url, string WebcalUrl, string GoogleUrl);

/// <summary>Agenda del dipendente, link e feed del suo calendario: solo i propri lavori.</summary>
public static class AgendaEndpoints
{
    public const int GiorniAgenda = 14;
    public const int GiorniFeedPassati = 30;
    public const int GiorniFeedFuturi = 90;
    private const string TipoCalendario = "text/calendar; charset=utf-8";

    /// <summary>/aziende/{aziendaId}/agenda: sempre e solo la propria, qualunque parametro arrivi.</summary>
    public static void MapAgenda(this RouteGroupBuilder g)
        => g.MapGet("/", async (DateOnly? dal, DateOnly? al, AllestimentiDbContext db, ContestoRichiesta ctx, TimeProvider clock,
            CancellationToken ct) =>
        {
            var da = dal ?? await db.OggiAsync(ctx.AziendaId, clock, ct);
            var a = al ?? da.AddDays(GiorniAgenda);
            if (OreEndpoints.Intervallo(da, a) is { } errore) return errore;
            return Results.Ok(await VociAsync(db, ctx.DipendenteId, da, a, ct));
        });

    /// <summary>/aziende/{aziendaId}/calendario: il link del proprio feed. Chi non registra ore non ha lavori: 404.</summary>
    public static void MapCalendario(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (HttpRequest http, AllestimentiDbContext db, ContestoRichiesta ctx, IConfiguration cfg,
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

        g.MapPost("/rigenera", async (HttpRequest http, AllestimentiDbContext db, ContestoRichiesta ctx, IConfiguration cfg,
            CancellationToken ct) =>
        {
            if (!ctx.RegistraOre) return Results.NotFound();
            var d = await db.Dipendenti.FirstAsync(x => x.Id == ctx.DipendenteId, ct);
            d.TokenCalendario = NuovoToken();
            await db.SaveChangesAsync(ct);
            return Results.Ok(Link(d.TokenCalendario, http, cfg));
        });
    }

    /// <summary>
    /// GET /calendario/{token}.ics, anonimo. Token sconosciuto, dipendente o azienda disattivati: lo stesso 404.
    /// </summary>
    public static void MapFeedCalendario(this WebApplication app)
        => app.MapGet("/calendario/{token}.ics", async (string token, HttpResponse risposta, AllestimentiDbContext db,
            ContestoRichiesta ctx, TimeProvider clock, CancellationToken ct) =>
        {
            var d = await db.Dipendenti.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.TokenCalendario == token && x.Attivo && x.Azienda!.Attiva)
                .Select(x => new { x.Id, x.AziendaId, x.Ruolo, x.RegistraOre, x.Azienda!.FusoOrario, x.Azienda.RagioneSociale })
                .FirstOrDefaultAsync(ct);
            if (d is null) return Results.NotFound();
            ctx.ImpostaAzienda(d.AziendaId, d.Id, d.Ruolo, d.RegistraOre);

            var oggi = await db.OggiAsync(d.AziendaId, clock, ct);
            var voci = await VociAsync(db, d.Id, oggi.AddDays(-GiorniFeedPassati), oggi.AddDays(GiorniFeedFuturi), ct);
            var ids = voci.Select(v => v.LavoroId).ToList();
            var versioni = await db.LavoriPianificati.AsNoTracking().Where(l => ids.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, l => new { l.Sequenza, l.ModificatoIl }, ct);

            // Il link funziona senza accesso: del cliente compare al più quanto c'è nel titolo della commessa.
            var eventi = voci.Select(v => new EventoCalendario($"lavoro-{v.LavoroId}@allestimenti", versioni[v.LavoroId].Sequenza,
                versioni[v.LavoroId].ModificatoIl, v.Data, v.OraInizio, v.Minuti,
                v.Veicolo is null ? v.Fase : $"{v.Veicolo} · {v.Fase}",
                Descrizione: $"Commessa {v.CommessaNumero}/{v.CommessaAnno}: {v.CommessaTitolo}"));
            risposta.Headers.CacheControl = "private, max-age=900";
            return Results.Text(ScrittoreICalendar.Scrivi(d.RagioneSociale,
                TimeZoneInfo.FindSystemTimeZoneById(d.FusoOrario), eventi), TipoCalendario);
        }).AllowAnonymous();

    /// <summary>I lavori della persona, esclusi quelli di commesse annullate.</summary>
    private static async Task<List<AgendaVoceDto>> VociAsync(AllestimentiDbContext db, int dipendenteId, DateOnly dal,
        DateOnly al, CancellationToken ct)
        => await (from l in db.LavoriPianificati.AsNoTracking()
                  join f in db.FasiCommessa on l.FaseId equals f.Id
                  join c in db.Commesse on f.CommessaId equals c.Id
                  where l.DipendenteId == dipendenteId && l.Data >= dal && l.Data <= al && c.Stato != StatoCommessa.Annullata
                  orderby l.Data, l.OraInizio, l.Id
                  select new AgendaVoceDto(l.Id, l.Data, l.OraInizio, l.Minuti, c.Id, c.Anno, c.Numero, c.Titolo,
                      db.Veicoli.Where(v => v.Id == c.VeicoloId).Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio))
                          .FirstOrDefault(),
                      f.Id, f.Descrizione, l.Note,
                      db.RegistrazioniOre.Where(r => r.LavoroPianificatoId == l.Id).Sum(r => (int?)r.Minuti) ?? 0))
            .ToListAsync(ct);

    private static string NuovoToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>L'indirizzo dell'API: configurato, altrimenti quello della richiesta (https fuori dal proprio computer).</summary>
    private static LinkCalendarioDto Link(string token, HttpRequest http, IConfiguration cfg)
    {
        var radice = cfg["Api:Url"] is { Length: > 0 } u ? u.TrimEnd('/')
            : $"{(http.Host.Host == "localhost" ? http.Scheme : "https")}://{http.Host}";
        var url = $"{radice}/calendario/{token}.ics";
        var webcal = new StringBuilder("webcal").Append(url.AsSpan(url.IndexOf(':'))).ToString();
        return new LinkCalendarioDto(url, webcal, $"https://calendar.google.com/calendar/r?cid={Uri.EscapeDataString(webcal)}");
    }
}
