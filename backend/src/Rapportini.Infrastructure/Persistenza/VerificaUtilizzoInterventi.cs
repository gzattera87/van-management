using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;

namespace Rapportini.Infrastructure.Persistenza;

/// <summary>
/// Un'anagrafica è in uso se almeno un intervento (o una sua riga) la referenzia, l'unità di misura se la usa
/// un'attrezzatura: EXISTS sulle tabelle.
/// </summary>
public sealed class VerificaUtilizzoInterventi(RapportiniDbContext db) : IVerificaUtilizzo
{
    public Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct) => tipo switch
    {
        TipoAnagrafica.TipoAttivita => db.RigheAttivita.AnyAsync(r => r.TipoAttivitaId == id, ct),
        TipoAnagrafica.Attrezzatura => db.UtilizziAttrezzature.AnyAsync(u => u.AttrezzaturaId == id, ct),
        TipoAnagrafica.Mezzo => db.Interventi.AnyAsync(i => i.MezzoId == id, ct),
        TipoAnagrafica.Cliente => db.Interventi.AnyAsync(i => i.ClienteId == id, ct),
        TipoAnagrafica.IndirizzoCliente => db.Interventi.AnyAsync(i => i.IndirizzoClienteId == id, ct),
        // Anche le attrezzature disattivate: la loro unità si disattiva, non si cancella.
        TipoAnagrafica.UnitaMisura => db.Attrezzature.AnyAsync(a => a.UnitaMisuraId == id, ct),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo)),
    };
}
