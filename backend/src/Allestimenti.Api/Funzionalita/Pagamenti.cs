using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

// --- Condizioni e modalità di pagamento: le leggono Amministratore e Ufficio, le modifica l'Amministratore ---

public record RataDto(decimal Percentuale, short Giorni, bool FineMese = false, short GiorniDopo = 0);

public record CondizioneDto(int Id, string Nome, string? Descrizione, bool Predefinita, bool Attivo, List<RataDto> Rate, uint Xmin);

/// <param name="Xmin">In modifica: quello letto con la condizione.</param>
public record CondizioneRequest(string Nome, string? Descrizione = null, bool? Predefinita = null, bool? Attivo = null,
    List<RataDto>? Rate = null, uint Xmin = 0);

public record ModalitaDto(int Id, string Nome, string Codice, bool Predefinita, bool Attivo, uint Xmin);

public record ModalitaRequest(string Nome, string Codice, bool? Predefinita = null, bool? Attivo = null, uint Xmin = 0);

public sealed class CondizioneValidator : AbstractValidator<CondizioneRequest>
{
    public const int MassimoRate = 12;

    public CondizioneValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Indica il nome").MaximumLength(60);
        RuleFor(x => x.Descrizione).MaximumLength(200);
        RuleFor(x => x.Rate).Cascade(CascadeMode.Stop)
            .Must(r => r is { Count: >= 1 and <= MassimoRate } && r.All(x => x is not null))
            .WithMessage($"Da 1 a {MassimoRate} rate")
            .Must(r => r!.All(x => x.Percentuale is > 0 and <= 100 && decimal.Round(x.Percentuale, 2) == x.Percentuale))
            .WithMessage("Ogni percentuale va da 0,01 a 100, con al massimo 2 decimali")
            .Must(r => r!.All(x => x.Giorni is >= 0 and <= 365)).WithMessage("I giorni vanno da 0 a 365")
            .Must(r => r!.All(x => x.GiorniDopo is >= 0 and <= 31 && (x.FineMese || x.GiorniDopo == 0)))
            .WithMessage("I giorni del mese successivo vanno da 0 a 31 e valgono solo con fine mese")
            .Must(r => r!.Sum(x => x.Percentuale) == 100).WithMessage("Le percentuali devono sommare a 100");
    }
}

public sealed class ModalitaValidator : AbstractValidator<ModalitaRequest>
{
    public ModalitaValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Indica il nome").MaximumLength(60);
        RuleFor(x => x.Codice).Must(CodiciPagamento.Valido).WithMessage("Scegli un codice da MP01 a MP23");
    }
}

public static class CondizioniPagamentoEndpoints
{
    private const string Duplicata = "Esiste già una condizione con questo nome";
    private const string ServePredefinita = "Scegli prima un'altra condizione predefinita";
    private const string Cambiata = "La condizione è cambiata nel frattempo: ricaricala";
    private const string RateBloccate = "La condizione è usata su preventivi o fatture: le rate non si cambiano. Creane una nuova";

    private static readonly Ordinamenti<CondizionePagamento> Ordinamenti = new Ordinamenti<CondizionePagamento>(x => x.Id)
        .Campo("nome", x => x.Nome);

    public static void MapCondizioniPagamentoLettura(this RouteGroupBuilder g)
    {
        g.MapGet("/", ([AsParameters] ParametriElenco p, AllestimentiDbContext db, CancellationToken ct) =>
            db.CondizioniPagamento.AsNoTracking()
                .Where(x => !p.SoloAttivi || x.Attivo)
                .Cerca(p.Q, x => x.Nome, x => x.Descrizione)
                .PaginaAsync(p, Ordinamenti, x => new CondizioneDto(x.Id, x.Nome, x.Descrizione, x.Predefinita, x.Attivo,
                    x.Rate.OrderBy(r => r.Ordine).Select(r => new RataDto(r.Percentuale, r.Giorni, r.FineMese, r.GiorniDopo))
                        .ToList(), EF.Property<uint>(x, AllestimentiDbContext.Xmin)), ct));

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await SchedaAsync(db, id, ct) is { } x ? Results.Ok(x) : Results.NotFound());

