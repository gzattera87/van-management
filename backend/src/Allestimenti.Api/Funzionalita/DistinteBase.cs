using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record DistintaVersioneDto(int Id, short Versione, StatoDistinta Stato, DateTimeOffset? AttivataIl,
    DateTimeOffset ModificatoIl);

public record RigaDistintaDto(int ArticoloId, string Codice, string Descrizione, string Unita, decimal Quantita,
    decimal ScartoPercento, string? Note);

public record FaseDistintaDto(int TipoLavorazioneId, string Lavorazione, string? Descrizione, int Minuti);

/// <param name="Revisione">Da rimandare al salvataggio: cambia a ogni modifica della distinta.</param>
public record DistintaDto(int Id, int ArticoloId, short Versione, StatoDistinta Stato, string? Note,
    DateTimeOffset? AttivataIl, uint Revisione, List<RigaDistintaDto> Righe, List<FaseDistintaDto> Fasi);

public record RigaDistintaRequest(int ArticoloId, decimal Quantita, decimal ScartoPercento = 0, string? Note = null);

public record FaseDistintaRequest(int TipoLavorazioneId, int Minuti, string? Descrizione = null);

/// <summary>La bozza intera: l'ordine di righe e fasi è quello degli elenchi.</summary>
public record DistintaRequest(uint Revisione, string? Note, List<RigaDistintaRequest> Righe,
    List<FaseDistintaRequest> Fasi);

public record NuovaDistintaRequest(int? CopiaDa = null);

public record ComponenteMancanteDto(int ArticoloId, string Codice, string Descrizione);

/// <param name="Costo">Parziale se <paramref name="SenzaCosto"/> non è vuoto.</param>
/// <param name="Differenza">Prezzo suggerito meno listino attuale dell'assieme.</param>
public record CalcoloDistintaDto(decimal Costo, decimal PrezzoSuggerito, int Minuti, decimal PesoKg,
    decimal PrezzoListino, decimal Differenza, List<ComponenteMancanteDto> SenzaCosto,
    List<ComponenteMancanteDto> SenzaPeso);

public record UtilizzoArticoloDto(int DistintaId, int ArticoloId, string Codice, string Descrizione, short Versione,
    StatoDistinta Stato, decimal Quantita, string Unita);

public sealed class DistintaValidator : AbstractValidator<DistintaRequest>
{
    public const int MassimoRighe = 500;

    public DistintaValidator()
    {
        RuleFor(x => x.Note).MaximumLength(2000);
        RuleFor(x => x.Righe).NotNull().Must(r => r is null || r.Count <= MassimoRighe)
            .WithMessage($"Al massimo {MassimoRighe} materiali");
        RuleFor(x => x.Fasi).NotNull().Must(f => f is null || f.Count <= MassimoRighe)
            .WithMessage($"Al massimo {MassimoRighe} fasi");
        RuleForEach(x => x.Righe).ChildRules(r =>
        {
            r.RuleFor(x => x.ArticoloId).GreaterThan(0).WithMessage("Scegli l'articolo");
            r.RuleFor(x => x.Quantita).GreaterThan(0m).WithMessage("La quantità deve essere maggiore di zero")
                .PrecisionScale(10, 3, true).WithMessage("Al massimo 3 decimali e 7 cifre intere");
            r.RuleFor(x => x.ScartoPercento).InclusiveBetween(0m, 100m).WithMessage("Lo scarto va da 0 a 100")
                .PrecisionScale(5, 2, true).WithMessage("Al massimo 2 decimali");
            r.RuleFor(x => x.Note).MaximumLength(200);
        });
        RuleForEach(x => x.Fasi).ChildRules(f =>
        {
            f.RuleFor(x => x.TipoLavorazioneId).GreaterThan(0).WithMessage("Scegli la lavorazione");
            f.RuleFor(x => x.Minuti).GreaterThan(0).WithMessage("Indica i minuti")
                .LessThanOrEqualTo(100_000).WithMessage("Al massimo 100.000 minuti");
            f.RuleFor(x => x.Descrizione).MaximumLength(200);
        });
    }
}

/// <summary>/aziende/{aziendaId}/gestione: distinte base, calcolo e "dove è usato".</summary>
public static class DistinteBaseEndpoints
{
    private const string SolaLettura = "Solo la bozza si può modificare: crea una nuova versione";
    private const string BozzaEsistente = "C'è già una bozza per questo articolo";
    private const string Cambiata = "La distinta è cambiata nel frattempo: ricarica e riprova";
    private const string NonAssieme = "La distinta è solo degli articoli di tipo Assieme";

