using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

// --- Contratti: nessun DTO contiene tariffe, costi o importi ---

public record LavoroDaFareRequest(int TipoAttivitaId, string Descrizione, int ClienteId, int IndirizzoClienteId,
    int? DipendentePreferitoId, int StimaMinuti, DateOnly? NonPrimaDel, DateOnly? EntroIl, string? Note);

/// <summary>Stato di una voce: si calcola in lettura da <c>Chiuso</c> e dall'avanzamento, non si salva.</summary>
public enum StatoLavoroDaFare { DaPianificare, InParte, Pianificato, Chiuso }

public record LavoroDaFareDto(int Id, int TipoAttivitaId, string TipoAttivitaNome, string Descrizione, int ClienteId,
    string ClienteNome, int IndirizzoClienteId, string Indirizzo, string? IndirizzoEtichetta,
    int? DipendentePreferitoId, string? DipendentePreferitoNome, int StimaMinuti, DateOnly? NonPrimaDel,
    DateOnly? EntroIl, string? Note, StatoLavoroDaFare Stato, int MinutiPianificati, int MinutiResidui,
    int MinutiOltre, bool Stima, bool Scaduta);

// --- Validazione ---

public sealed class LavoroDaFareValidator : AbstractValidator<LavoroDaFareRequest>
{
    public LavoroDaFareValidator()
    {
        RuleFor(x => x.Descrizione).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Indica cosa fare").MaximumLength(200);
        RuleFor(x => x.StimaMinuti).GreaterThan(0).WithMessage("La stima deve essere maggiore di zero");
        RuleFor(x => x.EntroIl).Must((r, entro) => entro is null || r.NonPrimaDel is null || entro >= r.NonPrimaDel)
            .WithMessage("La data \"entro il\" precede \"non prima del\"");
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

/// <summary>
/// Controlli sui dati dell'azienda corrente (query filtrate: un Id di un'altra azienda risulta "non trovato").
/// Un riferimento disattivato è accettato solo se la voce modificata lo usava già.
/// </summary>
public sealed class ValidatoreLavoroDaFare(RapportiniDbContext db, IAziendaCorrente azienda)
{
    public async Task<IResult?> VerificaAsync(LavoroDaFareRequest req, LavoroDaFare? esistente, CancellationToken ct)
    {
        var errori = new Dictionary<string, string[]>();

        var tipo = await db.TipiAttivita.AsNoTracking().FirstOrDefaultAsync(t => t.Id == req.TipoAttivitaId, ct);
        if (tipo is null) errori["tipoAttivitaId"] = ["Attività non trovata"];
        else if (!tipo.Attivo && esistente?.TipoAttivitaId != tipo.Id) errori["tipoAttivitaId"] = ["Attività disattivata"];

        var cliente = await db.Clienti.AsNoTracking().FirstOrDefaultAsync(c => c.Id == req.ClienteId, ct);
        if (cliente is null) errori["clienteId"] = ["Cliente non trovato"];
        else if (!cliente.Attivo && esistente?.ClienteId != cliente.Id) errori["clienteId"] = ["Cliente disattivato"];

        var ind = await db.IndirizziClienti.AsNoTracking().FirstOrDefaultAsync(i => i.Id == req.IndirizzoClienteId, ct);
        if (ind is null) errori["indirizzoClienteId"] = ["Indirizzo non trovato"];
        else if (ind.ClienteId != req.ClienteId) errori["indirizzoClienteId"] = ["L'indirizzo non appartiene al cliente"];
        else if (!ind.Attivo && esistente?.IndirizzoClienteId != ind.Id) errori["indirizzoClienteId"] = ["Indirizzo disattivato"];

        if (req.DipendentePreferitoId is { } id)
        {
            var d = await db.Dipendenti.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (d is null) errori["dipendentePreferitoId"] = ["Dipendente non trovato"];
            else if (esistente?.DipendentePreferitoId != id && !d.Attivo)
                errori["dipendentePreferitoId"] = [$"{d.Nome} {d.Cognome} è disattivato"];
            else if (esistente?.DipendentePreferitoId != id && !d.RegistraOre)
                errori["dipendentePreferitoId"] = [$"{d.Nome} {d.Cognome} non registra ore"];
        }

        var passo = await db.Aziende.Where(a => a.Id == azienda.Id).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct);
        if (req.StimaMinuti % passo != 0) errori["stimaMinuti"] = [$"La stima deve essere un multiplo di {passo} minuti"];

        return errori.Count == 0 ? null : Results.ValidationProblem(errori);
    }
}

// --- Avanzamento ---

/// <summary>Ore-persona già pianificate di una voce. <paramref name="Stima"/>: almeno un lavoro collegato è senza durate.</summary>
public sealed record AvanzamentoVoce(int MinutiPianificati, bool Stima)
{
    public static readonly AvanzamentoVoce Nessuno = new(0, false);

