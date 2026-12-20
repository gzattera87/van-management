using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>
/// /aziende/{aziendaId}/commesse: le commesse viste da chi lavora in officina, per tutti i ruoli. I DTO non hanno
/// campi per prezzi, costi, ricavi, acconti né note interne.
/// </summary>
public static class LavoriOfficinaEndpoints
{
    private static readonly StatoCommessa[] Visibili =
        [StatoCommessa.DaIniziare, StatoCommessa.InLavorazione, StatoCommessa.Sospesa, StatoCommessa.Completata];

    public static void MapLavoriOfficina(this RouteGroupBuilder g)
    {
        g.MapGet("/", ElencoAsync);
        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await DettaglioAsync(db, id, ct) is { } x ? Results.Ok(x) : Results.NotFound());
        g.MapPost("/{id:int}/fasi/{faseId:int}/stato", CambiaFaseAsync).Valida<StatoFaseRequest>();
        g.MapFotoCommessa();
    }

    /// <summary>Prima quelle in lavorazione, poi per consegna prevista (le senza data in fondo).</summary>
    private static async Task<IResult> ElencoAsync(AllestimentiDbContext db, CancellationToken ct)
    {
        var elenco = await db.Commesse.AsNoTracking().Where(c => Visibili.Contains(c.Stato))
            .OrderBy(c => c.Stato == StatoCommessa.InLavorazione ? 0 : 1)
            .ThenBy(c => c.ConsegnaPrevista == null).ThenBy(c => c.ConsegnaPrevista).ThenBy(c => c.Id)
            .Take(200)
            .Select(c => new LavoroDto(c.Id, c.Anno, c.Numero, c.Tipo, c.Stato, c.Titolo,
                db.Soggetti.Where(s => s.Id == c.SoggettoId).Select(s => s.NomeCompleto).First(),
                db.Veicoli.Where(v => v.Id == c.VeicoloId).Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio))
                    .FirstOrDefault(),
                c.ArrivoPrevisto, c.ConsegnaPrevista, c.NoteOfficina,
                c.Fasi.Count(f => f.Stato == StatoFase.Fatta), c.Fasi.Count()))
            .ToListAsync(ct);
        return Results.Ok(elenco);
    }

    internal static async Task<LavoroDettaglioDto?> DettaglioAsync(AllestimentiDbContext db, int id, CancellationToken ct)
    {
        var c = await db.Commesse.AsNoTracking().Where(x => x.Id == id && Visibili.Contains(x.Stato))
            .FirstOrDefaultAsync(ct);
        if (c is null) return null;
        var fasi = await db.FasiCommessa.AsNoTracking().Where(f => f.CommessaId == id).OrderBy(f => f.Ordine)
            .ThenBy(f => f.Id).ToListAsync(ct);
        var nomi = await CommesseEndpoints.NomiDipendentiAsync(db, fasi.Select(f => f.FattaDaId), ct);
        var cliente = await db.Soggetti.Where(s => s.Id == c.SoggettoId).Select(s => s.NomeCompleto).FirstAsync(ct);
        var veicolo = await db.Veicoli.Where(v => v.Id == c.VeicoloId)
            .Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio)).FirstOrDefaultAsync(ct);
        return new LavoroDettaglioDto(c.Id, c.Anno, c.Numero, c.Tipo, c.Stato, c.Titolo, cliente, veicolo,
            c.ArrivoPrevisto, c.ConsegnaPrevista, c.NoteOfficina, fasi.Count(f => f.Stato == StatoFase.Fatta), fasi.Count,
            [
                .. fasi.Select(f => new FaseLavoroDto(f.Id, f.Descrizione, f.MinutiPrevisti, f.Stato, f.FattaIl,
                    f.FattaDaId is { } d ? nomi.GetValueOrDefault(d) : null)),
            ]);
    }

    private static async Task<IResult> CambiaFaseAsync(int id, int faseId, StatoFaseRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var c = await db.Commesse.Include(x => x.Fasi)
            .FirstOrDefaultAsync(x => x.Id == id && Visibili.Contains(x.Stato), ct);
        if (c is null || c.Fasi.FirstOrDefault(f => f.Id == faseId) is not { } fase) return Results.NotFound();
        if (c.Stato == StatoCommessa.Completata)
            return Esiti.Conflitto("La commessa è completata: chiedi all'ufficio di riaprirla");

        fase.Stato = req.Stato;
        if (req.Stato == StatoFase.Fatta)
        {
            fase.FattaIl = clock.GetUtcNow();
            fase.FattaDaId = ctx.DipendenteId;
        }
        else
        {
            fase.FattaIl = null;
            fase.FattaDaId = null;
        }
        // La prima fase iniziata mette in lavorazione una commessa che ha già il veicolo.
        if (c.Stato == StatoCommessa.DaIniziare && c.VeicoloId is not null && req.Stato != StatoFase.DaFare)
        {
            c.Stato = StatoCommessa.InLavorazione;
            c.ArrivatoIl ??= await db.OggiAsync(azienda.Id, clock, ct);
            c.Firma(ctx, false);
        }
        if (await db.SalvaOConflittoAsync("I dati sono cambiati nel frattempo: ricarica e riprova", ct) is { } conflitto)
            return conflitto;
        return Results.Ok(await DettaglioAsync(db, id, ct));
    }
}
