using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Peso stimato dell'allestimento e portata residua di commesse e preventivi.</summary>
public static class PesoEndpoints
{
    /// <summary>Una riga di materiale: <see cref="ArticoloId"/> null per quelle senza articolo.</summary>
    private record Materiale(int? ArticoloId, string Descrizione, decimal Quantita);

    public static void MapPesoCommessa(this RouteGroupBuilder g)
        => g.MapGet("/{id:int}/peso", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
        {
            if (await db.Commesse.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) is not { } c)
                return Results.NotFound();
            var completata = c.Stato is StatoCommessa.Completata or StatoCommessa.Consegnata;
            return Results.Ok(await CalcolaAsync(db, await PrevistoAsync(db, id, ct), id, completata, c.VeicoloId, ct));
        });

    /// <summary>Per una variante non ancora accettata si somma a quanto è già in commessa.</summary>
    public static void MapPesoPreventivo(this RouteGroupBuilder g)
        => g.MapGet("/{id:int}/peso", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
        {
            if (await db.Preventivi.AsNoTracking().Include(p => p.Sezioni).ThenInclude(s => s.Righe).AsSplitQuery()
                    .FirstOrDefaultAsync(p => p.Id == id, ct) is not { } p)
                return Results.NotFound();

            var materiali = new List<Materiale>();
            var veicoloId = p.VeicoloId;
            int? commessaId = p.CommessaId;
            if (commessaId is { } cid)
            {
                materiali.AddRange(await PrevistoAsync(db, cid, ct));
                veicoloId = await db.Commesse.Where(c => c.Id == cid).Select(c => c.VeicoloId).FirstOrDefaultAsync(ct);
            }
            // Una variante accettata è già nel budget della commessa.
            if (commessaId is null || p.Stato != StatoPreventivo.Accettato)
                materiali.AddRange((await CommesseEndpoints.EsplosioneAsync(db, p, ct)).Voci
                    .Where(v => v.Tipo == TipoVoceBudget.Materiale)
                    .Select(v => new Materiale(v.ArticoloId, v.Descrizione, v.Quantita)));
            return Results.Ok(await CalcolaAsync(db, materiali, commessaId, false, veicoloId, ct));
        });

    private static Task<List<Materiale>> PrevistoAsync(AllestimentiDbContext db, int commessaId, CancellationToken ct)
        // La commessa è già verificata dal filtro per azienda: le voci sono figlie.
        => db.VociBudget.AsNoTracking().Where(v => v.CommessaId == commessaId && v.Tipo == TipoVoceBudget.Materiale)
            .OrderBy(v => v.Id).Select(v => new Materiale(v.ArticoloId, v.Descrizione, v.Quantita)).ToListAsync(ct);

    private static async Task<PesoDto> CalcolaAsync(AllestimentiDbContext db, List<Materiale> materiali, int? commessaId,
        bool completata, int? veicoloId, CancellationToken ct)
    {
        var previsto = materiali.Where(m => m.ArticoloId is not null).GroupBy(m => m.ArticoloId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(m => m.Quantita));
        var prelevato = commessaId is null ? []
            : await db.MovimentiMagazzino.Where(m => m.CommessaId == commessaId).GroupBy(m => m.ArticoloId)
                .Select(g => new { g.Key, Quantita = -g.Sum(m => m.Quantita) })
                .ToDictionaryAsync(g => g.Key, g => g.Quantita, ct);
        var ids = previsto.Keys.Union(prelevato.Keys).ToList();
        var articoli = await db.Articoli.AsNoTracking().Where(a => ids.Contains(a.Id)).OrderBy(a => a.Codice)
            .ToListAsync(ct);

        var componenti = articoli.Select(a => new ComponentePeso(a.Descrizione, previsto.GetValueOrDefault(a.Id),
                prelevato.GetValueOrDefault(a.Id), a.GestitoAMagazzino, a.PesoKg))
            .Concat(materiali.Where(m => m.ArticoloId is null)
                .Select(m => new ComponentePeso(m.Descrizione, m.Quantita, 0, false, null)));

        var veicolo = veicoloId is { } vid ? await db.Veicoli.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vid, ct) : null;
        var corretta = commessaId is null ? null
            : await db.Fascicoli.Where(f => f.CommessaId == commessaId).Select(f => f.RiservaKg).FirstOrDefaultAsync(ct);
        var r = CalcolatorePeso.Calcola(componenti, completata, new MasseVeicolo(veicolo?.MassaMassimaKg,
            veicolo?.MassaInOrdineDiMarciaKg, veicolo?.PostiOmologati, veicolo?.LunghezzaMm), corretta);
        return new PesoDto(r.PesoKg, r.RiservaPropostaKg, r.RiservaKg, corretta is not null, r.PortataResiduaKg,
            r.SenzaPeso.Count > 0, [.. r.SenzaPeso],
            veicolo is null ? ["veicolo"] : [.. r.DatiMancanti], veicolo?.Id);
    }
}
