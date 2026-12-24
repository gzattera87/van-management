using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>/aziende/{aziendaId}/gestione/veicoli: anagrafica, proprietà e storico.</summary>
public static class VeicoliEndpoints
{
    private const string Duplicato = "Esiste già un veicolo con questa targa o questo telaio";

    private static readonly Ordinamenti<Veicolo> Ordinamenti = new Ordinamenti<Veicolo>(x => x.Id)
        .Campo("targa", x => x.Targa)
        .Campo("marca", x => x.Marca, x => x.Modello);

    private static Expression<Func<Veicolo, VeicoloDto>> Proiezione(AllestimentiDbContext db) => x => new VeicoloDto(x.Id,
        x.Targa, x.Telaio, x.Marca, x.Modello, x.Versione, x.Anno, x.MassaMassimaKg, x.MassaInOrdineDiMarciaKg,
        x.MassaMassimaKg - x.MassaInOrdineDiMarciaKg, x.PostiOmologati, x.Chilometri, x.ChilometriAl, x.Proprieta,
        x.ProprietarioId, db.Soggetti.Where(s => s.Id == x.ProprietarioId).Select(s => s.NomeCompleto).FirstOrDefault(),
        x.Note, x.Attivo, null, x.LunghezzaMm, x.PrimaImmatricolazione);