    public int Residui(int stimaMinuti) => Math.Max(0, stimaMinuti - MinutiPianificati);
    public int Oltre(int stimaMinuti) => Math.Max(0, MinutiPianificati - stimaMinuti);

    public StatoLavoroDaFare Stato(LavoroDaFare v) => v.Chiuso ? StatoLavoroDaFare.Chiuso
        : Residui(v.StimaMinuti) == 0 ? StatoLavoroDaFare.Pianificato
        : MinutiPianificati == 0 ? StatoLavoroDaFare.DaPianificare : StatoLavoroDaFare.InParte;
}

public static class AvanzamentoLavori
{
    /// <summary>Durate previste × assegnati sui lavori collegati non annullati, per voce (le voci senza lavori mancano).</summary>
    public static async Task<Dictionary<int, AvanzamentoVoce>> CalcolaAsync(RapportiniDbContext db,
        IReadOnlyCollection<int> voci, CancellationToken ct)
    {
        var lavori = await db.LavoriPianificati.AsNoTracking()
            .Where(l => l.LavoroDaFareId != null && voci.Contains(l.LavoroDaFareId.Value)
                        && l.Stato == StatoLavoroPianificato.Pianificato)
            .Select(l => new
            {
                Voce = l.LavoroDaFareId!.Value,
                Minuti = l.Attivita.Sum(a => a.Minuti ?? 0),
                SenzaDurata = !l.Attivita.Any(a => a.Minuti != null),
                Persone = l.Assegnazioni.Count,
            })
            .ToListAsync(ct);
        return lavori.GroupBy(x => x.Voce).ToDictionary(g => g.Key,
            g => new AvanzamentoVoce(g.Sum(x => x.Minuti * x.Persone), g.Any(x => x.SenzaDurata)));
    }
}

// --- Endpoint ---

/// <summary>/aziende/{aziendaId}/admin/lista-lavori.</summary>
public static class ListaLavoriEndpoints
{
    public const string VoceUsata = "La voce ha lavori pianificati collegati: chiudila invece di eliminarla";
    public const string ClienteBloccato = "La voce ha lavori pianificati collegati: il cliente non si può cambiare";

    /// <summary>Dipendenze degli endpoint, raccolte per non ripeterle.</summary>
    public sealed record Servizi(RapportiniDbContext Db, ContestoRichiesta Ctx, ValidatoreLavoroDaFare Validatore,
        TimeProvider Clock);

    public static void MapListaLavori(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (string? stato, int? clienteId, int? dipendenteId, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            var q = ConDettagli(s.Db);
            switch (stato ?? "aperte")
            {
                case "aperte": q = q.Where(v => !v.Chiuso); break;
                case "chiuse": q = q.Where(v => v.Chiuso); break;
                case "tutte": break;
                default: return Esiti.Campo("stato", "Valori ammessi: aperte, chiuse, tutte");
            }
            if (clienteId is { } cli) q = q.Where(v => v.ClienteId == cli);
            if (dipendenteId is { } dip) q = q.Where(v => v.DipendentePreferitoId == dip);
            var voci = await q.OrderBy(v => v.EntroIl == null).ThenBy(v => v.EntroIl).ThenBy(v => v.Id).ToListAsync(ct);
            return Results.Ok(await DtoAsync(voci, s, ct));
        });

        g.MapGet("/{id:int}", async (int id, [AsParameters] Servizi s, CancellationToken ct) =>
            await s.Db.LavoriDaFare.AnyAsync(v => v.Id == id, ct)
                ? Results.Ok(await LeggiAsync(id, s, ct))
                : Results.NotFound());

        g.MapPost("/", async (LavoroDaFareRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            if (await s.Validatore.VerificaAsync(req, null, ct) is { } errore) return errore;
            var v = new LavoroDaFare { AziendaId = s.Ctx.AziendaId, CreatoDaId = s.Ctx.DipendenteId };
            Applica(v, req, s.Ctx);
            s.Db.LavoriDaFare.Add(v);
            await s.Db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/aziende/{s.Ctx.AziendaId}/admin/lista-lavori/{v.Id}", await LeggiAsync(v.Id, s, ct));
        }).Valida<LavoroDaFareRequest>();

        g.MapPut("/{id:int}", async (int id, LavoroDaFareRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            // Blocco esclusivo: nessuno può collegare un lavoro alla voce mentre se ne cambia il cliente.
            await BloccaAsync(s.Db, s.Ctx.AziendaId, [id], ct);
            var v = await s.Db.LavoriDaFare.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (v is null) return Results.NotFound();
            if (await s.Validatore.VerificaAsync(req, v, ct) is { } errore) return errore;
            // I lavori collegati devono restare dello stesso cliente della voce, altrimenti non si salvano più.
            if (req.ClienteId != v.ClienteId && await s.Db.LavoriPianificati.AnyAsync(l => l.LavoroDaFareId == id, ct))
                return Esiti.Campo("clienteId", ClienteBloccato);
            Applica(v, req, s.Ctx);
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.Ok(await LeggiAsync(id, s, ct));
        }).Valida<LavoroDaFareRequest>();

