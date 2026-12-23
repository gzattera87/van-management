using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

// --- Contratti visti anche dagli Operatori: mai costi né importi ---

/// <param name="Giacenza">Null se l'articolo non è gestito a magazzino (non si preleva).</param>
/// <param name="Extra">Prelevato ma non previsto dal budget.</param>
public record MaterialeDto(int ArticoloId, string Codice, string Descrizione, string Unita, decimal Previsto,
    decimal Prelevato, decimal? Giacenza, bool Gestito, bool Extra);

public record RigaPrelievoRequest(int ArticoloId, decimal Quantita, Guid ChiaveClient);
public record PrelievoRequest(List<RigaPrelievoRequest>? Righe);
public record EsitoPrelievoDto(List<MaterialeDto> Materiali, List<string> Avvisi);
public record ArticoloCercatoDto(int Id, string Codice, string Descrizione, string Unita, decimal Giacenza);

public sealed class PrelievoValidator : AbstractValidator<PrelievoRequest>
{
    public PrelievoValidator()
    {
        RuleFor(x => x.Righe).NotEmpty().WithMessage("Indica almeno un materiale")
            .Must(r => r is null || r.Count <= 100).WithMessage("Al massimo 100 materiali alla volta")
            .Must(r => r is null || r.Select(x => x.ChiaveClient).Distinct().Count() == r.Count)
            .WithMessage("Chiavi ripetute");
        RuleForEach(x => x.Righe).ChildRules(r =>
        {
            r.RuleFor(x => x.Quantita).GreaterThan(0).WithMessage("La quantità deve essere maggiore di zero")
                .PrecisionScale(10, 3, true).WithMessage("Al massimo 3 decimali e 7 cifre intere");
            r.RuleFor(x => x.ChiaveClient).NotEmpty().WithMessage("Chiave non valida");
        });
    }
}

public static class MaterialiCommessaEndpoints
{
    public const string AvvisoNegativa = "Giacenza negativa: avvisa l'ufficio";