        g.MapGet("/{id:int}/esempio", async (int id, [FromQuery] DateOnly? data, [FromQuery] decimal? totale,
            AllestimentiDbContext db, IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.CondizioniPagamento.AsNoTracking().Include(c => c.Rate).FirstOrDefaultAsync(c => c.Id == id, ct)
                is not { } x) return Results.NotFound();
            var importo = totale ?? 1000m;
            if (importo is <= 0 or > 9_999_999_999.99m) return Esiti.Campo("totale", "Il totale deve essere positivo");
            var giorno = data ?? await db.OggiAsync(azienda.Id, clock, ct);
            if (giorno.Year is < 1900 or > 9000) return Esiti.Campo("data", "Data non valida");
            return Results.Ok(CalcolatoreScadenze.Calcola(giorno, importo, x.RateOrdinate()));
        });
    }

    public static void MapCondizioniPagamento(this RouteGroupBuilder g)
    {
        g.MapPost("/", (CondizioneRequest req, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
            SalvaAsync(new CondizionePagamento(), req, db, ctx, ct)).Valida<CondizioneRequest>();

        g.MapPut("/{id:int}", async (int id, CondizioneRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
        {
            if (await db.CondizioniPagamento.Include(c => c.Rate).FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x)
                return Results.NotFound();
            if (db.Entry(x).Property<uint>(AllestimentiDbContext.Xmin).CurrentValue != req.Xmin) return Esiti.Conflitto(Cambiata);
            return await SalvaAsync(x, req, db, ctx, ct);
        }).Valida<CondizioneRequest>();

        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx, IVerificaUtilizzo verifica,
            CancellationToken ct) =>
        {
            if (await db.CondizioniPagamento.FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return Results.NotFound();
            if (x.Predefinita) return Esiti.Campo("id", ServePredefinita);
            if (await verifica.InUsoAsync(TipoAnagrafica.CondizionePagamento, id, ct))
            {
                x.Attivo = false;
                x.Firma(ctx, false);
                return await db.SalvaOConflittoAsync(Duplicata, ct) ?? Results.Ok(new { disattivato = true });
            }
            db.CondizioniPagamento.Remove(x);
            return await db.SalvaOConflittoAsync(Duplicata, ct) ?? Results.NoContent();
        });
    }

    private static async Task<CondizioneDto?> SchedaAsync(AllestimentiDbContext db, int id, CancellationToken ct)
        => await db.CondizioniPagamento.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new CondizioneDto(x.Id, x.Nome, x.Descrizione, x.Predefinita, x.Attivo,
                x.Rate.OrderBy(r => r.Ordine).Select(r => new RataDto(r.Percentuale, r.Giorni, r.FineMese, r.GiorniDopo))
                    .ToList(), EF.Property<uint>(x, AllestimentiDbContext.Xmin)))
            .FirstOrDefaultAsync(ct);

    private static async Task<IResult> SalvaAsync(CondizionePagamento x, CondizioneRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        var nuova = x.Id == 0;
        var nome = req.Nome.Trim();
        var attivo = req.Attivo ?? x.Attivo;
        var predefinita = req.Predefinita ?? x.Predefinita;
        if (x.Predefinita && (!predefinita || !attivo))
            return Esiti.Campo(attivo ? "predefinita" : "attivo", ServePredefinita);
        if (predefinita && !attivo) return Esiti.Campo("predefinita", "Una condizione disattivata non può essere predefinita");
        // Unico anche rispetto alle disattivate: sui documenti i nomi devono restare distinguibili.
        if (await db.CondizioniPagamento.AnyAsync(c => c.Id != x.Id && c.Nome.ToLower() == nome.ToLower(), ct))
            return Esiti.Conflitto(Duplicata);

        var rate = req.Rate!.Select(r => new RataPagamento(r.Percentuale, r.Giorni, r.FineMese, r.GiorniDopo)).ToList();
        var cambiate = !nuova && !rate.SequenceEqual(x.RateOrdinate());
        if (cambiate && (await db.Preventivi.AnyAsync(p => p.CondizionePagamentoId == x.Id, ct)
                || await db.Fatture.AnyAsync(f => f.CondizionePagamentoId == x.Id, ct)))
            return Esiti.Conflitto(RateBloccate);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // La precedente si libera prima: l'indice unico non ammette due predefinite, neanche per un istante.
        if (predefinita && !x.Predefinita)
            await db.CondizioniPagamento.Where(c => c.Predefinita)
                .ExecuteUpdateAsync(u => u.SetProperty(c => c.Predefinita, false)
                    .SetProperty(c => c.ModificatoDaId, ctx.DipendenteId), ct);

        x.Nome = nome;
        x.Descrizione = string.IsNullOrWhiteSpace(req.Descrizione) ? null : req.Descrizione.Trim();
        x.Attivo = attivo;
        x.Predefinita = predefinita;
        if (nuova || cambiate)
        {
            x.Rate.Clear();
            x.Rate.AddRange(rate.Select((r, i) => new RataCondizione
            {
                Percentuale = r.Percentuale, Giorni = r.Giorni, FineMese = r.FineMese, GiorniDopo = r.GiorniDopo, Ordine = (short)i,
            }));
        }
        x.Firma(ctx, nuova);
        if (nuova) db.CondizioniPagamento.Add(x);
        // La testata si riscrive anche se cambiano solo le rate: così xmin avanza sempre.
        else db.Entry(x).Property(c => c.ModificatoIl).IsModified = true;
        if (await db.SalvaOConflittoAsync(Duplicata, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        var dto = await SchedaAsync(db, x.Id, ct);
        return nuova ? Results.Created((string?)null, dto) : Results.Ok(dto);
    }
}

public static class ModalitaPagamentoEndpoints
{
    private const string Duplicata = "Esiste già una modalità con questo nome";
    private const string ServePredefinita = "Scegli prima un'altra modalità predefinita";
    private const string Cambiata = "La modalità è cambiata nel frattempo: ricaricala";
    private const string CodiceBloccato = "La modalità è usata su preventivi o fatture: il codice non si cambia. Creane una nuova";

    private static readonly Ordinamenti<ModalitaPagamento> Ordinamenti = new Ordinamenti<ModalitaPagamento>(x => x.Id)
        .Campo("nome", x => x.Nome)
        .Campo("codice", x => x.Codice, x => x.Nome);

    public static void MapModalitaPagamentoLettura(this RouteGroupBuilder g)
    {
        g.MapGet("/", ([AsParameters] ParametriElenco p, AllestimentiDbContext db, CancellationToken ct) =>
            db.ModalitaPagamento.AsNoTracking()
                .Where(x => !p.SoloAttivi || x.Attivo)
                .Cerca(p.Q, x => x.Nome, x => x.Codice)
                .PaginaAsync(p, Ordinamenti, x => new ModalitaDto(x.Id, x.Nome, x.Codice, x.Predefinita, x.Attivo,
                    EF.Property<uint>(x, AllestimentiDbContext.Xmin)), ct));

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await SchedaAsync(db, id, ct) is { } x ? Results.Ok(x) : Results.NotFound());
    }

    public static void MapModalitaPagamento(this RouteGroupBuilder g)
    {
        g.MapPost("/", (ModalitaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
            SalvaAsync(new ModalitaPagamento(), req, db, ctx, ct)).Valida<ModalitaRequest>();

        g.MapPut("/{id:int}", async (int id, ModalitaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
        {
            if (await db.ModalitaPagamento.FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return Results.NotFound();
            if (db.Entry(x).Property<uint>(AllestimentiDbContext.Xmin).CurrentValue != req.Xmin) return Esiti.Conflitto(Cambiata);
            return await SalvaAsync(x, req, db, ctx, ct);
        }).Valida<ModalitaRequest>();

        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx, IVerificaUtilizzo verifica,
            CancellationToken ct) =>
        {
            if (await db.ModalitaPagamento.FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return Results.NotFound();
            if (x.Predefinita) return Esiti.Campo("id", ServePredefinita);
            if (await verifica.InUsoAsync(TipoAnagrafica.ModalitaPagamento, id, ct))
            {
                x.Attivo = false;
                x.Firma(ctx, false);
                return await db.SalvaOConflittoAsync(Duplicata, ct) ?? Results.Ok(new { disattivato = true });
            }
            db.ModalitaPagamento.Remove(x);
            return await db.SalvaOConflittoAsync(Duplicata, ct) ?? Results.NoContent();
        });
    }

    private static async Task<ModalitaDto?> SchedaAsync(AllestimentiDbContext db, int id, CancellationToken ct)
        => await db.ModalitaPagamento.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new ModalitaDto(x.Id, x.Nome, x.Codice, x.Predefinita, x.Attivo,
                EF.Property<uint>(x, AllestimentiDbContext.Xmin)))
            .FirstOrDefaultAsync(ct);

    private static async Task<IResult> SalvaAsync(ModalitaPagamento x, ModalitaRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        var nuova = x.Id == 0;
        var nome = req.Nome.Trim();
        var attivo = req.Attivo ?? x.Attivo;
        var predefinita = req.Predefinita ?? x.Predefinita;
        if (x.Predefinita && (!predefinita || !attivo))
            return Esiti.Campo(attivo ? "predefinita" : "attivo", ServePredefinita);
        if (predefinita && !attivo) return Esiti.Campo("predefinita", "Una modalità disattivata non può essere predefinita");
        if (await db.ModalitaPagamento.AnyAsync(c => c.Id != x.Id && c.Nome.ToLower() == nome.ToLower(), ct))
            return Esiti.Conflitto(Duplicata);
        if (!nuova && req.Codice != x.Codice && (await db.Fatture.AnyAsync(f => f.ModalitaPagamentoId == x.Id, ct)
                || await db.Preventivi.AnyAsync(p => p.ModalitaPagamentoId == x.Id, ct)))
            return Esiti.Conflitto(CodiceBloccato);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (predefinita && !x.Predefinita)
            await db.ModalitaPagamento.Where(c => c.Predefinita)
                .ExecuteUpdateAsync(u => u.SetProperty(c => c.Predefinita, false)
                    .SetProperty(c => c.ModificatoDaId, ctx.DipendenteId), ct);

        x.Nome = nome;
        x.Codice = req.Codice;
        x.Attivo = attivo;
        x.Predefinita = predefinita;
        x.Firma(ctx, nuova);
        if (nuova) db.ModalitaPagamento.Add(x);
        if (await db.SalvaOConflittoAsync(Duplicata, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        var dto = await SchedaAsync(db, x.Id, ct);
        return nuova ? Results.Created((string?)null, dto) : Results.Ok(dto);
    }
}