    public static void MapVeicoli(this RouteGroupBuilder g)
    {
        // La ricerca copre targa (anche scritta con spazi), telaio, marca, modello e nome del proprietario.
        g.MapGet("/", async ([AsParameters] ParametriElenco p, AllestimentiDbContext db, CancellationToken ct) =>
            await db.Veicoli.AsNoTracking().Where(x => !p.SoloAttivi || x.Attivo)
                .CercaOAnche(p.Q,
                    modello => x => EF.Functions.ILike(x.Targa ?? "", modello.Replace(" ", ""), @"\")
                        || EF.Functions.ILike(x.Telaio ?? "", modello.Replace(" ", ""), @"\")
                        || db.Soggetti.Any(s => s.Id == x.ProprietarioId && EF.Functions.ILike(
                            AllestimentiDbContext.SenzaAccenti(s.NomeCompleto),
                            AllestimentiDbContext.SenzaAccenti(modello), @"\")),
                    x => x.Marca, x => x.Modello, x => x.Versione)
                .PaginaAsync(p, Ordinamenti, Proiezione(db), ct));

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await SchedaAsync(db, id, ct) is { } x ? Results.Ok(x) : Results.NotFound());

        g.MapPost("/", (VeicoloRequest req, AllestimentiDbContext db, ContestoRichiesta ctx, IAziendaCorrente azienda,
                TimeProvider clock, CancellationToken ct) =>
            SalvaAsync(new Veicolo(), req, db, ctx, azienda, clock, ct)).Valida<VeicoloRequest>();

        g.MapPut("/{id:int}", async (int id, VeicoloRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
                IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct) =>
            await db.Veicoli.FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? await SalvaAsync(x, req, db, ctx, azienda, clock, ct)
                : Results.NotFound()).Valida<VeicoloRequest>();

        // Con lavori collegati → disattivazione; altrimenti si cancella, con lo storico dei proprietari.
        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx, IVerificaUtilizzo verifica,
            CancellationToken ct) =>
        {
            if (await db.Veicoli.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
            if (await verifica.InUsoAsync(TipoAnagrafica.Veicolo, id, ct))
            {
                x.Attivo = false;
                x.Firma(ctx, false);
                await db.SaveChangesAsync(ct);
                return Results.Ok(new { disattivato = true });
            }
            db.Veicoli.Remove(x);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        g.MapPost("/{id:int}/passaggio", PassaggioAsync).Valida<PassaggioRequest>();
    }

    /// <summary>/aziende/{aziendaId}/gestione/soggetti/{id}/veicoli: quelli di cui è il proprietario corrente.</summary>
    public static void MapVeicoliSoggetto(this RouteGroupBuilder g)
        => g.MapGet("/{id:int}/veicoli", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.Soggetti.AnyAsync(s => s.Id == id, ct)
                ? Results.Ok(await db.Veicoli.AsNoTracking().Where(x => x.ProprietarioId == id)
                    .OrderByDescending(x => x.Attivo).ThenBy(x => x.Marca).ThenBy(x => x.Modello).ThenBy(x => x.Id)
                    .Select(Proiezione(db)).ToListAsync(ct))
                : Results.NotFound());

    private static async Task<VeicoloDto?> SchedaAsync(AllestimentiDbContext db, int id, CancellationToken ct)
    {
        if (await db.Veicoli.AsNoTracking().Where(x => x.Id == id).Select(Proiezione(db)).FirstOrDefaultAsync(ct)
            is not { } veicolo)
            return null;
        var storico = await db.ProprietaVeicoli.AsNoTracking().Where(p => p.VeicoloId == id)
            .OrderByDescending(p => p.Al == null).ThenByDescending(p => p.Dal).ThenByDescending(p => p.Id)
            .Join(db.Soggetti, p => p.SoggettoId, s => s.Id,
                (p, s) => new { p.Id, p.Dal, p.Al, p.SoggettoId, s.NomeCompleto })
            .ToListAsync(ct);
        // L'ordine si ripete in memoria: dopo la join il database non lo garantisce.
        return veicolo with
        {
            Storico = [.. storico.OrderByDescending(p => p.Al == null).ThenByDescending(p => p.Dal)
                .ThenByDescending(p => p.Id).Select(p => new ProprietaDto(p.SoggettoId, p.NomeCompleto, p.Dal, p.Al))],
        };
    }

    private static async Task<IResult> SalvaAsync(Veicolo x, VeicoloRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        var nuovo = x.Id == 0;
        var targa = req.TargaPulita;
        var telaio = req.TelaioPulito;
        var attivo = req.Attivo ?? x.Attivo;

        if (nuovo)
        {
            if (req.ProprietarioId is not { } proprietario)
                return Esiti.Campo("proprietarioId", "Indica il proprietario");
            if (!await db.Soggetti.AnyAsync(s => s.Id == proprietario, ct))
                return Esiti.Campo("proprietarioId", "Proprietario non trovato");
        }
        else if (req.ProprietarioId is { } altro && altro != x.ProprietarioId)
            return Esiti.Campo("proprietarioId", "Per cambiare proprietario registra un passaggio di proprietà");

        if (attivo && targa is not null
            && await db.Veicoli.AsNoTracking().FirstOrDefaultAsync(v => v.Id != x.Id && v.Attivo && v.Targa == targa, ct)
                is { } conTarga)
            return GiaEsistente("Esiste già un veicolo con questa targa", conTarga);
        if (telaio is not null
            && await db.Veicoli.AsNoTracking().FirstOrDefaultAsync(v => v.Id != x.Id && v.Telaio == telaio, ct)
                is { } conTelaio)
            return GiaEsistente("Esiste già un veicolo con questo telaio", conTelaio);

        static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        // La data di lettura vale per quel numero di chilometri: se non è indicata, è di oggi quando il numero cambia.
        x.ChilometriAl = req.Chilometri is null ? null
            : req.ChilometriAl ?? (req.Chilometri == x.Chilometri ? x.ChilometriAl : oggi);
        x.Chilometri = req.Chilometri;
        x.Targa = targa;
        x.Telaio = telaio;
        x.Marca = req.Marca!.Trim();
        x.Modello = req.Modello!.Trim();
        x.Versione = Pulito(req.Versione);
        x.Anno = req.Anno;
        x.MassaMassimaKg = req.MassaMassimaKg;
        x.MassaInOrdineDiMarciaKg = req.MassaInOrdineDiMarciaKg;
        x.PostiOmologati = req.PostiOmologati;
        x.LunghezzaMm = req.LunghezzaMm;
        x.PrimaImmatricolazione = req.PrimaImmatricolazione;
        x.Note = Pulito(req.Note);
        x.Attivo = attivo;
        x.Firma(ctx, nuovo);

        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        if (nuovo)
        {
            x.ProprietarioId = req.ProprietarioId;
            db.Veicoli.Add(x);
        }
        if (await db.SalvaOConflittoAsync(Duplicato, ct) is { } conflitto) return conflitto;
        if (nuovo)
        {
            db.ProprietaVeicoli.Add(Periodo(x.Id, req.ProprietarioId!.Value, oggi, ctx));
            await db.SaveChangesAsync(ct);
        }
        await transazione.CommitAsync(ct);

        var salvato = await SchedaAsync(db, x.Id, ct);
        return nuovo ? Results.Created((string?)null, salvato) : Results.Ok(salvato);
    }

    /// <summary>Chiude la proprietà corrente alla data indicata e apre quella nuova. I documenti non cambiano.</summary>
    private static async Task<IResult> PassaggioAsync(int id, PassaggioRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        if (await db.Veicoli.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
        if (!await db.Soggetti.AnyAsync(s => s.Id == req.SoggettoId, ct))
            return Esiti.Campo("soggettoId", "Proprietario non trovato");
        if (req.SoggettoId == x.ProprietarioId) return Esiti.Campo("soggettoId", "È già il proprietario");

        var dal = req.Dal!.Value;
        var corrente = await db.ProprietaVeicoli.FirstOrDefaultAsync(p => p.VeicoloId == id && p.Al == null, ct);
        if (corrente is not null && dal < corrente.Dal)
            return Esiti.Campo("dal", $"La proprietà corrente inizia il {corrente.Dal:dd/MM/yyyy}");

        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        // Prima si chiude il periodo aperto: l'indice unico ne ammette uno solo.
        if (corrente is not null)
        {
            corrente.Al = dal;
            corrente.Firma(ctx, false);
            await db.SaveChangesAsync(ct);
        }
        db.ProprietaVeicoli.Add(Periodo(id, req.SoggettoId, dal, ctx));
        x.ProprietarioId = req.SoggettoId;
        x.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync("Il proprietario è cambiato nel frattempo: ricarica e riprova", ct)
            is { } conflitto)
            return conflitto;
        await transazione.CommitAsync(ct);
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    private static ProprietaVeicolo Periodo(int veicoloId, int soggettoId, DateOnly dal, ContestoRichiesta ctx)
    {
        var p = new ProprietaVeicolo { VeicoloId = veicoloId, SoggettoId = soggettoId, Dal = dal };
        p.Firma(ctx, true);
        return p;
    }

    /// <summary>409 che dice quale veicolo ha già quel dato, così l'app può aprirlo.</summary>
    private static IResult GiaEsistente(string motivo, Veicolo altro) => Results.Problem(statusCode: 409,
        type: "conflitto",
        title: $"{motivo}: {altro.Marca} {altro.Modello} {altro.Targa ?? altro.Telaio}{(altro.Attivo ? "" : " (disattivato)")}",
        extensions: new Dictionary<string, object?> { ["veicoloId"] = altro.Id });
}