    /// <summary>/aziende/{aziendaId}/commesse/{id}/(materiali|prelievi|resi): tutti i ruoli.</summary>
    public static void MapMaterialiCommessa(this RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}/materiali", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var stato = await db.Commesse.Where(c => c.Id == id).Select(c => (StatoCommessa?)c.Stato).FirstOrDefaultAsync(ct);
            // L'Operatore vede le commesse attive; l'ufficio anche quelle chiuse.
            if (stato is null || (ctx.Ruolo == RuoloDipendente.Operatore
                    && stato is StatoCommessa.Consegnata or StatoCommessa.Annullata))
                return Results.NotFound();
            return Results.Ok(await MaterialiAsync(db, id, ct));
        });
        g.MapPost("/{id:int}/prelievi", (int id, PrelievoRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            TimeProvider clock, CancellationToken ct) => MuoviAsync(id, req, TipoMovimento.Prelievo, db, ctx, clock, ct))
            .Valida<PrelievoRequest>();
        g.MapPost("/{id:int}/resi", (int id, PrelievoRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            TimeProvider clock, CancellationToken ct) => MuoviAsync(id, req, TipoMovimento.Reso, db, ctx, clock, ct))
            .Valida<PrelievoRequest>();
    }

    /// <summary>/aziende/{aziendaId}/articoli/cerca: per il materiale extra. Solo quelli a magazzino.</summary>
    public static void MapRicercaArticoli(this RouteGroupBuilder g)
    {
        // tutti=true: l'intero elenco, che il dispositivo tiene per cercare senza rete.
        g.MapGet("/cerca", async (string? q, bool? tutti, AllestimentiDbContext db, CancellationToken ct) =>
        {
            var testo = q?.Trim().ToLower() ?? "";
            return await ArticoliEndpoints.CercaArticolo(
                    db.Articoli.AsNoTracking().Where(a => a.Attivo && a.GestitoAMagazzino), db, q)
                .OrderByDescending(a => a.Codice.ToLower() == testo || (a.CodiceBarre ?? "").ToLower() == testo)
                .ThenByDescending(a => a.Codice.ToLower().StartsWith(testo))
                .ThenBy(a => a.Codice)
                .Take(tutti == true ? 5000 : ArticoliEndpoints.MassimoRicerca)
                .Select(a => new ArticoloCercatoDto(a.Id, a.Codice, a.Descrizione,
                    db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).First(),
                    db.SaldiMagazzino.Where(s => s.ArticoloId == a.Id).Select(s => (decimal?)s.Giacenza).FirstOrDefault() ?? 0))
                .ToListAsync(ct);
        });
    }

    /// <summary>Tutto in una transazione: con una riga rifiutata non si registra nulla.</summary>
    private static Task<IResult> MuoviAsync(int id, PrelievoRequest req, TipoMovimento tipo, AllestimentiDbContext db,
        ContestoRichiesta ctx, TimeProvider clock, CancellationToken ct)
    {
        var registro = new RegistroMagazzino(db, ctx);
        return registro.EseguiAsync(async () =>
        {
            var stato = await db.Commesse.Where(c => c.Id == id).Select(c => (StatoCommessa?)c.Stato).FirstOrDefaultAsync(ct)
                ?? throw new MagazzinoException(Results.NotFound());
            var oggi = await db.OggiAsync(ctx.AziendaId, clock, ct);
            var negativa = false;
            var righe = req.Righe!.Select((r, i) => (Riga: r, Indice: i)).OrderBy(x => x.Riga.ArticoloId).ToList();
            foreach (var (r, i) in righe)
            {
                var gestito = await db.Articoli.Where(a => a.Id == r.ArticoloId).Select(a => (bool?)a.GestitoAMagazzino)
                    .FirstOrDefaultAsync(ct);
                if (gestito is null) throw new MagazzinoException(Esiti.Campo($"righe[{i}].articoloId", "Articolo non valido"));
                var saldo = await registro.BloccaAsync(r.ArticoloId, ct);

                // Invio ripetuto (risposta persa): già registrato, anche se nel frattempo la commessa è stata chiusa.
                var gia = await db.MovimentiMagazzino.AsNoTracking().FirstOrDefaultAsync(m => m.ChiaveClient == r.ChiaveClient, ct);
                if (gia is not null)
                {
                    if (gia.Tipo != tipo || gia.CommessaId != id || gia.ArticoloId != r.ArticoloId)
                        throw new MagazzinoException(Esiti.Conflitto("La chiave del dispositivo è già stata usata"));
                    negativa |= saldo.Giacenza < 0;
                    continue;
                }

                if (stato is StatoCommessa.Consegnata or StatoCommessa.Annullata)
                    throw new MagazzinoException(Esiti.Conflitto("La commessa è consegnata o annullata"));
                await registro.VerificaArticoloAsync(r.ArticoloId, $"righe[{i}].articoloId", ct);

                var m = new MovimentoMagazzino
                {
                    Tipo = tipo, Data = oggi, CommessaId = id, ChiaveClient = r.ChiaveClient,
                    Quantita = tipo == TipoMovimento.Prelievo ? -r.Quantita : r.Quantita,
                };
                if (tipo == TipoMovimento.Reso)
                {
                    if (r.Quantita > await registro.PrelevatoAsync(id, r.ArticoloId, ct))
                        throw new MagazzinoException(
                            Esiti.Campo($"righe[{i}].quantita", "Non puoi restituire più di quanto prelevato"));
                    m.CostoUnitario = await registro.CostoPrelieviAsync(id, r.ArticoloId, ct) ?? saldo.CostoMedio
                        ?? await db.Articoli.Where(a => a.Id == r.ArticoloId).Select(a => a.Costo).FirstAsync(ct);
                }
                await registro.RegistraAsync(saldo, m, ct);
                negativa |= tipo == TipoMovimento.Prelievo && saldo.Giacenza < 0;
            }
            return Results.Ok(new EsitoPrelievoDto(await MaterialiAsync(db, id, ct),
                negativa ? [AvvisoNegativa] : []));
        }, ct);
    }

    private static async Task<List<MaterialeDto>> MaterialiAsync(AllestimentiDbContext db, int commessaId, CancellationToken ct)
    {
        var previsto = await db.VociBudget
            .Where(v => v.CommessaId == commessaId && v.Tipo == TipoVoceBudget.Materiale && v.ArticoloId != null)
            .GroupBy(v => v.ArticoloId!.Value)
            .Select(x => new { x.Key, Quantita = x.Sum(v => v.Quantita) })
            .ToDictionaryAsync(x => x.Key, x => x.Quantita, ct);
        var prelevato = await db.MovimentiMagazzino.Where(m => m.CommessaId == commessaId)
            .GroupBy(m => m.ArticoloId)
            .Select(x => new { x.Key, Quantita = -x.Sum(m => m.Quantita) })
            .ToDictionaryAsync(x => x.Key, x => x.Quantita, ct);
        var ids = previsto.Keys.Union(prelevato.Keys)
            .Where(a => previsto.GetValueOrDefault(a) > 0 || prelevato.GetValueOrDefault(a) != 0).ToList();

        var articoli = await db.Articoli.AsNoTracking().Where(a => ids.Contains(a.Id)).OrderBy(a => a.Codice)
            .Select(a => new
            {
                a.Id, a.Codice, a.Descrizione, a.GestitoAMagazzino,
                Unita = db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).First(),
                Giacenza = db.SaldiMagazzino.Where(s => s.ArticoloId == a.Id).Select(s => (decimal?)s.Giacenza)
                    .FirstOrDefault(),
            }).ToListAsync(ct);
        return [.. articoli.Select(a => new MaterialeDto(a.Id, a.Codice, a.Descrizione, a.Unita,
            previsto.GetValueOrDefault(a.Id), prelevato.GetValueOrDefault(a.Id),
            a.GestitoAMagazzino ? a.Giacenza ?? 0 : null, a.GestitoAMagazzino, previsto.GetValueOrDefault(a.Id) <= 0))];
    }
}
