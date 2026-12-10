using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;

namespace Rapportini.Infrastructure.Persistenza;

/// <summary>
/// Un'anagrafica è in uso se almeno un intervento o un lavoro pianificato (o una loro riga) la referenzia, l'unità di misura se la usa
/// un'attrezzatura: EXISTS sulle tabelle.
/// </summary>
public sealed class VerificaUtilizzoInterventi(RapportiniDbContext db) : IVerificaUtilizzo
{
    public Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct) => tipo switch
    {
        TipoAnagrafica.TipoAttivita => AlmenoUnoAsync(db.RigheAttivita.AnyAsync(r => r.TipoAttivitaId == id, ct),
            () => db.LavoriPianificatiAttivita.AnyAsync(a => a.TipoAttivitaId == id, ct)),
        TipoAnagrafica.Attrezzatura => db.UtilizziAttrezzature.AnyAsync(u => u.AttrezzaturaId == id, ct),
        TipoAnagrafica.Mezzo => db.Interventi.AnyAsync(i => i.MezzoId == id, ct),
        TipoAnagrafica.Cliente => AlmenoUnoAsync(db.Interventi.AnyAsync(i => i.ClienteId == id, ct),
            () => db.LavoriPianificati.AnyAsync(l => l.ClienteId == id, ct)),
        TipoAnagrafica.IndirizzoCliente => AlmenoUnoAsync(db.Interventi.AnyAsync(i => i.IndirizzoClienteId == id, ct),
            () => db.LavoriPianificati.AnyAsync(l => l.IndirizzoClienteId == id, ct)),
        // Anche le attrezzature disattivate: la loro unità si disattiva, non si cancella.
        TipoAnagrafica.UnitaMisura => db.Attrezzature.AnyAsync(a => a.UnitaMisuraId == id, ct),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo)),
    };

    /// <summary>La seconda query parte solo se la prima non trova nulla (il DbContext non ammette query parallele).</summary>
    private static async Task<bool> AlmenoUnoAsync(Task<bool> primo, Func<Task<bool>> secondo) => await primo || await secondo();
}
