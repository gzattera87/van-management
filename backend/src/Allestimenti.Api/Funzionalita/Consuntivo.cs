using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record CostiDto(decimal Manodopera, decimal Materiali, decimal Altro, decimal Totale);

public record LavorazioneScostamentoDto(int? TipoLavorazioneId, string Nome, int MinutiPrevisti, int Minuti,
    decimal CostoPrevisto, decimal Costo);

/// <param name="Stima">La manodopera è a costi standard: la vista di Gestione, mai il costo reale.</param>
/// <param name="MinutiACorpo">Quanti dei minuti effettivi sono compresi nel compenso a corpo di un collaboratore: non costano.</param>
/// <param name="MarginePrevisto">Null senza preventivo: non c'è un budget con cui confrontare.</param>
public record ConsuntivoDto(int CommessaId, bool Stima, TipoCommessa Tipo, StatoCommessa Stato, bool ConPreventivo,
    decimal Ricavo, OrigineRicavo OrigineRicavo, CostiDto Previsto, CostiDto Effettivo, decimal? MarginePrevisto,
    decimal Margine, int MinutiPrevisti, int Minuti, bool Parziale, IReadOnlyList<string> Mancanze, decimal Residuo,
    bool Chiuso, DateTimeOffset? ChiusoIl, string? ChiusoDa, string? MotivoRiapertura,
    IReadOnlyList<ScostamentoArticolo> Articoli, IReadOnlyList<LavorazioneScostamentoDto> Lavorazioni, int MinutiACorpo);

/// <param name="Conferma">Serve se il consuntivo è parziale o restano importi da fatturare.</param>
public record ChiudiConsuntivoRequest(bool Conferma = false);

public record RiapriConsuntivoRequest(string Motivo);

public sealed class RiapriConsuntivoValidator : AbstractValidator<RiapriConsuntivoRequest>
{
    public RiapriConsuntivoValidator()
        => RuleFor(x => x.Motivo).NotEmpty().WithMessage("Indica il motivo").MaximumLength(500);
}

public static class ConsuntivoEndpoints
{
    public const string Chiuso = "Il consuntivo della commessa è chiuso: per modificarla l'Amministratore deve riaprirlo";

    /// <summary>Dopo la chiusura ore, prelievi, costi e stato della commessa non si toccano.</summary>
    internal static async Task<bool> ConsuntivoChiusoAsync(this AllestimentiDbContext db, int? commessaId, CancellationToken ct)
        => commessaId is { } id && await db.ConsuntiviCommessa.AnyAsync(c => c.CommessaId == id && c.Chiuso, ct);

    /// <summary>/gestione/commesse/{id}/consuntivo: manodopera a costi standard.</summary>
    public static void MapConsuntivo(this RouteGroupBuilder g)
        => g.MapGet("/{id:int}/consuntivo", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await SchedaAsync(db, id, false, ct) is { } x ? Results.Ok(x) : Results.NotFound());

