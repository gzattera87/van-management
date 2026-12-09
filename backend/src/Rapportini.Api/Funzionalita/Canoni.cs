using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

// --- Contratti ---

public record AttivitaCompresaDto(int Id, string Nome);

public record ContrattoCanoneDto(int Id, int ClienteId, decimal ImportoMensile, DateOnly Dal, DateOnly? Al,
    bool ComprendeTrasferte, bool ComprendeAttrezzature, string? Note, List<AttivitaCompresaDto> Attivita);

/// <summary>Contratto di canone: <c>Dal</c> è il primo giorno e <c>Al</c> l'ultimo giorno di un mese.</summary>
public record ContrattoCanoneRequest(decimal? ImportoMensile, DateOnly? Dal, DateOnly? Al, bool? ComprendeTrasferte,
    bool? ComprendeAttrezzature, string? Note, List<int>? AttivitaIds);

public sealed class ContrattoCanoneValidator : AbstractValidator<ContrattoCanoneRequest>
{
    public ContrattoCanoneValidator()
    {
        RuleFor(x => x.ImportoMensile).NotNull().WithMessage("Indica l'importo mensile")
            .GreaterThan(0m).WithMessage("L'importo deve essere maggiore di zero")
            .PrecisionScale(12, 2, true).WithMessage("Al massimo 2 decimali e 10 cifre intere");
        RuleFor(x => x.Dal).NotNull().WithMessage("Indica la data di inizio")
            .Must(d => d!.Value.Day == 1 && d.Value.Year is >= 2000 and <= 2100)
            .WithMessage("Il canone inizia il primo giorno di un mese");
        RuleFor(x => x.Al).Must(d => d!.Value.Day == DateTime.DaysInMonth(d.Value.Year, d.Value.Month) && d.Value.Year is >= 2000 and <= 2100)
            .When(x => x.Al is not null).WithMessage("Il canone finisce l'ultimo giorno di un mese");
        RuleFor(x => x.Al).Must((x, al) => al >= x.Dal).When(x => x.Al is not null && x.Dal is not null)
            .WithMessage("La data di fine precede quella di inizio");
        RuleFor(x => x.Note).MaximumLength(500);
        RuleFor(x => x.AttivitaIds).NotNull().WithMessage("Indica le attività comprese (anche nessuna)")
            .Must(l => l!.All(i => i > 0) && l!.Distinct().Count() == l.Count).WithMessage("Attività non valide o ripetute")
            .When(x => x.AttivitaIds is not null);
    }
}

// --- Endpoint ---

public static class CanoniEndpoints
{
    private const string Sovrapposto = "Il cliente ha già un canone nel periodo indicato";
    private const string UsatoInMesiChiusi =
        "Il canone è stato applicato in mesi chiusi: si possono modificare solo la data di fine e le note";

    /// <summary>/aziende/{aziendaId}/admin/clienti/{id}/canoni: elenco e creazione dei contratti di un cliente.</summary>
    public static void MapCanoniCliente(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (int id, RapportiniDbContext db, CancellationToken ct) =>
        {
            if (!await db.Clienti.AnyAsync(c => c.Id == id, ct)) return Results.NotFound();
            var contratti = await db.ContrattiCanone.AsNoTracking().Include(c => c.Attivita).ThenInclude(a => a.TipoAttivita)
                .Where(c => c.ClienteId == id).OrderByDescending(c => c.Dal).ToListAsync(ct);
            return Results.Ok(contratti.Select(Dto).ToList());
        });

