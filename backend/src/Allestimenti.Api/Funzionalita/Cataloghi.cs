using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

// --- Aliquote IVA: le leggono Amministratore e Ufficio, le modifica l'Amministratore ---

public record AliquotaIvaDto(int Id, string Codice, string Descrizione, decimal Percentuale, string? Natura,
    string? RiferimentoNormativo, bool Predefinita, bool Attivo);

public record AliquotaIvaRequest(string Codice, string Descrizione, decimal? Percentuale, string? Natura,
    string? RiferimentoNormativo, bool? Predefinita = null, bool? Attivo = null);

public sealed class AliquotaIvaValidator : AbstractValidator<AliquotaIvaRequest>
{
    public AliquotaIvaValidator()
    {
        RuleFor(x => x.Codice).NotEmpty().MaximumLength(10);
        RuleFor(x => x.Descrizione).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Percentuale).NotNull().WithMessage("Indica la percentuale");
        RuleFor(x => x.Percentuale).Importo(5, 2).LessThanOrEqualTo(100m).WithMessage("Al massimo 100");
        RuleFor(x => x.Natura).MaximumLength(4);
        RuleFor(x => x.Natura).NotEmpty().When(x => x.Percentuale == 0)
            .WithMessage("Con percentuale 0 la natura è obbligatoria");
        RuleFor(x => x.Natura).Empty().When(x => x.Percentuale > 0)
            .WithMessage("La natura vale solo con percentuale 0");
        RuleFor(x => x.Natura).Must(n => NatureIva.Errore(n!.Trim().ToUpperInvariant()) is null)
            .When(x => !string.IsNullOrWhiteSpace(x.Natura) && x.Percentuale == 0)
            .WithMessage(x => NatureIva.Errore(x.Natura!.Trim().ToUpperInvariant()) ?? "Natura non ammessa");
        RuleFor(x => x.RiferimentoNormativo).NotEmpty().When(x => x.Percentuale == 0)
            .WithMessage("Con percentuale 0 il riferimento normativo è obbligatorio");
        RuleFor(x => x.RiferimentoNormativo).MaximumLength(100);
    }
}

public static class AliquoteIvaEndpoints
{
    private const string Duplicata = "Esiste già un'aliquota attiva con questo codice";
    private const string ServePredefinita = "Scegli prima un'altra aliquota predefinita";

    private static readonly Ordinamenti<AliquotaIva> Ordinamenti = new Ordinamenti<AliquotaIva>(x => x.Id)
        .Campo("percentuale", x => x.Percentuale, x => x.Codice)
        .Campo("codice", x => x.Codice)
        .Campo("descrizione", x => x.Descrizione, x => x.Codice);

    private static AliquotaIvaDto Dto(AliquotaIva x) => new(x.Id, x.Codice, x.Descrizione, x.Percentuale, x.Natura,
        x.RiferimentoNormativo, x.Predefinita, x.Attivo);