    /// <summary>/admin/commesse/{id}/consuntivo: costo reale, chiusura e riapertura.</summary>
    public static void MapConsuntivoAdmin(this RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}/consuntivo", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await SchedaAsync(db, id, true, ct) is { } x ? Results.Ok(x) : Results.NotFound());
        g.MapPost("/{id:int}/consuntivo/chiudi", ChiudiAsync);
        g.MapPost("/{id:int}/consuntivo/riapri", RiapriAsync).Valida<RiapriConsuntivoRequest>();
    }

    private static async Task<ConsuntivoDto?> SchedaAsync(AllestimentiDbContext db, int id, bool reale, CancellationToken ct)
    {
        if (await db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return null;
        var caricatore = new CaricatoreConsuntivo(db);
        var d = (await caricatore.CaricaAsync([x], reale, ct))[id];
        var r = Calcola(d, reale);
        var chiusura = await db.ConsuntiviCommessa.AsNoTracking().FirstOrDefaultAsync(c => c.CommessaId == id, ct);
        var chiuso = chiusura is { Chiuso: true };

        // A consuntivo chiuso valgono i numeri della fotografia; il dettaglio per articolo e lavorazione resta calcolato.
        var ricavo = chiuso ? chiusura!.Ricavo : r.Ricavo;
        var effettivo = chiuso
            ? new CostiConsuntivo(reale ? chiusura!.CostoManodopera : chiusura!.CostoManodoperaStandard,
                chiusura.CostoMateriali, chiusura.CostoAltro)
            : r.Effettivo;
        IReadOnlyList<string> mancanze = chiuso ? (reale ? chiusura!.Mancanze : chiusura!.MancanzeStandard) : r.Mancanze;
        var chiusoDa = chiuso
            ? (await CommesseEndpoints.NomiDipendentiAsync(db, [chiusura!.ChiusoDaId], ct)).GetValueOrDefault(chiusura!.ChiusoDaId)
            : null;
        var conPreventivo = x.PreventivoId is not null;

        return new ConsuntivoDto(x.Id, !reale, x.Tipo, x.Stato, conPreventivo, ricavo, d.Origine, Dto(r.Previsto),
            Dto(effettivo), conPreventivo ? x.RicavoPrevisto - r.Previsto.Totale : null, ricavo - effettivo.Totale,
            r.MinutiPrevisti, chiuso ? chiusura!.Minuti : r.Minuti,
            chiuso ? (reale ? chiusura!.Parziale : chiusura!.ParzialeStandard) : r.Parziale, mancanze, d.Residuo,
            chiuso, chiuso ? chiusura!.ChiusoIl : null, chiusoDa, chiusura?.MotivoRiapertura, r.Articoli,
            [
                .. r.Lavorazioni.Select(l => new LavorazioneScostamentoDto(l.TipoLavorazioneId,
                        l.TipoLavorazioneId is { } t ? caricatore.Lavorazioni[t].Nome : "Senza lavorazione",
                        l.MinutiPrevisti, l.Minuti, l.CostoPrevisto, l.Costo))
                    .OrderBy(l => l.TipoLavorazioneId is null).ThenBy(l => l.Nome),
            ],
            d.MinutiACorpo);
    }

    private static CostiDto Dto(CostiConsuntivo c) => new(c.Manodopera, c.Materiali, c.Altro, c.Totale);

    internal static RisultatoConsuntivo Calcola(DatiCommessa d, bool reale)
    {
        var r = CalcolatoreConsuntivo.Calcola(d.Dati,
            reale ? "ore senza costo orario" : "ore senza costo standard (lavorazione non indicata)");
        return r with { Mancanze = [.. r.Mancanze, .. d.MancanzeRicavo] };
    }

    private static async Task<IResult> ChiudiAsync(int id, ChiudiConsuntivoRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, TimeProvider clock, CancellationToken ct)
    {
        if (await db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) is not { } x) return Results.NotFound();
        if (x.Stato != StatoCommessa.Consegnata)
            return Esiti.Conflitto("Si chiude il consuntivo di una commessa consegnata");
        var chiusura = await db.ConsuntiviCommessa.FirstOrDefaultAsync(c => c.CommessaId == id, ct);
        if (chiusura is { Chiuso: true }) return Esiti.Conflitto("Il consuntivo è già chiuso");

        var caricatore = new CaricatoreConsuntivo(db);
        var d = (await caricatore.CaricaAsync([x], true, ct))[id];
        var reale = Calcola(d, true);
        var standard = Calcola((await caricatore.CaricaAsync([x], false, ct))[id], false);

        if (!req.Conferma && (reale.Parziale || d.Residuo > 0))
        {
            var titolo = d.Residuo > 0
                ? $"Restano {d.Residuo:0.00} € da fatturare (IVA esclusa): conferma per chiudere comunque"
                : "Il consuntivo è parziale: conferma per chiudere comunque";
            return Results.Problem(statusCode: 409, type: "conferma-chiusura", title: titolo,
                extensions: new Dictionary<string, object?> { ["residuo"] = d.Residuo, ["mancanze"] = reale.Mancanze });
        }

        if (chiusura is null)
        {
            chiusura = new ConsuntivoCommessa { CommessaId = id };
            db.ConsuntiviCommessa.Add(chiusura);
        }
        chiusura.Chiuso = true;
        chiusura.ChiusoIl = clock.GetUtcNow();
        chiusura.ChiusoDaId = ctx.DipendenteId;
        chiusura.Ricavo = reale.Ricavo;
        chiusura.CostoManodopera = reale.Effettivo.Manodopera;
        chiusura.CostoManodoperaStandard = standard.Effettivo.Manodopera;
        chiusura.CostoMateriali = reale.Effettivo.Materiali;
        chiusura.CostoAltro = reale.Effettivo.Altro;
        chiusura.Minuti = reale.Minuti;
        chiusura.Parziale = reale.Parziale;
        chiusura.ParzialeStandard = standard.Parziale;
        chiusura.Mancanze = [.. reale.Mancanze];
        chiusura.MancanzeStandard = [.. standard.Mancanze];
        if (await db.SalvaOConflittoAsync("Il consuntivo è già chiuso", ct) is { } conflitto) return conflitto;
        return Results.Ok(await SchedaAsync(db, id, true, ct));
    }

    private static async Task<IResult> RiapriAsync(int id, RiapriConsuntivoRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, TimeProvider clock, CancellationToken ct)
    {
        if (!await db.Commesse.AnyAsync(c => c.Id == id, ct)) return Results.NotFound();
        if (await db.ConsuntiviCommessa.FirstOrDefaultAsync(c => c.CommessaId == id && c.Chiuso, ct) is not { } chiusura)
            return Esiti.Conflitto("Il consuntivo non è chiuso");
        chiusura.Chiuso = false;
        chiusura.RiapertoIl = clock.GetUtcNow();
        chiusura.RiapertoDaId = ctx.DipendenteId;
        chiusura.MotivoRiapertura = req.Motivo.Trim();
        await db.SaveChangesAsync(ct);
        return Results.Ok(await SchedaAsync(db, id, true, ct));
    }
}
