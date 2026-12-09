using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;

namespace Rapportini.Infrastructure.Persistenza;

/// <summary>Un'anagrafica è in uso se almeno un intervento (o una sua riga) la referenzia: EXISTS sulle tabelle.</summary>
public sealed class VerificaUtilizzoInterventi(RapportiniDbContext db) : IVerificaUtilizzo
{
    public Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct) => tipo switch
    {
        TipoAnagrafica.TipoAttivita => db.RigheAttivita.AnyAsync(r => r.TipoAttivitaId == id, ct),
        TipoAnagrafica.Attrezzatura => db.UtilizziAttrezzature.AnyAsync(u => u.AttrezzaturaId == id, ct),
        TipoAnagrafica.Mezzo => db.Interventi.AnyAsync(i => i.MezzoId == id, ct),
        TipoAnagrafica.Cliente => db.Interventi.AnyAsync(i => i.ClienteId == id, ct),
        TipoAnagrafica.IndirizzoCliente => db.Interventi.AnyAsync(i => i.IndirizzoClienteId == id, ct),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo)),
    };
}