        g.MapPost("/{id:int}/chiudi", (int id, [AsParameters] Servizi s, CancellationToken ct) => ImpostaChiusoAsync(id, true, s, ct));
        g.MapPost("/{id:int}/riapri", (int id, [AsParameters] Servizi s, CancellationToken ct) => ImpostaChiusoAsync(id, false, s, ct));

        g.MapDelete("/{id:int}", async (int id, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            // Blocco esclusivo: nessuno può collegare un lavoro alla voce tra il controllo e la cancellazione.
            await BloccaAsync(s.Db, s.Ctx.AziendaId, [id], ct);
            var v = await s.Db.LavoriDaFare.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (v is null) return Results.NotFound();
            if (await s.Db.LavoriPianificati.AnyAsync(l => l.LavoroDaFareId == id, ct)) return Esiti.Conflitto(VoceUsata);
            s.Db.LavoriDaFare.Remove(v);
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.NoContent();
        });
    }

    /// <summary>Blocca le voci (in ordine di Id) fino alla fine della transazione.</summary>
    internal static Task BloccaAsync(RapportiniDbContext db, int aziendaId, int[] ids, CancellationToken ct)
        => db.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "LavoriDaFare" WHERE "AziendaId" = {aziendaId} AND "Id" = ANY({ids}) ORDER BY "Id" FOR UPDATE""", ct);

    private static async Task<IResult> ImpostaChiusoAsync(int id, bool chiuso, Servizi s, CancellationToken ct)
    {
        var v = await s.Db.LavoriDaFare.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (v is null) return Results.NotFound();
        if (v.Chiuso != chiuso)
        {
            v.Chiuso = chiuso;
            v.ChiusoIl = chiuso ? s.Clock.GetUtcNow() : null;
            v.ModificatoDaId = s.Ctx.DipendenteId;
            await s.Db.SaveChangesAsync(ct);
        }
        return Results.Ok(await LeggiAsync(id, s, ct));
    }

    private static void Applica(LavoroDaFare v, LavoroDaFareRequest req, ContestoRichiesta ctx)
    {
        v.TipoAttivitaId = req.TipoAttivitaId;
        v.Descrizione = req.Descrizione.Trim();
        v.ClienteId = req.ClienteId;
        v.IndirizzoClienteId = req.IndirizzoClienteId;
        v.DipendentePreferitoId = req.DipendentePreferitoId;
        v.StimaMinuti = req.StimaMinuti;
        v.NonPrimaDel = req.NonPrimaDel;
        v.EntroIl = req.EntroIl;
        v.Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        v.ModificatoDaId = ctx.DipendenteId;
    }

    private static IQueryable<LavoroDaFare> ConDettagli(RapportiniDbContext db) => db.LavoriDaFare.AsNoTracking()
        .Include(v => v.TipoAttivita).Include(v => v.Cliente).Include(v => v.IndirizzoCliente).Include(v => v.DipendentePreferito);

    private static async Task<LavoroDaFareDto> LeggiAsync(int id, Servizi s, CancellationToken ct)
        => (await DtoAsync([await ConDettagli(s.Db).FirstAsync(v => v.Id == id, ct)], s, ct))[0];

    private static async Task<List<LavoroDaFareDto>> DtoAsync(List<LavoroDaFare> voci, Servizi s, CancellationToken ct)
    {
        var oggi = await LavoriPianificatiEndpoints.OggiAsync(s.Db, s.Ctx.AziendaId, s.Clock, ct);
        var avanzamenti = await AvanzamentoLavori.CalcolaAsync(s.Db, voci.Select(v => v.Id).ToList(), ct);
        return voci.Select(v =>
        {
            var a = avanzamenti.GetValueOrDefault(v.Id, AvanzamentoVoce.Nessuno);
            var residui = a.Residui(v.StimaMinuti);
            var preferito = v.DipendentePreferito;
            return new LavoroDaFareDto(v.Id, v.TipoAttivitaId, v.TipoAttivita!.Nome, v.Descrizione, v.ClienteId,
                v.Cliente!.Nome, v.IndirizzoClienteId, v.IndirizzoCliente!.IndirizzoCompleto, v.IndirizzoCliente.Etichetta,
                v.DipendentePreferitoId, preferito is null ? null : $"{preferito.Nome} {preferito.Cognome}", v.StimaMinuti,
                v.NonPrimaDel, v.EntroIl, v.Note, a.Stato(v), a.MinutiPianificati, residui, a.Oltre(v.StimaMinuti), a.Stima,
                !v.Chiuso && residui > 0 && v.EntroIl < oggi);
        }).ToList();
    }
}