        g.MapPost("/", async (int id, ContrattoCanoneRequest req, RapportiniDbContext db, CancellationToken ct) =>
        {
            if (!await db.Clienti.AnyAsync(c => c.Id == id, ct)) return Results.NotFound();
            if (await AttivitaNonValideAsync(db, req.AttivitaIds!, ct) is { } errore) return errore;
            if (await SovrapposizioneAsync(db, id, null, req.Dal!.Value, req.Al, ct)) return Esiti.Conflitto(Sovrapposto);
            var c = new ContrattoCanone { ClienteId = id };
            Applica(c, req);
            db.ContrattiCanone.Add(c);
            return await SalvaAsync(db, c, ct, true);
        }).Valida<ContrattoCanoneRequest>();
    }

    /// <summary>/aziende/{aziendaId}/admin/canoni/{id}: modifica ed eliminazione.</summary>
    public static void MapCanoni(this RouteGroupBuilder g)
    {
        g.MapPut("/{id:int}", async (int id, ContrattoCanoneRequest req, RapportiniDbContext db, CancellationToken ct) =>
        {
            var c = await db.ContrattiCanone.Include(x => x.Attivita).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (c is null) return Results.NotFound();
            if (await AttivitaNonValideAsync(db, req.AttivitaIds!, ct) is { } errore) return errore;

            // Un contratto già applicato a un mese chiuso non cambia il passato: restano modificabili fine e note.
            var chiusi = await db.ReportClientiMese.Where(r => r.ContrattoCanoneId == id && r.PeriodoMensile!.Stato == StatoPeriodo.Chiuso)
                .Select(r => new { r.PeriodoMensile!.Anno, r.PeriodoMensile.Mese }).ToListAsync(ct);
            if (chiusi.Count > 0)
            {
                var ultimo = chiusi.MaxBy(m => m.Anno * 12 + m.Mese)!;
                var fineUltimo = PeriodoMensile.Intervallo(ultimo.Anno, ultimo.Mese).Al;
                var attivita = req.AttivitaIds!.ToHashSet();
                var cambiato = req.ImportoMensile != c.ImportoMensile || req.Dal != c.Dal
                    || (req.ComprendeTrasferte ?? true) != c.ComprendeTrasferte
                    || (req.ComprendeAttrezzature ?? false) != c.ComprendeAttrezzature
                    || !attivita.SetEquals(c.Attivita.Select(a => a.TipoAttivitaId));
                if (cambiato || req.Al < fineUltimo) return Esiti.Conflitto(UsatoInMesiChiusi);
            }

            if (await SovrapposizioneAsync(db, c.ClienteId, id, req.Dal!.Value, req.Al, ct)) return Esiti.Conflitto(Sovrapposto);
            Applica(c, req);
            return await SalvaAsync(db, c, ct, false);
        }).Valida<ContrattoCanoneRequest>();

        g.MapDelete("/{id:int}", async (int id, RapportiniDbContext db, CancellationToken ct) =>
        {
            var c = await db.ContrattiCanone.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (c is null) return Results.NotFound();
            if (await db.ReportClientiMese.AnyAsync(r => r.ContrattoCanoneId == id && r.PeriodoMensile!.Stato == StatoPeriodo.Chiuso, ct))
                return Esiti.Conflitto("Il canone è stato applicato in mesi chiusi: indica una data di fine invece di eliminarlo");
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // Nei mesi non chiusi restano solo residui o modifiche del canone di questo contratto: si azzerano.
            await db.ReportClientiMese.Where(r => r.ContrattoCanoneId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.ContrattoCanoneId, (int?)null)
                    .SetProperty(r => r.CanoneModificato, false).SetProperty(r => r.ImportoCanone, 0m), ct);
            db.ContrattiCanone.Remove(c);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.NoContent();
        });
    }

    private static void Applica(ContrattoCanone c, ContrattoCanoneRequest req)
    {
        c.ImportoMensile = req.ImportoMensile!.Value;
        c.Dal = req.Dal!.Value;
        c.Al = req.Al;
        c.ComprendeTrasferte = req.ComprendeTrasferte ?? true;
        c.ComprendeAttrezzature = req.ComprendeAttrezzature ?? false;
        c.Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        var ids = req.AttivitaIds!;
        foreach (var a in c.Attivita.Where(a => !ids.Contains(a.TipoAttivitaId)).ToList()) c.Attivita.Remove(a);
        foreach (var id in ids.Where(i => c.Attivita.All(a => a.TipoAttivitaId != i)))
            c.Attivita.Add(new ContrattoCanoneAttivita { TipoAttivitaId = id });
    }

    /// <summary>400 se un'attività indicata non esiste nell'azienda corrente (il filtro per azienda esclude le altre).</summary>
    private static async Task<IResult?> AttivitaNonValideAsync(RapportiniDbContext db, List<int> ids, CancellationToken ct)
        => ids.Count == 0 || await db.TipiAttivita.CountAsync(t => ids.Contains(t.Id), ct) == ids.Count
            ? null
            : Esiti.Campo("attivitaIds", "Una o più attività non esistono");

    private static Task<bool> SovrapposizioneAsync(RapportiniDbContext db, int clienteId, int? escludiId, DateOnly dal, DateOnly? al,
        CancellationToken ct)
        => db.ContrattiCanone.AnyAsync(c => c.ClienteId == clienteId && c.Id != escludiId
            && (al == null || c.Dal <= al) && (c.Al == null || c.Al >= dal), ct);

    /// <summary>Salva; se un'altra richiesta ha inserito nel frattempo un periodo sovrapposto, il vincolo EXCLUDE dà 409.</summary>
    private static async Task<IResult> SalvaAsync(RapportiniDbContext db, ContrattoCanone c, CancellationToken ct, bool nuovo)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
        {
            return Esiti.Conflitto(Sovrapposto);
        }
        var dto = Dto(await db.ContrattiCanone.AsNoTracking().Include(x => x.Attivita).ThenInclude(a => a.TipoAttivita)
            .FirstAsync(x => x.Id == c.Id, ct));
        return !nuovo ? Results.Ok(dto) : Results.Created($"/api/v1/aziende/{c.AziendaId}/admin/canoni/{c.Id}", dto);
    }

    private static ContrattoCanoneDto Dto(ContrattoCanone c) => new(c.Id, c.ClienteId, c.ImportoMensile, c.Dal, c.Al,
        c.ComprendeTrasferte, c.ComprendeAttrezzature, c.Note,
        c.Attivita.Select(a => new AttivitaCompresaDto(a.TipoAttivitaId, a.TipoAttivita!.Nome)).OrderBy(a => a.Nome).ToList());
}
