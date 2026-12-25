using System.Globalization;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <param name="Categoria">Nome della categoria, preceduto da quello della superiore.</param>
/// <param name="Margine">Percentuale sul prezzo; null se non disponibile.</param>
public record ArticoloDto(int Id, string Codice, string Descrizione, string? DescrizioneEstesa, TipoArticolo Tipo,
    int? CategoriaId, string? Categoria, int UnitaMisuraId, string Unita, decimal PrezzoListino, decimal? Costo,
    decimal? Margine, int AliquotaIvaId, decimal? PesoKg, string? CodiceBarre, bool GestitoAMagazzino,
    decimal? ScortaMinima, bool Attivo, decimal? Prezzo = null);

/// <summary>
/// Aliquota assente: la predefinita alla creazione, invariata in modifica. Il codice non c'è: lo assegna il sistema.
/// </summary>
public record ArticoloRequest(string Descrizione, string? DescrizioneEstesa, TipoArticolo Tipo,
    int? CategoriaId, int UnitaMisuraId, decimal? PrezzoListino, decimal? Costo, int? AliquotaIvaId, decimal? PesoKg,
    string? CodiceBarre, bool GestitoAMagazzino = false, decimal? ScortaMinima = null, bool? Attivo = null);

public sealed class ArticoloValidator : AbstractValidator<ArticoloRequest>
{
    public ArticoloValidator()
    {
        RuleFor(x => x.Descrizione).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DescrizioneEstesa).MaximumLength(2000);
        RuleFor(x => x.Tipo).IsInEnum().WithMessage("Tipo non valido");
        RuleFor(x => x.UnitaMisuraId).GreaterThan(0).WithMessage("Scegli l'unità di misura");
        RuleFor(x => x.PrezzoListino).NotNull().WithMessage("Indica il prezzo di listino");
        RuleFor(x => x.PrezzoListino).Importo(12, 2);
        RuleFor(x => x.Costo).Importo(12, 4);
        RuleFor(x => x.PesoKg).Importo(10, 3);
        RuleFor(x => x.ScortaMinima).Importo(10, 3);
        RuleFor(x => x.CodiceBarre).MaximumLength(30);
        RuleFor(x => x.GestitoAMagazzino).Must(g => !g).When(x => x.Tipo != TipoArticolo.Materiale)
            .WithMessage("Solo i materiali si gestiscono a magazzino");
    }
}

public record ArticoloSimileDto(int Id, string Codice, string Descrizione, string? Categoria, decimal PrezzoListino,
    bool Attivo);

public record AggiornamentoListinoRequest(int? CategoriaId, decimal Percentuale, decimal Passo, bool Applica,
    string? Impronta = null);

public record RigaListinoDto(int Id, string Codice, string Descrizione, decimal PrezzoAttuale, decimal PrezzoNuovo);

/// <param name="Variati">Articoli il cui prezzo cambia.</param>
/// <param name="Impronta">Da rimandare per applicare: cambia se nel frattempo cambiano i prezzi.</param>
public record AggiornamentoListinoDto(List<RigaListinoDto> Righe, int Variati, string Impronta, bool Applicato);

public sealed class AggiornamentoListinoValidator : AbstractValidator<AggiornamentoListinoRequest>
{
    public AggiornamentoListinoValidator()
    {
        RuleFor(x => x.Percentuale).GreaterThan(-100m).WithMessage("La percentuale deve essere maggiore di -100")
            .LessThanOrEqualTo(999.99m).WithMessage("Al massimo 999,99")
            .PrecisionScale(5, 2, true).WithMessage("Al massimo 2 decimali");
        RuleFor(x => x.Passo).Must(p => Listino.PassiAmmessi.Contains(p))
            .WithMessage("Arrotondamento ammesso: 0,01, 0,10, 0,50 o 1,00");
        RuleFor(x => x.Impronta).NotEmpty().When(x => x.Applica).WithMessage("Chiedi prima l'anteprima");
    }
}

public static class ArticoliEndpoints
{
    public const int MassimoRicerca = 20;
    public const int MassimoSimili = 10;
    private const int MassimoParole = 8;
    private const string CodiceDuplicato = "Il codice è stato assegnato nel frattempo: riprova";
    private const string CategoriaMancante = "Scegli la categoria";
    private const string PrezziCambiati = "I prezzi sono cambiati dopo l'anteprima: ricalcola";
    private const decimal PrezzoMassimo = 9_999_999_999.99m;

