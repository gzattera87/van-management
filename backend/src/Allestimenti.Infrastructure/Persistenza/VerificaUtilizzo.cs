using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;

namespace Allestimenti.Infrastructure.Persistenza;

/// <summary>I veicoli non sono ancora usati da documenti: lo faranno le change successive.</summary>
public sealed class VerificaUtilizzo(AllestimentiDbContext db) : IVerificaUtilizzo
{
    public async Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct) => tipo switch
    {
        TipoAnagrafica.UnitaMisura => await db.Articoli.AnyAsync(x => x.UnitaMisuraId == id, ct),
        TipoAnagrafica.CategoriaArticolo => await db.Articoli.AnyAsync(x => x.CategoriaId == id, ct)
            || await db.CategorieArticolo.AnyAsync(x => x.CategoriaPadreId == id, ct),
        TipoAnagrafica.AliquotaIva => await db.Articoli.AnyAsync(x => x.AliquotaIvaId == id, ct)
            || await db.TipiLavorazione.AnyAsync(x => x.AliquotaIvaId == id, ct),
        TipoAnagrafica.Soggetto => await db.Veicoli.AnyAsync(x => x.ProprietarioId == id, ct)
            || await db.ProprietaVeicoli.AnyAsync(x => x.SoggettoId == id, ct),
        TipoAnagrafica.Articolo => await db.DistinteBase
            .AnyAsync(d => d.ArticoloId == id || d.Righe.Any(r => r.ArticoloId == id), ct),
        TipoAnagrafica.TipoLavorazione => await db.DistinteBase
            .AnyAsync(d => d.Fasi.Any(f => f.TipoLavorazioneId == id), ct),
        _ => false,
    };
}
