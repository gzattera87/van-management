using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

// --- Contratti ---

public record TipoAttivitaDto(int Id, string Nome, short Ordine, decimal? TariffaOraria, bool Attivo);
public record TipoAttivitaRequest(string Nome, decimal? TariffaOraria, bool? Attivo);

public record AttrezzaturaDto(int Id, string Nome, TipoCosto TipoCosto, decimal Costo, string UnitaMisura, short Ordine, bool Attivo);
public record AttrezzaturaRequest(string Nome, TipoCosto TipoCosto, decimal? Costo, string? UnitaMisura, bool? Attivo);

public record MezzoDto(int Id, string Nome, string? Targa, decimal? CostoKm, bool Attivo);
public record MezzoRequest(string Nome, string? Targa, decimal? CostoKm, bool? Attivo);

public record OrdineRequest(List<int> Ids);

public sealed class TipoAttivitaValidator : AbstractValidator<TipoAttivitaRequest>
{
    public TipoAttivitaValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(60);
        RuleFor(x => x.TariffaOraria).Importo(10, 2);
    }
}

public sealed class AttrezzaturaValidator : AbstractValidator<AttrezzaturaRequest>
{
    public AttrezzaturaValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(80);
        RuleFor(x => x.TipoCosto).IsInEnum();
        RuleFor(x => x.Costo).NotNull().Importo(10, 2);
        RuleFor(x => x.UnitaMisura).NotEmpty().When(x => x.TipoCosto == TipoCosto.Unitario)
            .WithMessage("L'unità di misura è obbligatoria per i costi unitari");
        RuleFor(x => x.UnitaMisura).MaximumLength(15);
    }
}

public sealed class MezzoValidator : AbstractValidator<MezzoRequest>
{
    public MezzoValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Targa).Must(t => NormalizzaTarga(t) is not { Length: > 10 })
            .WithMessage("La targa ha al massimo 10 caratteri");
        RuleFor(x => x.CostoKm).Importo(6, 3);
    }

    public static string? NormalizzaTarga(string? t)
        => string.IsNullOrWhiteSpace(t) ? null : t.Replace(" ", "").ToUpperInvariant();
}

public sealed class OrdineValidator : AbstractValidator<OrdineRequest>
{
    public OrdineValidator()
    {
        RuleFor(x => x.Ids).NotNull().Must(ids => ids.Distinct().Count() == ids.Count)
            .WithMessage("Gli Id non devono ripetersi");
    }
}

/// <summary>Finché non esistono gli interventi nessuna anagrafica è in uso: la DELETE cancella sempre.</summary>
public sealed class NessunUtilizzo : IVerificaUtilizzo
{
    public Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct) => Task.FromResult(false);
}

// --- Endpoint ---

public static class AnagraficheEndpoints
{
    private const string NomeDuplicato = "Esiste già un elemento attivo con questo nome";

    public static void MapTipiAttivita(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (RapportiniDbContext db, CancellationToken ct) =>
            await db.TipiAttivita.AsNoTracking().OrderBy(x => x.Ordine).ThenBy(x => x.Nome)
                .Select(x => new TipoAttivitaDto(x.Id, x.Nome, x.Ordine, x.TariffaOraria, x.Attivo)).ToListAsync(ct));

        g.MapPost("/", async (TipoAttivitaRequest req, RapportiniDbContext db, CancellationToken ct) =>
        {
            var x = new TipoAttivita { Ordine = await ProssimoOrdineAsync(db.TipiAttivita, ct) };
            return await SalvaTipoAttivitaAsync(x, req, db, ct);
        }).Valida<TipoAttivitaRequest>();

        g.MapPut("/{id:int}", async (int id, TipoAttivitaRequest req, RapportiniDbContext db, CancellationToken ct) =>
            await db.TipiAttivita.FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? await SalvaTipoAttivitaAsync(x, req, db, ct)
                : Results.NotFound()).Valida<TipoAttivitaRequest>();