    private static readonly Ordinamenti<Articolo> Ordinamenti = new Ordinamenti<Articolo>(x => x.Id)
        .Campo("codice", x => x.Codice)
        .Campo("descrizione", x => x.Descrizione, x => x.Codice)
        .Campo("prezzoListino", x => x.PrezzoListino, x => x.Codice)
        .Campo("costo", x => x.Costo, x => x.Codice);

    private static Expression<Func<Articolo, ArticoloDto>> Dto(AllestimentiDbContext db) => x => new ArticoloDto(
        x.Id, x.Codice, x.Descrizione, x.DescrizioneEstesa, x.Tipo, x.CategoriaId,
        db.CategorieArticolo.Where(c => c.Id == x.CategoriaId)
            .Select(c => c.CategoriaPadreId == null
                ? c.Nome
                : db.CategorieArticolo.Where(p => p.Id == c.CategoriaPadreId).Select(p => p.Nome).First() + " / " + c.Nome)
            .FirstOrDefault(),
        x.UnitaMisuraId, db.UnitaMisura.Where(u => u.Id == x.UnitaMisuraId).Select(u => u.Sigla).First(),
        x.PrezzoListino, x.Costo, Listino.Margine(x.PrezzoListino, x.Costo), x.AliquotaIvaId, x.PesoKg, x.CodiceBarre,
        x.GestitoAMagazzino, x.ScortaMinima, x.Attivo, null);

    /// <summary>Gli articoli della categoria e delle sue sottocategorie.</summary>
    internal static IQueryable<Articolo> DellaCategoria(this IQueryable<Articolo> q, AllestimentiDbContext db, int? categoriaId)
        => categoriaId is not { } id
            ? q
            : q.Where(x => x.CategoriaId == id
                || db.CategorieArticolo.Any(c => c.Id == x.CategoriaId && c.CategoriaPadreId == id));

