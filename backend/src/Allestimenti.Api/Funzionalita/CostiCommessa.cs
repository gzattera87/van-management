using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <param name="Importo">Imponibile, IVA esclusa.</param>
/// <param name="CollaboratoreId">Compenso a corpo: il fornitore lo mette il server, quello inviato si ignora.</param>
public record CostoCommessaRequest(TipoCostoCommessa Tipo, string Descrizione, DateOnly Data, decimal Importo,
    int? FornitoreId = null, string? Riferimento = null, int? CollaboratoreId = null);

public record CostoCommessaDto(int Id, TipoCostoCommessa Tipo, string Descrizione, int? FornitoreId, string? Fornitore,
    DateOnly Data, decimal Importo, string? Riferimento, int? CollaboratoreId, string? Collaboratore);

public sealed class CostoCommessaValidator : AbstractValidator<CostoCommessaRequest>
{
    public CostoCommessaValidator()
    {
        RuleFor(x => x.Tipo).IsInEnum().WithMessage("Tipo non valido");
        RuleFor(x => x.Descrizione).NotEmpty().WithMessage("Indica la descrizione").MaximumLength(200);
        RuleFor(x => x.Data).NotEqual(default(DateOnly)).WithMessage("Indica la data");
        RuleFor(x => x.Importo).GreaterThan(0m).WithMessage("L'importo deve essere maggiore di zero")
            .PrecisionScale(12, 2, true).WithMessage("Al massimo 2 decimali");
        RuleFor(x => x.Riferimento).MaximumLength(60);
        RuleFor(x => x.CollaboratoreId).Null().When(x => x.Tipo != TipoCostoCommessa.LavorazioneEsterna)
            .WithMessage("Il compenso a corpo è una lavorazione esterna");
    }
}

/// <summary>/aziende/{aziendaId}/gestione/commesse/{id}/costi: lavorazioni di terzi e acquisti diretti.</summary>
public static class CostiCommessaEndpoints
{
    public static void MapCostiCommessa(this RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}/costi", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.Commesse.AnyAsync(c => c.Id == id, ct)
                ? Results.Ok(await ElencoAsync(db, db.CostiCommessa.Where(c => c.CommessaId == id), ct))
                : Results.NotFound());

        g.MapPost("/{id:int}/costi", async (int id, CostoCommessaRequest req, AllestimentiDbContext db,
            ContestoRichiesta ctx, CancellationToken ct) =>
        {
            if (!await db.Commesse.AnyAsync(c => c.Id == id, ct)) return Results.NotFound();
            var x = new CostoCommessa { CommessaId = id };
            if (await ApplicaAsync(x, req, db, ct) is { } errore) return errore;
            x.Firma(ctx, true);
            db.CostiCommessa.Add(x);
            await db.SaveChangesAsync(ct);
            return Results.Created((string?)null, await DtoAsync(db, x.Id, ct));
        }).Valida<CostoCommessaRequest>();

        g.MapPut("/{id:int}/costi/{costoId:int}", async (int id, int costoId, CostoCommessaRequest req,
            AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            if (await db.CostiCommessa.FirstOrDefaultAsync(c => c.Id == costoId && c.CommessaId == id, ct) is not { } x)
                return Results.NotFound();
            if (await DaArrivoAsync(db, costoId, ct)) return Esiti.Conflitto(AcquistiEndpoints.DaArrivo);
            if (await ApplicaAsync(x, req, db, ct) is { } errore) return errore;
            x.Firma(ctx, false);
            await db.SaveChangesAsync(ct);
            return Results.Ok(await DtoAsync(db, x.Id, ct));
        }).Valida<CostoCommessaRequest>();

        g.MapDelete("/{id:int}/costi/{costoId:int}", async (int id, int costoId, AllestimentiDbContext db,
            CancellationToken ct) =>
        {
            if (await db.CostiCommessa.FirstOrDefaultAsync(c => c.Id == costoId && c.CommessaId == id, ct) is not { } x)
                return Results.NotFound();
            if (await db.ConsuntivoChiusoAsync(id, ct)) return Esiti.Conflitto(ConsuntivoEndpoints.Chiuso);
            if (await DaArrivoAsync(db, costoId, ct)) return Esiti.Conflitto(AcquistiEndpoints.DaArrivo);
            db.CostiCommessa.Remove(x);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    /// <summary>Un costo generato da un arrivo si corregge annullando l'arrivo.</summary>
    private static Task<bool> DaArrivoAsync(AllestimentiDbContext db, int costoId, CancellationToken ct)
        => db.ArriviMerce.AnyAsync(a => a.Righe.Any(r => r.CostoCommessaId == costoId), ct);

    private static async Task<IResult?> ApplicaAsync(CostoCommessa x, CostoCommessaRequest req, AllestimentiDbContext db,
        CancellationToken ct)
    {
        if (await db.ConsuntivoChiusoAsync(x.CommessaId, ct)) return Esiti.Conflitto(ConsuntivoEndpoints.Chiuso);
        var fornitoreId = req.FornitoreId;
        if (req.CollaboratoreId is { } id)
        {
            // Un collaboratore disattivato resta sui costi che lo hanno già.
            var gia = id == x.CollaboratoreId;
            fornitoreId = await db.Dipendenti
                .Where(d => d.Id == id && d.Rapporto == RapportoPersona.Collaboratore && (d.Attivo || gia))
                .Select(d => d.SoggettoId).FirstOrDefaultAsync(ct);
            if (fornitoreId is null) return Esiti.Campo("collaboratoreId", "Collaboratore non valido");
        }
        // Un fornitore disattivato resta sui costi che lo hanno già.
        else if (fornitoreId is { } f && f != x.FornitoreId
            && !await db.Soggetti.AnyAsync(s => s.Id == f && s.Fornitore && s.Attivo, ct))
            return Esiti.Campo("fornitoreId", "Fornitore non valido");
        x.Tipo = req.Tipo;
        x.Descrizione = req.Descrizione.Trim();
        x.FornitoreId = fornitoreId;
        x.CollaboratoreId = req.CollaboratoreId;
        x.Data = req.Data;
        x.Importo = req.Importo;
        x.Riferimento = CommesseEndpoints.Pulito(req.Riferimento);
        return null;
    }

    private static async Task<CostoCommessaDto> DtoAsync(AllestimentiDbContext db, int id, CancellationToken ct)
        => (await ElencoAsync(db, db.CostiCommessa.Where(c => c.Id == id), ct))[0];

    private static Task<List<CostoCommessaDto>> ElencoAsync(AllestimentiDbContext db, IQueryable<CostoCommessa> q,
        CancellationToken ct)
        => q.AsNoTracking().OrderByDescending(c => c.Data).ThenByDescending(c => c.Id)
            .Select(c => new CostoCommessaDto(c.Id, c.Tipo, c.Descrizione, c.FornitoreId,
                db.Soggetti.Where(s => s.Id == c.FornitoreId).Select(s => s.NomeCompleto).FirstOrDefault(),
                c.Data, c.Importo, c.Riferimento, c.CollaboratoreId,
                db.Dipendenti.Where(d => d.Id == c.CollaboratoreId).Select(d => d.Nome + " " + d.Cognome).FirstOrDefault()))
            .ToListAsync(ct);
}