        g.MapDelete("/{id:int}", (int id, RapportiniDbContext db, IVerificaUtilizzo verifica, CancellationToken ct) =>
            EliminaAsync(db.TipiAttivita, TipoAnagrafica.TipoAttivita, id, db, verifica, ct));

        g.MapPut("/ordine", (OrdineRequest req, RapportiniDbContext db, CancellationToken ct) =>
            RiordinaAsync(db.TipiAttivita, req.Ids, db, ct)).Valida<OrdineRequest>();
    }

    public static void MapAttrezzature(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (RapportiniDbContext db, CancellationToken ct) =>
            await db.Attrezzature.AsNoTracking().OrderBy(x => x.Ordine).ThenBy(x => x.Nome)
                .Select(x => new AttrezzaturaDto(x.Id, x.Nome, x.TipoCosto, x.Costo, x.UnitaMisura, x.Ordine, x.Attivo))
                .ToListAsync(ct));

        g.MapPost("/", async (AttrezzaturaRequest req, RapportiniDbContext db, CancellationToken ct) =>
        {
            var x = new Attrezzatura { Ordine = await ProssimoOrdineAsync(db.Attrezzature, ct) };
            return await SalvaAttrezzaturaAsync(x, req, db, ct);
        }).Valida<AttrezzaturaRequest>();

        g.MapPut("/{id:int}", async (int id, AttrezzaturaRequest req, RapportiniDbContext db, CancellationToken ct) =>
            await db.Attrezzature.FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? await SalvaAttrezzaturaAsync(x, req, db, ct)
                : Results.NotFound()).Valida<AttrezzaturaRequest>();

        g.MapDelete("/{id:int}", (int id, RapportiniDbContext db, IVerificaUtilizzo verifica, CancellationToken ct) =>
            EliminaAsync(db.Attrezzature, TipoAnagrafica.Attrezzatura, id, db, verifica, ct));

        g.MapPut("/ordine", (OrdineRequest req, RapportiniDbContext db, CancellationToken ct) =>
            RiordinaAsync(db.Attrezzature, req.Ids, db, ct)).Valida<OrdineRequest>();
    }

    public static void MapMezzi(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (RapportiniDbContext db, CancellationToken ct) =>
            await db.Mezzi.AsNoTracking().OrderBy(x => x.Nome)
                .Select(x => new MezzoDto(x.Id, x.Nome, x.Targa, x.CostoKm, x.Attivo)).ToListAsync(ct));

        g.MapPost("/", (MezzoRequest req, RapportiniDbContext db, CancellationToken ct) =>
            SalvaMezzoAsync(new Mezzo(), req, db, ct)).Valida<MezzoRequest>();

        g.MapPut("/{id:int}", async (int id, MezzoRequest req, RapportiniDbContext db, CancellationToken ct) =>
            await db.Mezzi.FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? await SalvaMezzoAsync(x, req, db, ct)
                : Results.NotFound()).Valida<MezzoRequest>();

        g.MapDelete("/{id:int}", (int id, RapportiniDbContext db, IVerificaUtilizzo verifica, CancellationToken ct) =>
            EliminaAsync(db.Mezzi, TipoAnagrafica.Mezzo, id, db, verifica, ct));
    }

    // --- Salvataggio ---

    private static async Task<IResult> SalvaTipoAttivitaAsync(TipoAttivita x, TipoAttivitaRequest req,
        RapportiniDbContext db, CancellationToken ct)
    {
        var nome = req.Nome.Trim();
        var attivo = req.Attivo ?? x.Attivo;
        if (attivo && await db.TipiAttivita.AnyAsync(a => a.Attivo && a.Id != x.Id && a.Nome.ToLower() == nome.ToLower(), ct))
            return Esiti.Conflitto(NomeDuplicato);

        x.Nome = nome;
        x.TariffaOraria = req.TariffaOraria;
        x.Attivo = attivo;
        return await SalvaAsync(db, x, () => new TipoAttivitaDto(x.Id, x.Nome, x.Ordine, x.TariffaOraria, x.Attivo), ct);
    }

    private static async Task<IResult> SalvaAttrezzaturaAsync(Attrezzatura x, AttrezzaturaRequest req,
        RapportiniDbContext db, CancellationToken ct)
    {
        var nome = req.Nome.Trim();
        var attivo = req.Attivo ?? x.Attivo;
        if (attivo && await db.Attrezzature.AnyAsync(a => a.Attivo && a.Id != x.Id && a.Nome.ToLower() == nome.ToLower(), ct))
            return Esiti.Conflitto(NomeDuplicato);

        x.Nome = nome;
        x.TipoCosto = req.TipoCosto;
        x.Costo = req.Costo!.Value;
        // Il costo orario si misura sempre in ore, qualunque unità arrivi dal client.
        x.UnitaMisura = req.TipoCosto == TipoCosto.Orario ? Attrezzatura.UnitaOraria : req.UnitaMisura!.Trim();
        x.Attivo = attivo;
        return await SalvaAsync(db, x,
            () => new AttrezzaturaDto(x.Id, x.Nome, x.TipoCosto, x.Costo, x.UnitaMisura, x.Ordine, x.Attivo), ct);
    }

    private static Task<IResult> SalvaMezzoAsync(Mezzo x, MezzoRequest req, RapportiniDbContext db, CancellationToken ct)
    {
        x.Nome = req.Nome.Trim();
        x.Targa = MezzoValidator.NormalizzaTarga(req.Targa);
        x.CostoKm = req.CostoKm;
        x.Attivo = req.Attivo ?? x.Attivo;
        return SalvaAsync(db, x, () => new MezzoDto(x.Id, x.Nome, x.Targa, x.CostoKm, x.Attivo), ct);
    }

    /// <summary>Inserisce (201) o aggiorna (200) e restituisce il DTO letto dopo il salvataggio.</summary>
    private static async Task<IResult> SalvaAsync<T>(RapportiniDbContext db, T entita, Func<object> dto, CancellationToken ct)
        where T : class
    {
        var nuovo = db.Entry(entita).State == EntityState.Detached;
        if (nuovo) db.Add(entita);
        await db.SaveChangesAsync(ct);
        return nuovo ? Results.Created((string?)null, dto()) : Results.Ok(dto());
    }

    private static async Task<short> ProssimoOrdineAsync<T>(DbSet<T> set, CancellationToken ct) where T : class
        => (short)((await set.MaxAsync(x => (short?)EF.Property<short>(x, "Ordine"), ct) ?? -1) + 1);

    // --- Eliminazione e riordino ---

    /// <summary>In uso in un intervento → disattivazione (200 { disattivato: true }); altrimenti cancellazione (204).</summary>
    private static async Task<IResult> EliminaAsync<T>(DbSet<T> set, TipoAnagrafica tipo, int id,
        RapportiniDbContext db, IVerificaUtilizzo verifica, CancellationToken ct) where T : class
    {
        var x = await set.FirstOrDefaultAsync(e => EF.Property<int>(e, "Id") == id, ct);
        if (x is null) return Results.NotFound();

        if (await verifica.InUsoAsync(tipo, id, ct))
        {
            db.Entry(x).Property("Attivo").CurrentValue = false;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { disattivato = true });
        }
        set.Remove(x);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>Assegna l'ordine secondo la posizione negli Id ricevuti; Id sconosciuti (o di altre aziende) → 400.</summary>
    private static async Task<IResult> RiordinaAsync<T>(DbSet<T> set, List<int> ids, RapportiniDbContext db, CancellationToken ct)
        where T : class
    {
        var elementi = await set.Where(e => ids.Contains(EF.Property<int>(e, "Id"))).ToListAsync(ct);
        if (elementi.Count != ids.Count) return Esiti.Campo("ids", "Elementi non trovati");
        foreach (var e in elementi)
            db.Entry(e).Property("Ordine").CurrentValue = (short)ids.IndexOf((int)db.Entry(e).Property("Id").CurrentValue!);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }
}
