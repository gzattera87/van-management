using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>/aziende/{aziendaId}/gestione: fascicolo di collaudo delle commesse.</summary>
public static partial class FascicoliEndpoints
{
    private const string Esistente = "La commessa ha già un fascicolo";
    private const string Cambiato = "Il fascicolo è cambiato nel frattempo: ricaricalo";
    private const int MassimoVoci = 100;

    /// <summary>/gestione/commesse/{id}/fascicolo.</summary>
    public static void MapFascicoloCommessa(this RouteGroupBuilder g)
    {
        // 204: la commessa c'è ma non ha ancora un fascicolo.
        g.MapGet("/{id:int}/fascicolo", async (int id, AllestimentiDbContext db, IArchivioFile archivio, CancellationToken ct) =>
            !await db.Commesse.AnyAsync(c => c.Id == id, ct) ? Results.NotFound()
            : await SchedaAsync(db, archivio, id, ct) is { } f ? Results.Ok(f) : Results.NoContent());
        g.MapPost("/{id:int}/fascicolo", CreaAsync);
        g.MapPut("/{id:int}/fascicolo", SalvaAsync).Valida<FascicoloRequest>();
        g.MapPost("/{id:int}/fascicolo/voci", AggiungiVoceAsync).Valida<NuovaVoceRequest>();
        g.MapPut("/{id:int}/fascicolo/voci/{voceId:int}", SalvaVoceAsync).Valida<VoceFascicoloRequest>();
        g.MapPost("/{id:int}/fascicolo/voci/{voceId:int}/allegati", AllegaAsync).DisableAntiforgery();
        g.MapDelete("/{id:int}/fascicolo/voci/{voceId:int}/allegati/{allegatoId:int}", EliminaAllegatoAsync);
        g.MapGet("/{id:int}/fascicolo/voci/{voceId:int}/allegati/{allegatoId:int}/file", FileAsync);
        g.MapGet("/{id:int}/fascicolo/zip", ZipAsync);
    }

    /// <summary>/gestione/fascicoli.</summary>
    public static void MapFascicoli(this RouteGroupBuilder g) => g.MapGet("/incompleti", IncompletiAsync);

