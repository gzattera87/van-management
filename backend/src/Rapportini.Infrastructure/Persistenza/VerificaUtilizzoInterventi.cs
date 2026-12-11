using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;

namespace Rapportini.Infrastructure.Persistenza;

/// <summary>
/// Un'anagrafica è in uso se almeno un intervento, un lavoro pianificato (o una loro riga) o una voce della lista lavori
/// la referenzia, l'unità di misura se la usa un'attrezzatura: EXISTS sulle tabelle. I dipendenti non passano di qui:
/// non si cancellano mai, si disattivano.
/// </summary>
public sealed class VerificaUtilizzoInterventi(RapportiniDbContext db) : IVerificaUtilizzo
{
    public Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct) => tipo switch
    {
        TipoAnagrafica.TipoAttivita => AlmenoUnoAsync(db.RigheAttivita.AnyAsync(r => r.TipoAttivitaId == id, ct),
            () => db.LavoriPianificatiAttivita.AnyAsync(a => a.TipoAttivitaId == id, ct),
            () => db.LavoriDaFare.AnyAsync(v => v.TipoAttivitaId == id, ct)),
        TipoAnagrafica.Attrezzatura => db.UtilizziAttrezzature.AnyAsync(u => u.AttrezzaturaId == id, ct),
        TipoAnagrafica.Mezzo => db.Interventi.AnyAsync(i => i.MezzoId == id, ct),
        TipoAnagrafica.Cliente => AlmenoUnoAsync(db.Interventi.AnyAsync(i => i.ClienteId == id, ct),
            () => db.LavoriPianificati.AnyAsync(l => l.ClienteId == id, ct),
            () => db.LavoriDaFare.AnyAsync(v => v.ClienteId == id, ct)),
        TipoAnagrafica.IndirizzoCliente => AlmenoUnoAsync(db.Interventi.AnyAsync(i => i.IndirizzoClienteId == id, ct),
            () => db.LavoriPianificati.AnyAsync(l => l.IndirizzoClienteId == id, ct),
            () => db.LavoriDaFare.AnyAsync(v => v.IndirizzoClienteId == id, ct)),
        // Anche le attrezzature disattivate: la loro unità si disattiva, non si cancella.
        TipoAnagrafica.UnitaMisura => db.Attrezzature.AnyAsync(a => a.UnitaMisuraId == id, ct),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo)),
    };

    /// <summary>Ogni query parte solo se le precedenti non trovano nulla (il DbContext non ammette query parallele).</summary>
    private static async Task<bool> AlmenoUnoAsync(Task<bool> primo, params Func<Task<bool>>[] altri)
    {
        if (await primo) return true;
        foreach (var query in altri)
            if (await query()) return true;
        return false;
    }
}