    public static void MapAliquoteIvaLettura(this RouteGroupBuilder g)
    {
        g.MapGet("/", ([AsParameters] ParametriElenco p, AllestimentiDbContext db, CancellationToken ct) =>
            db.AliquoteIva.AsNoTracking()
                .Where(x => !p.SoloAttivi || x.Attivo)
                .Cerca(p.Q, x => x.Codice, x => x.Descrizione)
                .PaginaAsync(p, Ordinamenti, x => new AliquotaIvaDto(x.Id, x.Codice, x.Descrizione, x.Percentuale,
                    x.Natura, x.RiferimentoNormativo, x.Predefinita, x.Attivo), ct));

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.AliquoteIva.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? Results.Ok(Dto(x))
                : Results.NotFound());
    }

    public static void MapAliquoteIva(this RouteGroupBuilder g)
    {
        g.MapPost("/", (AliquotaIvaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
            SalvaAsync(new AliquotaIva(), req, db, ctx, ct)).Valida<AliquotaIvaRequest>();

        g.MapPut("/{id:int}", async (int id, AliquotaIvaRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
            await db.AliquoteIva.FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? await SalvaAsync(x, req, db, ctx, ct)
                : Results.NotFound()).Valida<AliquotaIvaRequest>();

        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx, IVerificaUtilizzo verifica,
            CancellationToken ct) =>
        {
            if (await db.AliquoteIva.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
            if (x.Predefinita) return Esiti.Campo("id", ServePredefinita);
            if (await verifica.InUsoAsync(TipoAnagrafica.AliquotaIva, id, ct))
            {
                x.Attivo = false;
                x.Firma(ctx, false);
                await db.SaveChangesAsync(ct);
                return Results.Ok(new { disattivato = true });
            }
            db.AliquoteIva.Remove(x);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    private static async Task<IResult> SalvaAsync(AliquotaIva x, AliquotaIvaRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        var nuova = x.Id == 0;
        var codice = req.Codice.Trim();
        var attivo = req.Attivo ?? x.Attivo;
        // Senza una predefinita, la prima aliquota attiva lo diventa.
        var predefinita = req.Predefinita ?? x.Predefinita;
        if (attivo && !predefinita && !await db.AliquoteIva.AnyAsync(a => a.Predefinita, ct)) predefinita = true;

        if (x.Predefinita && (!predefinita || !attivo))
            return Esiti.Campo(attivo ? "predefinita" : "attivo", ServePredefinita);
        if (predefinita && !attivo) return Esiti.Campo("predefinita", "Un'aliquota disattivata non può essere predefinita");
        if (attivo && await db.AliquoteIva.AnyAsync(a => a.Attivo && a.Id != x.Id && a.Codice.ToLower() == codice.ToLower(), ct))
            return Esiti.Conflitto(Duplicata);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // La precedente si libera prima: l'indice unico non ammette due predefinite, neanche per un istante.
        if (predefinita && !x.Predefinita)
            await db.AliquoteIva.Where(a => a.Predefinita)
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.Predefinita, false)
                    .SetProperty(a => a.ModificatoDaId, ctx.DipendenteId), ct);

        x.Codice = codice;
        x.Descrizione = req.Descrizione.Trim();
        x.Percentuale = req.Percentuale!.Value;
        x.Natura = string.IsNullOrWhiteSpace(req.Natura) ? null : req.Natura.Trim().ToUpperInvariant();
        x.RiferimentoNormativo = string.IsNullOrWhiteSpace(req.RiferimentoNormativo) ? null : req.RiferimentoNormativo.Trim();
        x.Attivo = attivo;
        x.Predefinita = predefinita;
        x.Firma(ctx, nuova);
        if (nuova) db.AliquoteIva.Add(x);
        if (await db.SalvaOConflittoAsync(Duplicata, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        return nuova ? Results.Created((string?)null, Dto(x)) : Results.Ok(Dto(x));
    }
}

// --- Tipi di lavorazione: li leggono Amministratore e Ufficio, li modifica l'Amministratore ---

public record TipoLavorazioneDto(int Id, string Nome, decimal TariffaOraria, decimal CostoOrarioStandard,
    int AliquotaIvaId, short Ordine, bool Attivo);

/// <summary>Aliquota assente: la predefinita alla creazione, invariata in modifica. Ordine assente: in fondo.</summary>
public record TipoLavorazioneRequest(string Nome, decimal? TariffaOraria, decimal? CostoOrarioStandard,
    int? AliquotaIvaId = null, short? Ordine = null, bool? Attivo = null);

public sealed class TipoLavorazioneValidator : AbstractValidator<TipoLavorazioneRequest>
{
    public TipoLavorazioneValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(60);
        RuleFor(x => x.TariffaOraria).NotNull().WithMessage("Indica la tariffa oraria");
        RuleFor(x => x.TariffaOraria).Importo(12, 2);
        RuleFor(x => x.CostoOrarioStandard).NotNull().WithMessage("Indica il costo orario standard");
        RuleFor(x => x.CostoOrarioStandard).Importo(12, 4);
        RuleFor(x => x.Ordine).Must(o => o is null or >= 0).WithMessage("L'ordine non può essere negativo");
    }
}

public static class TipiLavorazioneEndpoints
{
    private const string Duplicato = "Esiste già una lavorazione attiva con questo nome";

    private static readonly Ordinamenti<TipoLavorazione> Ordinamenti = new Ordinamenti<TipoLavorazione>(x => x.Id)
        .Campo("ordine", x => x.Ordine, x => x.Nome)
        .Campo("nome", x => x.Nome)
        .Campo("tariffaOraria", x => x.TariffaOraria, x => x.Nome);

    private static TipoLavorazioneDto Dto(TipoLavorazione x) => new(x.Id, x.Nome, x.TariffaOraria, x.CostoOrarioStandard,
        x.AliquotaIvaId, x.Ordine, x.Attivo);

    public static void MapTipiLavorazioneLettura(this RouteGroupBuilder g)
    {
        g.MapGet("/", ([AsParameters] ParametriElenco p, AllestimentiDbContext db, CancellationToken ct) =>
            db.TipiLavorazione.AsNoTracking()
                .Where(x => !p.SoloAttivi || x.Attivo)
                .Cerca(p.Q, x => x.Nome)
                .PaginaAsync(p, Ordinamenti, x => new TipoLavorazioneDto(x.Id, x.Nome, x.TariffaOraria,
                    x.CostoOrarioStandard, x.AliquotaIvaId, x.Ordine, x.Attivo), ct));

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.TipiLavorazione.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? Results.Ok(Dto(x))
                : Results.NotFound());
    }

    public static void MapTipiLavorazione(this RouteGroupBuilder g)
    {
        g.MapPost("/", async (TipoLavorazioneRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
        {
            var x = new TipoLavorazione
            {
                Ordine = (short)((await db.TipiLavorazione.MaxAsync(t => (short?)t.Ordine, ct) ?? -1) + 1),
            };
            return await SalvaAsync(x, req, db, ctx, ct);
        }).Valida<TipoLavorazioneRequest>();

        g.MapPut("/{id:int}", async (int id, TipoLavorazioneRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
            await db.TipiLavorazione.FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? await SalvaAsync(x, req, db, ctx, ct)
                : Results.NotFound()).Valida<TipoLavorazioneRequest>();

        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx, IVerificaUtilizzo verifica,
            CancellationToken ct) =>
        {
            if (await db.TipiLavorazione.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
            if (await verifica.InUsoAsync(TipoAnagrafica.TipoLavorazione, id, ct))
            {
                x.Attivo = false;
                x.Firma(ctx, false);
                await db.SaveChangesAsync(ct);
                return Results.Ok(new { disattivato = true });
            }
            db.TipiLavorazione.Remove(x);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    private static async Task<IResult> SalvaAsync(TipoLavorazione x, TipoLavorazioneRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        var nuovo = x.Id == 0;
        var nome = req.Nome.Trim();
        var attivo = req.Attivo ?? x.Attivo;

        var aliquotaId = req.AliquotaIvaId ?? (nuovo
            ? await db.AliquoteIva.Where(a => a.Predefinita).Select(a => a.Id).FirstOrDefaultAsync(ct)
            : x.AliquotaIvaId);
        // Di un'altra azienda o disattivata (se non è già quella della lavorazione): non valida.
        if (!await db.AliquoteIva.AnyAsync(a => a.Id == aliquotaId && (a.Attivo || a.Id == x.AliquotaIvaId), ct))
            return Esiti.Campo("aliquotaIvaId", "Aliquota IVA non valida");
        if (attivo && await db.TipiLavorazione.AnyAsync(t => t.Attivo && t.Id != x.Id && t.Nome.ToLower() == nome.ToLower(), ct))
            return Esiti.Conflitto(Duplicato);

        x.Nome = nome;
        x.TariffaOraria = req.TariffaOraria!.Value;
        x.CostoOrarioStandard = req.CostoOrarioStandard!.Value;
        x.AliquotaIvaId = aliquotaId;
        x.Ordine = req.Ordine ?? x.Ordine;
        x.Attivo = attivo;
        x.Firma(ctx, nuovo);
        if (nuovo) db.TipiLavorazione.Add(x);
        if (await db.SalvaOConflittoAsync(Duplicato, ct) is { } conflitto) return conflitto;
        return nuovo ? Results.Created((string?)null, Dto(x)) : Results.Ok(Dto(x));
    }
}