    /// <summary>Per codice, descrizione, codice a barre o codice usato da un fornitore.</summary>
    internal static IQueryable<Articolo> CercaArticolo(this IQueryable<Articolo> q, AllestimentiDbContext db, string? testo)
        => q.CercaOAnche(testo,
            modello => x => db.ArticoliFornitori.Any(f => f.ArticoloId == x.Id && EF.Functions.ILike(
                AllestimentiDbContext.SenzaAccenti(f.CodiceFornitore ?? ""), AllestimentiDbContext.SenzaAccenti(modello), @"\")),
            x => x.Codice, x => x.Descrizione, x => x.CodiceBarre);

    public static void MapArticoli(this RouteGroupBuilder g)
    {
        g.MapGet("/", ([AsParameters] ParametriElenco p, [FromQuery] TipoArticolo? tipo, [FromQuery] int? categoriaId,
            AllestimentiDbContext db, CancellationToken ct) =>
            db.Articoli.AsNoTracking()
                .Where(x => !p.SoloAttivi || x.Attivo)
                .Where(x => tipo == null || x.Tipo == tipo)
                .DellaCategoria(db, categoriaId)
                .CercaArticolo(db, p.Q)
                .PaginaAsync(p, Ordinamenti, Dto(db), ct));

        // Per i campi di scelta: prima il codice esatto, poi i codici che iniziano così.
        g.MapGet("/cerca", async (string? q, int? listinoId, AllestimentiDbContext db, CancellationToken ct) =>
        {
            var testo = q?.Trim().ToLower() ?? "";
            var trovati = await db.Articoli.AsNoTracking()
                .Where(x => x.Attivo)
                .CercaArticolo(db, q)
                .OrderByDescending(x => x.Codice.ToLower() == testo)
                .ThenByDescending(x => x.Codice.ToLower().StartsWith(testo))
                .ThenBy(x => x.Codice)
                .Take(MassimoRicerca)
                .Select(Dto(db))
                .ToListAsync(ct);
            var prezzi = await PrezziVendita.CaricaAsync(db, listinoId, [.. trovati.Select(x => x.Id)], ct);
            return trovati.Select(x => x with { Prezzo = prezzi[x.Id] }).ToList();
        });

        // Mentre si scrive un nuovo articolo: avvisa dei possibili doppioni, disattivati compresi.
        g.MapGet("/simili", SimiliAsync);

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.Articoli.AsNoTracking().Where(x => x.Id == id).Select(Dto(db)).FirstOrDefaultAsync(ct) is { } dto
                ? Results.Ok(dto)
                : Results.NotFound());

        g.MapPost("/", (ArticoloRequest req, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
            SalvaAsync(new Articolo(), req, db, ctx, ct)).Valida<ArticoloRequest>();

        g.MapPut("/{id:int}", async (int id, ArticoloRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
            await db.Articoli.FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? await SalvaAsync(x, req, db, ctx, ct)
                : Results.NotFound()).Valida<ArticoloRequest>();

        // In uso → disattivazione (200 { disattivato: true }); mai usato → cancellazione (204).
        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx, IVerificaUtilizzo verifica,
            CancellationToken ct) =>
        {
            if (await db.Articoli.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
            if (await verifica.InUsoAsync(TipoAnagrafica.Articolo, id, ct))
            {
                x.Attivo = false;
                x.Firma(ctx, false);
                await db.SaveChangesAsync(ct);
                return Results.Ok(new { disattivato = true });
            }
            db.Articoli.Remove(x);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        g.MapPost("/aggiorna-listino", AggiornaListinoAsync).Valida<AggiornamentoListinoRequest>();
    }

    /// <summary>Le parole di almeno 3 caratteri, senza ripetizioni, al massimo le prime 8.</summary>
    internal static List<string> Parole(string? descrizione)
        => [.. Regex.Split((descrizione ?? "").Normalize().ToLowerInvariant(), @"[^\p{L}\p{Nd}]+")
            .Where(p => p.Length >= 3).Distinct().Take(MassimoParole)];

    /// <summary>Simile è chi contiene almeno metà delle parole scritte, arrotondata per eccesso (design D11).</summary>
    private static async Task<List<ArticoloSimileDto>> SimiliAsync(string? descrizione, AllestimentiDbContext db,
        CancellationToken ct)
    {
        var parole = Parole(descrizione);
        if (parole.Count == 0) return [];
        // Solo lettere e cifre: nessun carattere jolly di LIKE da proteggere.
        var modelli = parole.Select(p => $"%{p}%").ToArray();
        var testo = string.Join(' ', parole);
        var minimo = (parole.Count + 1) / 2;

        var trovati = await db.Articoli.AsNoTracking()
            .Select(x => new
            {
                Articolo = x,
                Trovate = modelli.Count(m => EF.Functions.ILike(
                    AllestimentiDbContext.SenzaAccenti(x.Descrizione), AllestimentiDbContext.SenzaAccenti(m))),
            })
            .Where(y => y.Trovate >= minimo)
            .OrderByDescending(y => y.Trovate)
            .ThenByDescending(y => EF.Functions.TrigramsSimilarity(
                AllestimentiDbContext.SenzaAccenti(y.Articolo.Descrizione), AllestimentiDbContext.SenzaAccenti(testo)))
            .ThenBy(y => y.Articolo.Codice)
            .Take(MassimoSimili)
            .Select(y => y.Articolo.Id)
            .ToListAsync(ct);
        var dati = await db.Articoli.AsNoTracking().Where(x => trovati.Contains(x.Id)).Select(Dto(db))
            .ToDictionaryAsync(x => x.Id, ct);
        return [.. trovati.Select(id => dati[id])
            .Select(x => new ArticoloSimileDto(x.Id, x.Codice, x.Descrizione, x.Categoria, x.PrezzoListino, x.Attivo))];
    }

    private static async Task<IResult> AggiornaListinoAsync(AggiornamentoListinoRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        if (req.CategoriaId is { } categoria && !await db.CategorieArticolo.AnyAsync(c => c.Id == categoria, ct))
            return Esiti.Campo("categoriaId", "Categoria non valida");

        var articoli = await db.Articoli.Where(x => x.Attivo).DellaCategoria(db, req.CategoriaId)
            .OrderBy(x => x.Codice).ThenBy(x => x.Id).ToListAsync(ct);
        var righe = articoli.Select(x => new RigaListinoDto(x.Id, x.Codice, x.Descrizione, x.PrezzoListino,
            Listino.NuovoPrezzo(x.PrezzoListino, req.Percentuale, req.Passo))).ToList();
        if (righe.Any(r => r.PrezzoNuovo > PrezzoMassimo)) return Esiti.Campo("percentuale", "Un prezzo diventerebbe troppo alto");

        var impronta = Impronta(req, righe);
        var variati = righe.Count(r => r.PrezzoNuovo != r.PrezzoAttuale);
        if (!req.Applica) return Results.Ok(new AggiornamentoListinoDto(righe, variati, impronta, false));
        if (req.Impronta != impronta) return Esiti.Conflitto(PrezziCambiati);

        foreach (var (x, r) in articoli.Zip(righe))
        {
            if (r.PrezzoNuovo == r.PrezzoAttuale) continue;
            x.PrezzoListino = r.PrezzoNuovo;
            x.Firma(ctx, false);
        }
        // Una sola transazione; xmin annulla tutto se un prezzo cambia tra la lettura e la scrittura.
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Esiti.Conflitto(PrezziCambiati);
        }
        return Results.Ok(new AggiornamentoListinoDto(righe, variati, impronta, true));
    }

    /// <summary>Dipende dai parametri, dagli articoli coinvolti e dai loro prezzi attuali.</summary>
    private static string Impronta(AggiornamentoListinoRequest req, List<RigaListinoDto> righe)
    {
        var c = CultureInfo.InvariantCulture;
        var testo = new StringBuilder().Append(c, $"{req.CategoriaId};{req.Percentuale:0.00};{req.Passo:0.00}");
        foreach (var r in righe) testo.Append(c, $"|{r.Id}:{r.PrezzoAttuale:0.00}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(testo.ToString())));
    }

    private static async Task<IResult> SalvaAsync(Articolo x, ArticoloRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        var nuovo = x.Id == 0;

        // Obbligatoria; chi non l'ha mai avuta può restare senza.
        if (req.CategoriaId is null && (nuovo || x.CategoriaId is not null)) return Esiti.Campo("categoriaId", CategoriaMancante);

        // I riferimenti devono essere dell'azienda; uno disattivato resta solo se era già quello dell'articolo.
        if (req.CategoriaId is { } categoria
            && !await db.CategorieArticolo.AnyAsync(c => c.Id == categoria && (c.Attivo || c.Id == x.CategoriaId), ct))
            return Esiti.Campo("categoriaId", "Categoria non valida");
        if (!await db.UnitaMisura.AnyAsync(u => u.Id == req.UnitaMisuraId && (u.Attivo || u.Id == x.UnitaMisuraId), ct))
            return Esiti.Campo("unitaMisuraId", "Unità di misura non valida");
        var aliquotaId = req.AliquotaIvaId ?? (nuovo
            ? await db.AliquoteIva.Where(a => a.Predefinita).Select(a => a.Id).FirstOrDefaultAsync(ct)
            : x.AliquotaIvaId);
        if (!await db.AliquoteIva.AnyAsync(a => a.Id == aliquotaId && (a.Attivo || a.Id == x.AliquotaIvaId), ct))
            return Esiti.Campo("aliquotaIvaId", "Aliquota IVA non valida");
        if (!req.GestitoAMagazzino && x.GestitoAMagazzino
            && await db.SaldiMagazzino.AnyAsync(s => s.ArticoloId == x.Id && s.Giacenza != 0, ct))
            return Esiti.Conflitto("La giacenza non è zero: azzerala prima di togliere la gestione a magazzino");

        // Il codice si assegna per ultimo, nella stessa transazione del salvataggio: se qualcosa fallisce il numero non
        // è consumato.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        Applica(x, req, aliquotaId);
        x.Firma(ctx, nuovo);
        if (nuovo)
        {
            try
            {
                x.Codice = (await db.AssegnaAsync(ctx.AziendaId, req.CategoriaId!.Value, 1, ct))[0];
            }
            catch (NumeratoreEsauritoException e)
            {
                return Esiti.Conflitto(e.Message);
            }
            db.Articoli.Add(x);
        }
        if (await db.SalvaOConflittoAsync(CodiceDuplicato, ct) is { } conflitto) return conflitto;
        await tx.CommitAsync(ct);
        var dto = await db.Articoli.AsNoTracking().Where(a => a.Id == x.Id).Select(Dto(db)).FirstAsync(ct);
        return nuovo ? Results.Created((string?)null, dto) : Results.Ok(dto);
    }

    /// <summary>Copia sull'articolo una richiesta già validata (usata anche dall'importazione).</summary>
    internal static void Applica(Articolo x, ArticoloRequest req, int aliquotaId)
    {
        static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        x.Descrizione = req.Descrizione.Trim();
        x.DescrizioneEstesa = Pulito(req.DescrizioneEstesa);
        x.Tipo = req.Tipo;
        x.CategoriaId = req.CategoriaId;
        x.UnitaMisuraId = req.UnitaMisuraId;
        x.PrezzoListino = req.PrezzoListino!.Value;
        x.Costo = req.Costo;
        x.AliquotaIvaId = aliquotaId;
        x.PesoKg = req.PesoKg;
        x.CodiceBarre = Pulito(req.CodiceBarre);
        x.GestitoAMagazzino = req.GestitoAMagazzino;
        x.ScortaMinima = req.GestitoAMagazzino ? req.ScortaMinima : null;
        x.Attivo = req.Attivo ?? x.Attivo;
    }
}
