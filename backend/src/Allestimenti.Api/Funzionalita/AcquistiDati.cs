using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Quantità ricevute, merce in arrivo e fabbisogno: calcolati dagli ordini e dagli arrivi, mai salvati.</summary>
internal static class AcquistiDati
{
    /// <summary>Ricevuto per riga d'ordine: gli arrivi annullati non contano.</summary>
    public static async Task<Dictionary<int, decimal>> RicevutoAsync(this AllestimentiDbContext db, List<int> ordini,
        CancellationToken ct)
        => await db.ArriviMerce.Where(a => !a.Annullato && ordini.Contains(a.OrdineId)).SelectMany(a => a.Righe)
            .GroupBy(r => r.RigaOrdineId)
            .Select(g => new { g.Key, Quantita = g.Sum(r => r.Quantita) })
            .ToDictionaryAsync(x => x.Key, x => x.Quantita, ct);

    /// <summary>Ordinato e non ancora ricevuto sugli ordini inviati, con la prima consegna prevista.</summary>
    public static async Task<Dictionary<int, (decimal Quantita, DateOnly? Consegna)>> InArrivoAsync(
        this AllestimentiDbContext db, List<int> articoli, CancellationToken ct)
    {
        var righe = await db.OrdiniFornitore.Where(o => o.Stato == StatoOrdine.Inviato)
            .SelectMany(o => o.Righe, (o, r) => new { r.Id, r.OrdineId, r.ArticoloId, r.Quantita, o.ConsegnaPrevista })
            .Where(x => x.ArticoloId != null && articoli.Contains(x.ArticoloId.Value))
            .ToListAsync(ct);
        var ricevuto = await db.RicevutoAsync([.. righe.Select(r => r.OrdineId).Distinct()], ct);
        return righe.Select(r => (Articolo: r.ArticoloId!.Value, r.ConsegnaPrevista,
                Residuo: Math.Max(0, r.Quantita - ricevuto.GetValueOrDefault(r.Id))))
            .Where(x => x.Residuo > 0)
            .GroupBy(x => x.Articolo)
            .ToDictionary(g => g.Key, g => (g.Sum(x => x.Residuo), g.Min(x => x.ConsegnaPrevista)));
    }

    /// <summary>Gli articoli a magazzino da ordinare, per fornitore preferito e data di bisogno (design D2).</summary>
    public static async Task<List<FabbisognoFornitoreDto>> FabbisognoAsync(this AllestimentiDbContext db,
        CancellationToken ct)
    {
        // I disattivati solo se una commessa li aspetta ancora: la loro scorta minima non si ripristina.
        var articoli = await db.Articoli.AsNoTracking().Where(a => a.GestitoAMagazzino)
            .Select(a => new
            {
                a.Id, a.Codice, a.Descrizione, a.ScortaMinima, a.Attivo,
                Unita = db.UnitaMisura.Where(u => u.Id == a.UnitaMisuraId).Select(u => u.Sigla).First(),
            }).ToListAsync(ct);
        var ids = articoli.Select(a => a.Id).ToList();
        var impegni = (await MagazzinoEndpoints.ImpegniAsync(db, ids, ct))
            .Where(x => x.Previsto > x.Prelevato).ToLookup(x => x.ArticoloId);
        var saldi = await db.SaldiMagazzino.AsNoTracking().Where(s => ids.Contains(s.ArticoloId))
            .ToDictionaryAsync(s => s.ArticoloId, s => s.Giacenza, ct);
        var inArrivo = await db.InArrivoAsync(ids, ct);

        var daOrdinare = articoli.Select(a =>
            {
                var impegnato = impegni[a.Id].Sum(i => i.Previsto - i.Prelevato);
                var giacenza = saldi.GetValueOrDefault(a.Id);
                var arrivo = inArrivo.GetValueOrDefault(a.Id).Quantita;
                return (Articolo: a, Impegnato: impegnato, Giacenza: giacenza, InArrivo: arrivo,
                    Quantita: CalcolatoreAcquisti.DaOrdinare(impegnato, a.Attivo ? a.ScortaMinima : null, giacenza, arrivo));
            })
            .Where(x => x.Quantita > 0).ToList();

        var scelti = daOrdinare.Select(x => x.Articolo.Id).ToList();
        var preferiti = await (from f in db.ArticoliFornitori.AsNoTracking()
                               join s in db.Soggetti on f.SoggettoId equals s.Id
                               where f.Preferito && s.Attivo && s.Fornitore && scelti.Contains(f.ArticoloId)
                               select new { f.ArticoloId, f.SoggettoId, s.NomeCompleto, f.CodiceFornitore, f.Prezzo, f.GiorniConsegna })
            .ToDictionaryAsync(x => x.ArticoloId, ct);
        var commesse = scelti.SelectMany(a => impegni[a].Select(i => i.CommessaId)).Distinct().ToList();
        var arrivi = await db.Commesse.AsNoTracking().Where(c => commesse.Contains(c.Id) && c.ArrivoPrevisto != null)
            .ToDictionaryAsync(c => c.Id, c => c.ArrivoPrevisto!.Value, ct);

        var righe = daOrdinare.Select(x =>
        {
            var f = preferiti.GetValueOrDefault(x.Articolo.Id);
            var primo = impegni[x.Articolo.Id].Where(i => arrivi.ContainsKey(i.CommessaId))
                .Select(i => (DateOnly?)arrivi[i.CommessaId]).Min();
            return (FornitoreId: f?.SoggettoId, Fornitore: f?.NomeCompleto, Riga: new FabbisognoRigaDto(x.Articolo.Id,
                x.Articolo.Codice, x.Articolo.Descrizione, x.Articolo.Unita, x.Impegnato, x.Articolo.ScortaMinima,
                x.Giacenza, x.InArrivo, x.Quantita, f?.CodiceFornitore, f?.Prezzo,
                primo?.AddDays(-(f?.GiorniConsegna ?? 0))));
        });

        // Prima i fornitori con il bisogno più vicino; gli articoli senza fornitore stanno in fondo.
        return [.. righe.GroupBy(x => (x.FornitoreId, x.Fornitore))
            .Select(g => new FabbisognoFornitoreDto(g.Key.FornitoreId, g.Key.Fornitore,
                [.. g.Select(x => x.Riga).OrderBy(r => r.DataBisogno ?? DateOnly.MaxValue).ThenBy(r => r.Codice)]))
            .OrderBy(g => g.FornitoreId is null)
            .ThenBy(g => g.Righe.Min(r => r.DataBisogno) ?? DateOnly.MaxValue)
            .ThenBy(g => g.Fornitore)];
    }
}