    public static void MapDistinteArticolo(this RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}/distinte", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.Articoli.AnyAsync(a => a.Id == id, ct)
                ? Results.Ok(await db.DistinteBase.AsNoTracking().Where(d => d.ArticoloId == id)
                    .OrderByDescending(d => d.Versione)
                    .Select(d => new DistintaVersioneDto(d.Id, d.Versione, d.Stato, d.AttivataIl, d.ModificatoIl))
                    .ToListAsync(ct))
                : Results.NotFound());

        g.MapPost("/{id:int}/distinte", CreaAsync);
        g.MapGet("/{id:int}/usato-in", UsatoInAsync);
    }

    public static void MapDistinte(this RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await SchedaAsync(db, id, ct) is { } x ? Results.Ok(x) : Results.NotFound());

        g.MapPut("/{id:int}", SalvaAsync).Valida<DistintaRequest>();

        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
        {
            if (await db.DistinteBase.FirstOrDefaultAsync(d => d.Id == id, ct) is not { } x) return Results.NotFound();
            if (x.Stato != StatoDistinta.Bozza) return Esiti.Conflitto("Si elimina solo una bozza");
            db.DistinteBase.Remove(x);
            return await db.SalvaOConflittoAsync(Cambiata, ct) ?? Results.NoContent();
        });

        g.MapPost("/{id:int}/attiva", AttivaAsync);
        g.MapGet("/{id:int}/calcolo", CalcoloAsync);
    }

    private static async Task<IResult> CreaAsync(int id, NuovaDistintaRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, CancellationToken ct)
    {
        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        await BloccaAsync(db, azienda.Id, ct);

        if (await db.Articoli.FirstOrDefaultAsync(a => a.Id == id, ct) is not { } articolo) return Results.NotFound();
        if (articolo.Tipo != TipoArticolo.Assieme) return Esiti.Campo("articoloId", NonAssieme);
        if (await db.DistinteBase.AnyAsync(d => d.ArticoloId == id && d.Stato == StatoDistinta.Bozza, ct))
            return Esiti.Conflitto(BozzaEsistente);

        var ultima = await db.DistinteBase.Where(d => d.ArticoloId == id).MaxAsync(d => (short?)d.Versione, ct) ?? 0;
        var nuova = new DistintaBase { ArticoloId = id, Versione = (short)(ultima + 1) };
        if (req.CopiaDa is { } origineId)
        {
            var origine = await db.DistinteBase.AsNoTracking().Include(d => d.Righe).Include(d => d.Fasi)
                .FirstOrDefaultAsync(d => d.Id == origineId && d.ArticoloId == id, ct);
            if (origine is null) return Esiti.Campo("copiaDa", "Versione da copiare non trovata");
            // Da quando l'origine è stata scritta le altre distinte possono essere cambiate.
            if (await ControllaGrafoAsync(db, id, [.. origine.Righe.Select(r => r.ArticoloId)], ct) is { } errore)
                return errore;
            nuova.Note = origine.Note;
            nuova.Righe =
            [
                .. origine.Righe.Select(r => new RigaDistinta
                {
                    ArticoloId = r.ArticoloId, Quantita = r.Quantita, ScartoPercento = r.ScartoPercento, Note = r.Note,
                    Ordine = r.Ordine,
                }),
            ];
            nuova.Fasi =
            [
                .. origine.Fasi.Select(f => new FaseDistinta
                {
                    TipoLavorazioneId = f.TipoLavorazioneId, Descrizione = f.Descrizione, Minuti = f.Minuti,
                    Ordine = f.Ordine,
                }),
            ];
        }
        nuova.Firma(ctx, true);
        db.DistinteBase.Add(nuova);
        if (await db.SalvaOConflittoAsync(BozzaEsistente, ct) is { } conflitto) return conflitto;
        await transazione.CommitAsync(ct);
        return Results.Created((string?)null, await SchedaAsync(db, nuova.Id, ct));
    }

    private static async Task<IResult> SalvaAsync(int id, DistintaRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IAziendaCorrente azienda, CancellationToken ct)
    {
        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        await BloccaAsync(db, azienda.Id, ct);

        var x = await db.DistinteBase.Include(d => d.Righe).Include(d => d.Fasi).FirstOrDefaultAsync(d => d.Id == id, ct);
        if (x is null) return Results.NotFound();
        if (x.Stato != StatoDistinta.Bozza) return Esiti.Conflitto(SolaLettura);
        if (!await db.Articoli.AnyAsync(a => a.Id == x.ArticoloId && a.Tipo == TipoArticolo.Assieme, ct))
            return Esiti.Campo("articoloId", NonAssieme);

        // I riferimenti devono essere dell'azienda; uno disattivato resta solo se la bozza lo aveva già.
        var componenti = req.Righe.Select(r => r.ArticoloId).Distinct().ToList();
        var giaPresenti = x.Righe.Select(r => r.ArticoloId).ToList();
        var validi = await db.Articoli.Where(a => componenti.Contains(a.Id) && (a.Attivo || giaPresenti.Contains(a.Id)))
            .Select(a => a.Id).ToListAsync(ct);
        for (var i = 0; i < req.Righe.Count; i++)
            if (!validi.Contains(req.Righe[i].ArticoloId))
                return Esiti.Campo($"righe[{i}].articoloId", "Articolo non valido");

        var lavorazioni = req.Fasi.Select(f => f.TipoLavorazioneId).Distinct().ToList();
        var giaUsate = x.Fasi.Select(f => f.TipoLavorazioneId).ToList();
        var valide = await db.TipiLavorazione
            .Where(t => lavorazioni.Contains(t.Id) && (t.Attivo || giaUsate.Contains(t.Id)))
            .Select(t => t.Id).ToListAsync(ct);
        for (var i = 0; i < req.Fasi.Count; i++)
            if (!valide.Contains(req.Fasi[i].TipoLavorazioneId))
                return Esiti.Campo($"fasi[{i}].tipoLavorazioneId", "Lavorazione non valida");

        if (await ControllaGrafoAsync(db, x.ArticoloId, componenti, ct) is { } errore) return errore;

        static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        x.Note = Pulito(req.Note);
        x.Righe.Clear();
        x.Righe.AddRange(req.Righe.Select((r, i) => new RigaDistinta
        {
            ArticoloId = r.ArticoloId, Quantita = r.Quantita, ScartoPercento = r.ScartoPercento, Note = Pulito(r.Note),
            Ordine = (short)i,
        }));
        x.Fasi.Clear();
        x.Fasi.AddRange(req.Fasi.Select((f, i) => new FaseDistinta
        {
            TipoLavorazioneId = f.TipoLavorazioneId, Descrizione = Pulito(f.Descrizione), Minuti = f.Minuti,
            Ordine = (short)i,
        }));
        x.Firma(ctx, false);
        // La distinta si riscrive anche se cambiano solo le righe: così la revisione (xmin) avanza sempre.
        var voce = db.Entry(x);
        voce.Property(d => d.ModificatoIl).IsModified = true;
        voce.Property<uint>(AllestimentiDbContext.Revisione).OriginalValue = req.Revisione;
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        await transazione.CommitAsync(ct);
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    /// <summary>La bozza diventa la versione attiva e quella attiva si archivia.</summary>
    private static async Task<IResult> AttivaAsync(int id, AllestimentiDbContext db, ContestoRichiesta ctx,
        IAziendaCorrente azienda, TimeProvider clock, CancellationToken ct)
    {
        await using var transazione = await db.Database.BeginTransactionAsync(ct);
        await BloccaAsync(db, azienda.Id, ct);

        var x = await db.DistinteBase.Include(d => d.Righe).Include(d => d.Fasi).FirstOrDefaultAsync(d => d.Id == id, ct);
        if (x is null) return Results.NotFound();
        if (x.Stato != StatoDistinta.Bozza) return Esiti.Conflitto("Si attiva solo una bozza");
        if (!await db.Articoli.AnyAsync(a => a.Id == x.ArticoloId && a.Tipo == TipoArticolo.Assieme, ct))
            return Esiti.Campo("articoloId", NonAssieme);
        if (x.Righe.Count == 0 && x.Fasi.Count == 0)
            return Esiti.Campo("righe", "La distinta è vuota: aggiungi almeno un materiale o una fase");
        if (await ControllaGrafoAsync(db, x.ArticoloId, [.. x.Righe.Select(r => r.ArticoloId)], ct) is { } errore)
            return errore;

        // Prima si archivia la precedente: l'indice unico ammette una sola attiva.
        var precedente = await db.DistinteBase
            .FirstOrDefaultAsync(d => d.ArticoloId == x.ArticoloId && d.Stato == StatoDistinta.Attiva, ct);
        if (precedente is not null)
        {
            precedente.Stato = StatoDistinta.Archiviata;
            precedente.Firma(ctx, false);
            if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } occupata) return occupata;
        }
        x.Stato = StatoDistinta.Attiva;
        x.AttivataIl = clock.GetUtcNow();
        x.Firma(ctx, false);
        if (await db.SalvaOConflittoAsync(Cambiata, ct) is { } conflitto) return conflitto;
        await transazione.CommitAsync(ct);
        return Results.Ok(await SchedaAsync(db, id, ct));
    }

    private static async Task<IResult> CalcoloAsync(int id, AllestimentiDbContext db, CancellationToken ct)
    {
        var x = await db.DistinteBase.AsNoTracking().Include(d => d.Righe).Include(d => d.Fasi)
            .FirstOrDefaultAsync(d => d.Id == id, ct);
        if (x is null) return Results.NotFound();

        var (r, articoli) = await CalcolaAsync(db, x, ct);
        List<ComponenteMancanteDto> Mancanti(IReadOnlyList<int> mancanti) =>
        [
            .. mancanti.Select(i => articoli[i]).OrderBy(a => a.Codice)
                .Select(a => new ComponenteMancanteDto(a.Id, a.Codice, a.Descrizione)),
        ];
        var listino = articoli[x.ArticoloId].PrezzoListino;
        return Results.Ok(new CalcoloDistintaDto(r.Costo, r.PrezzoSuggerito, r.Minuti, r.PesoKg, listino,
            r.PrezzoSuggerito - listino, Mancanti(r.SenzaCosto), Mancanti(r.SenzaPeso)));
    }

    /// <summary>Calcolo di una distinta: le sottodistinte sono quelle attive oggi, con i costi e le tariffe di oggi.</summary>
    internal static async Task<(RisultatoDistinta Risultato, Dictionary<int, Articolo> Articoli)> CalcolaAsync(
        AllestimentiDbContext db, DistintaBase x, CancellationToken ct)
    {
        // Le sottodistinte sono quelle attive oggi, con i costi e le tariffe di oggi.
        var attive = await db.DistinteBase.AsNoTracking().Where(d => d.Stato == StatoDistinta.Attiva)
            .Include(d => d.Righe).Include(d => d.Fasi).AsSplitQuery().ToListAsync(ct);
        var lavorazioni = await db.TipiLavorazione.AsNoTracking().ToDictionaryAsync(t => t.Id, ct);
        ContenutoDistinta Contenuto(DistintaBase d) => new(
            [.. d.Righe.Select(r => new ComponenteDistinta(r.ArticoloId, r.Quantita, r.ScartoPercento))],
            [.. d.Fasi.Select(f => new LavoroDistinta(f.Minuti, lavorazioni[f.TipoLavorazioneId].CostoOrarioStandard,
                lavorazioni[f.TipoLavorazioneId].TariffaOraria))]);

        var ids = attive.Append(x).SelectMany(d => d.Righe).Select(r => r.ArticoloId).Append(x.ArticoloId).Distinct().ToList();
        var articoli = await db.Articoli.AsNoTracking().Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        var sotto = attive.ToDictionary(d => d.ArticoloId);
        var dati = articoli.Values.ToDictionary(a => a.Id, a => new ArticoloCalcolo(a.Id, a.PrezzoListino, a.Costo, a.PesoKg,
            a.Tipo == TipoArticolo.Assieme && sotto.TryGetValue(a.Id, out var d) ? Contenuto(d) : null));

        return (CalcolatoreDistinta.Calcola(Contenuto(x), dati), articoli);
    }

    private static async Task<IResult> UsatoInAsync(int id, AllestimentiDbContext db, CancellationToken ct)
    {
        if (!await db.Articoli.AnyAsync(a => a.Id == id, ct)) return Results.NotFound();
        var unita = await db.Articoli.Where(a => a.Id == id)
            .Select(a => db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).First()).FirstAsync(ct);
        var usi = await db.DistinteBase.AsNoTracking()
            .Where(d => d.Stato != StatoDistinta.Archiviata && d.Righe.Any(r => r.ArticoloId == id))
            .Join(db.Articoli, d => d.ArticoloId, a => a.Id, (d, a) => new
            {
                d.Id, d.ArticoloId, a.Codice, a.Descrizione, d.Versione, d.Stato,
                Quantita = d.Righe.Where(r => r.ArticoloId == id).Sum(r => r.Quantita),
            })
            .ToListAsync(ct);
        return Results.Ok(usi.OrderBy(u => u.Codice).ThenByDescending(u => u.Versione)
            .Select(u => new UtilizzoArticoloDto(u.Id, u.ArticoloId, u.Codice, u.Descrizione, u.Versione, u.Stato,
                u.Quantita, unita))
            .ToList());
    }

    private static async Task<DistintaDto?> SchedaAsync(AllestimentiDbContext db, int id, CancellationToken ct)
    {
        var x = await db.DistinteBase.AsNoTracking().Where(d => d.Id == id)
            .Select(d => new { d, Revisione = EF.Property<uint>(d, AllestimentiDbContext.Revisione) })
            .FirstOrDefaultAsync(ct);
        if (x is null) return null;
        var righe = await db.DistinteBase.Where(d => d.Id == id).SelectMany(d => d.Righe)
            .Join(db.Articoli, r => r.ArticoloId, a => a.Id, (r, a) => new
            {
                r.Ordine, r.ArticoloId, a.Codice, a.Descrizione,
                Unita = db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).First(),
                r.Quantita, r.ScartoPercento, r.Note,
            })
            .ToListAsync(ct);
        var fasi = await db.DistinteBase.Where(d => d.Id == id).SelectMany(d => d.Fasi)
            .Join(db.TipiLavorazione, f => f.TipoLavorazioneId, t => t.Id,
                (f, t) => new { f.Ordine, f.TipoLavorazioneId, t.Nome, f.Descrizione, f.Minuti })
            .ToListAsync(ct);
        return new DistintaDto(x.d.Id, x.d.ArticoloId, x.d.Versione, x.d.Stato, x.d.Note, x.d.AttivataIl, x.Revisione,
            [.. righe.OrderBy(r => r.Ordine).Select(r => new RigaDistintaDto(r.ArticoloId, r.Codice, r.Descrizione, r.Unita,
                r.Quantita, r.ScartoPercento, r.Note))],
            [.. fasi.OrderBy(f => f.Ordine).Select(f => new FaseDistintaDto(f.TipoLavorazioneId, f.Nome, f.Descrizione,
                f.Minuti))]);
    }

    /// <summary>
    /// Una scrittura di distinte per azienda alla volta, fino alla fine della transazione: due salvataggi
    /// contemporanei non possono chiudere un ciclo che nessuno dei due vede.
    /// </summary>
    private static Task BloccaAsync(AllestimentiDbContext db, int aziendaId, CancellationToken ct)
        => db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext('DistinteBase'), {aziendaId})", ct);

    /// <summary>400 se con quei componenti l'articolo conterrebbe sé stesso o si superano i livelli ammessi.</summary>
    private static async Task<IResult?> ControllaGrafoAsync(AllestimentiDbContext db, int articoloId,
        List<int> componenti, CancellationToken ct)
    {
        var distinte = db.DistinteBase.Where(d => d.Stato != StatoDistinta.Archiviata);
        var assiemi = await distinte.Select(d => d.ArticoloId).Distinct().ToListAsync(ct);
        var archi = await distinte.SelectMany(d => d.Righe, (d, r) => new { Padre = d.ArticoloId, r.ArticoloId })
            .Distinct().ToListAsync(ct);
        var figli = assiemi.ToDictionary(a => a, _ => new HashSet<int>());
        foreach (var arco in archi) figli[arco.Padre].Add(arco.ArticoloId);

        if (GrafoDistinte.Ciclo(articoloId, componenti, figli) is { } ciclo)
        {
            var codici = await db.Articoli.Where(a => ciclo.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Codice, ct);
            return Esiti.Campo("righe", "Ciclo nella distinta: " + string.Join(" → ", ciclo.Select(i => codici[i])));
        }
        return GrafoDistinte.Livelli(articoloId, componenti, figli) > GrafoDistinte.LivelliMassimi
            ? Esiti.Campo("righe", $"Troppe sottodistinte: al massimo {GrafoDistinte.LivelliMassimi} livelli")
            : null;
    }
}