    /// <summary>La commessa su cui si può scrivere: annullata no, consegnata sì (la pratica può seguire la consegna).</summary>
    private static async Task<(Commessa? Commessa, IResult? Errore)> CommessaAsync(AllestimentiDbContext db, int id,
        CancellationToken ct)
    {
        if (await db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) is not { } c)
            return (null, Results.NotFound());
        return c.Stato == StatoCommessa.Annullata ? (null, Esiti.Conflitto("La commessa è annullata")) : (c, null);
    }

    private static async Task<(Commessa? Commessa, VoceFascicolo? Voce, IResult? Errore)> VoceAsync(AllestimentiDbContext db,
        int commessaId, int voceId, CancellationToken ct)
    {
        var (commessa, errore) = await CommessaAsync(db, commessaId, ct);
        if (errore is not null) return (null, null, errore);
        var voce = await db.Fascicoli.Where(f => f.CommessaId == commessaId).SelectMany(f => f.Voci)
            .FirstOrDefaultAsync(v => v.Id == voceId, ct);
        return voce is null ? (null, null, Results.NotFound()) : (commessa, voce, null);
    }

    private static async Task<IResult> CreaAsync(int id, NuovoFascicoloRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IArchivioFile archivio, CancellationToken ct)
    {
        var (_, errore) = await CommessaAsync(db, id, ct);
        if (errore is not null) return errore;
        if (await db.Fascicoli.AnyAsync(f => f.CommessaId == id, ct)) return Esiti.Conflitto(Esistente);
        if (await db.ModelliFascicolo.AsNoTracking().Include(m => m.Voci)
                .FirstOrDefaultAsync(m => m.Id == req.ModelloId && m.Attivo, ct) is not { } modello)
            return Esiti.Campo("modelloId", "Modello non valido");

        var fascicolo = new Fascicolo
        {
            CommessaId = id, ModelloId = modello.Id, NomeModello = modello.Nome,
            Voci = [.. modello.Voci.OrderBy(v => v.Ordine).ThenBy(v => v.Id).Select((v, i) => new VoceFascicolo
            {
                Titolo = v.Titolo, Descrizione = v.Descrizione, Obbligatoria = v.Obbligatoria,
                Riferimento = v.Riferimento, Ordine = (short)i,
            })],
        };
        fascicolo.Firma(ctx, true);
        db.Fascicoli.Add(fascicolo);
        if (await db.SalvaOConflittoAsync(Esistente, ct) is { } conflitto) return conflitto;
        return Results.Created((string?)null, await SchedaAsync(db, archivio, id, ct));
    }

    private static async Task<IResult> SalvaAsync(int id, FascicoloRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IArchivioFile archivio, CancellationToken ct)
    {
        var (_, errore) = await CommessaAsync(db, id, ct);
        if (errore is not null) return errore;
        if (await db.Fascicoli.FirstOrDefaultAsync(f => f.CommessaId == id, ct) is not { } x) return Results.NotFound();
        var voce = db.Entry(x);
        if (voce.Property<uint>(AllestimentiDbContext.Xmin).CurrentValue != req.Xmin) return Esiti.Conflitto(Cambiato);

        x.DataCollaudo = req.DataCollaudo;
        x.Esito = req.Esito;
        x.Protocollo = CommesseEndpoints.Pulito(req.Protocollo);
        x.RiservaKg = req.RiservaKg;
        x.Note = CommesseEndpoints.Pulito(req.Note);
        x.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, archivio, id, ct));
    }

    private static async Task<IResult> AggiungiVoceAsync(int id, NuovaVoceRequest req, AllestimentiDbContext db,
        IArchivioFile archivio, CancellationToken ct)
    {
        var (_, errore) = await CommessaAsync(db, id, ct);
        if (errore is not null) return errore;
        if (await db.Fascicoli.Include(f => f.Voci).FirstOrDefaultAsync(f => f.CommessaId == id, ct) is not { } x)
            return Results.NotFound();
        if (x.Voci.Count >= MassimoVoci) return Esiti.Campo("titolo", $"Al massimo {MassimoVoci} voci");
        x.Voci.Add(new VoceFascicolo
        {
            Titolo = req.Titolo.Trim(), Obbligatoria = req.Obbligatoria,
            Descrizione = CommesseEndpoints.Pulito(req.Descrizione), Riferimento = CommesseEndpoints.Pulito(req.Riferimento),
            Ordine = (short)(x.Voci.Count == 0 ? 0 : x.Voci.Max(v => v.Ordine) + 1),
        });
        await db.SaveChangesAsync(ct);
        return Results.Created((string?)null, await SchedaAsync(db, archivio, id, ct));
    }

    private static async Task<IResult> SalvaVoceAsync(int id, int voceId, VoceFascicoloRequest req, AllestimentiDbContext db,
        IArchivioFile archivio, Domain.Contesto.IAziendaCorrente azienda, CancellationToken ct)
    {
        var (_, voce, errore) = await VoceAsync(db, id, voceId, ct);
        if (errore is not null) return errore;
        // Un responsabile già assegnato resta anche se nel frattempo è stato disattivato.
        if (req.ResponsabileId is { } r && r != voce!.ResponsabileId
            && !await db.Dipendenti.AnyAsync(d => d.Id == r && d.AziendaId == azienda.Id && d.Attivo, ct))
            return Esiti.Campo("responsabileId", "Dipendente non valido");
        voce!.Stato = req.Stato;
        voce.ResponsabileId = req.ResponsabileId;
        voce.EntroIl = req.EntroIl;
        voce.Note = CommesseEndpoints.Pulito(req.Note);
        await db.SaveChangesAsync(ct);
        return Results.Ok(await SchedaAsync(db, archivio, id, ct));
    }

    private static async Task<FascicoloDto?> SchedaAsync(AllestimentiDbContext db, IArchivioFile archivio, int commessaId,
        CancellationToken ct)
    {
        var letto = await db.Fascicoli.AsNoTracking().Where(f => f.CommessaId == commessaId)
            .Select(f => new { f, Xmin = EF.Property<uint>(f, AllestimentiDbContext.Xmin) })
            .FirstOrDefaultAsync(ct);
        if (letto is null) return null;
        var x = letto.f;
        var voci = await db.VociFascicolo.AsNoTracking().Where(v => v.FascicoloId == x.Id).Include(v => v.Allegati)
            .OrderBy(v => v.Ordine).ThenBy(v => v.Id).ToListAsync(ct);
        var confermato = await db.ModelliFascicolo.Where(m => m.Id == x.ModelloId).Select(m => m.ConfermatoIl)
            .FirstOrDefaultAsync(ct);
        var nomi = await CommesseEndpoints.NomiDipendentiAsync(db, voci.Select(v => v.ResponsabileId), ct);

        var urls = new Dictionary<int, string>();
        foreach (var v in voci)
            foreach (var a in v.Allegati)
            {
                var url = await archivio.UrlFirmatoAsync(a.ChiaveFile, PreventiviEndpoints.DurataUrl, ct);
                urls[a.Id] = url.IsFile ? $"commesse/{commessaId}/fascicolo/voci/{v.Id}/allegati/{a.Id}/file" : url.AbsoluteUri;
            }

        var obbligatorie = voci.Where(v => v.Obbligatoria && v.Stato != StatoVoce.NonApplicabile).ToList();
        return new FascicoloDto(x.Id, x.CommessaId, x.NomeModello, confermato is null, x.DataCollaudo, x.Esito,
            x.Protocollo, x.RiservaKg, x.Note, letto.Xmin, obbligatorie.Count,
            obbligatorie.Count(v => v.Stato == StatoVoce.Presente), [.. voci.Where(v => v.Manca).Select(v => v.Titolo)],
            [.. voci.Select(v => new VoceFascicoloDto(v.Id, v.Titolo, v.Descrizione, v.Obbligatoria, v.Riferimento, v.Stato,
                v.ResponsabileId, v.ResponsabileId is { } r ? nomi.GetValueOrDefault(r) : null, v.EntroIl, v.Note,
                [.. v.Allegati.OrderBy(a => a.Id)
                    .Select(a => new AllegatoDto(a.Id, a.FotoId, a.NomeFile, a.TipoContenuto, a.Byte, urls[a.Id]))]))]);
    }

    /// <summary>Con voci obbligatorie mancanti e collaudo non superato, oppure con un esito negativo.</summary>
    private static async Task<IResult> IncompletiAsync(AllestimentiDbContext db, CancellationToken ct)
    {
        var fascicoli = await db.Fascicoli.AsNoTracking()
            .Where(f => db.Commesse.Any(c => c.Id == f.CommessaId && c.Stato != StatoCommessa.Annullata)
                && (f.Esito == EsitoCollaudo.DaIntegrare || f.Esito == EsitoCollaudo.Respinto
                    || f.Esito == null && f.Voci.Any(v => v.Obbligatoria
                        && (v.Stato == StatoVoce.DaFare || v.Stato == StatoVoce.Richiesta))))
            .Include(f => f.Voci).ToListAsync(ct);
        var ids = fascicoli.Select(f => f.CommessaId).ToList();
        var commesse = await db.Commesse.AsNoTracking().Where(c => ids.Contains(c.Id))
            .Select(c => new
            {
                c.Id, c.Anno, c.Numero, c.Titolo, c.ConsegnaPrevista,
                Cliente = db.Soggetti.Where(s => s.Id == c.SoggettoId).Select(s => s.NomeCompleto).First(),
            }).ToDictionaryAsync(c => c.Id, ct);

        return Results.Ok(fascicoli.Select(f =>
            {
                var c = commesse[f.CommessaId];
                var obbligatorie = f.Voci.Where(v => v.Obbligatoria && v.Stato != StatoVoce.NonApplicabile).ToList();
                return new FascicoloIncompletoDto(c.Id, c.Anno, c.Numero, c.Titolo, c.Cliente, c.ConsegnaPrevista, f.Esito,
                    obbligatorie.Count, obbligatorie.Count(v => v.Stato == StatoVoce.Presente),
                    [.. f.Voci.Where(v => v.Manca).OrderBy(v => v.Ordine).Select(v => v.Titolo)]);
            })
            // Prima le consegne più vicine; senza data in fondo.
            .OrderBy(x => x.ConsegnaPrevista ?? DateOnly.MaxValue).ThenBy(x => x.Anno).ThenBy(x => x.Numero));
    }
}
