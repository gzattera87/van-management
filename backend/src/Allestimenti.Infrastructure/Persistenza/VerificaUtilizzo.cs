using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Infrastructure.Persistenza;

public sealed class VerificaUtilizzo(AllestimentiDbContext db) : IVerificaUtilizzo
{
    // Le righe dei preventivi non hanno l'azienda: la si eredita passando dal preventivo.
    private IQueryable<RigaPreventivo> RighePreventivo
        => db.Preventivi.SelectMany(p => p.Sezioni).SelectMany(s => s.Righe);

    public async Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct) => tipo switch
    {
        TipoAnagrafica.UnitaMisura => await db.Articoli.AnyAsync(x => x.UnitaMisuraId == id, ct),
        TipoAnagrafica.CategoriaArticolo => await db.Articoli.AnyAsync(x => x.CategoriaId == id, ct)
            || await db.CategorieArticolo.AnyAsync(x => x.CategoriaPadreId == id, ct),
        TipoAnagrafica.AliquotaIva => await db.Articoli.AnyAsync(x => x.AliquotaIvaId == id, ct)
            || await db.TipiLavorazione.AnyAsync(x => x.AliquotaIvaId == id, ct)
            || await RighePreventivo.AnyAsync(r => r.AliquotaIvaId == id, ct),
        TipoAnagrafica.CondizionePagamento => await db.Soggetti
                .AnyAsync(x => x.CondizioneVenditaId == id || x.CondizioneAcquistoId == id, ct)
            || await db.Preventivi.AnyAsync(x => x.CondizionePagamentoId == id, ct)
            || await db.Fatture.AnyAsync(x => x.CondizionePagamentoId == id, ct),
        TipoAnagrafica.ModalitaPagamento => await db.Soggetti
                .AnyAsync(x => x.ModalitaVenditaId == id || x.ModalitaAcquistoId == id, ct)
            || await db.Preventivi.AnyAsync(x => x.ModalitaPagamentoId == id, ct)
            || await db.Fatture.AnyAsync(x => x.ModalitaPagamentoId == id, ct),
        TipoAnagrafica.Soggetto => await db.Veicoli.AnyAsync(x => x.ProprietarioId == id, ct)
            || await db.ProprietaVeicoli.AnyAsync(x => x.SoggettoId == id, ct)
            || await db.Preventivi.AnyAsync(x => x.SoggettoId == id, ct)
            || await db.Commesse.AnyAsync(x => x.SoggettoId == id, ct)
            || await db.CostiCommessa.AnyAsync(x => x.FornitoreId == id, ct)
            || await db.Dipendenti.AnyAsync(x => x.SoggettoId == id, ct)
            || await db.OrdiniFornitore.AnyAsync(x => x.FornitoreId == id, ct)
            || await db.FattureFornitore.AnyAsync(x => x.FornitoreId == id, ct)
            || await db.Scadenze.AnyAsync(x => x.SoggettoId == id, ct),
        TipoAnagrafica.Veicolo => await db.Preventivi.AnyAsync(x => x.VeicoloId == id, ct)
            || await db.Commesse.AnyAsync(x => x.VeicoloId == id, ct),
        TipoAnagrafica.Articolo => await db.DistinteBase
                .AnyAsync(d => d.ArticoloId == id || d.Righe.Any(r => r.ArticoloId == id), ct)
            || await RighePreventivo.AnyAsync(r => r.ArticoloId == id, ct)
            || await db.VociBudget.AnyAsync(v => v.ArticoloId == id, ct)
            || await db.MovimentiMagazzino.AnyAsync(m => m.ArticoloId == id, ct)
            || await db.OrdiniFornitore.AnyAsync(o => o.Righe.Any(r => r.ArticoloId == id), ct)
            || await db.RigheFattura.AnyAsync(r => r.ArticoloId == id, ct),
        TipoAnagrafica.ListinoVendita => await db.Soggetti.AnyAsync(x => x.ListinoId == id, ct)
            || await db.Preventivi.AnyAsync(x => x.ListinoId == id, ct)
            || await db.Commesse.AnyAsync(x => x.ListinoId == id, ct)
            || await db.Fatture.AnyAsync(x => x.ListinoId == id, ct),
        TipoAnagrafica.TipoLavorazione => await db.DistinteBase
                .AnyAsync(d => d.Fasi.Any(f => f.TipoLavorazioneId == id), ct)
            || await RighePreventivo.AnyAsync(r => r.TipoLavorazioneId == id, ct)
            || await db.VociBudget.AnyAsync(v => v.TipoLavorazioneId == id, ct)
            || await db.FasiCommessa.AnyAsync(f => f.TipoLavorazioneId == id, ct)
            || await db.RegistrazioniOre.AnyAsync(r => r.TipoLavorazioneId == id, ct),
        _ => false,
    };
}
