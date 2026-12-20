using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Unità di misura iniziali di ogni nuova azienda. Idempotente: non tocca un catalogo già popolato.</summary>
public sealed class DatiInizialiAzienda(AllestimentiDbContext db) : IDatiInizialiAzienda
{
    /// <summary>In ordine di visualizzazione; quella delle ore è l'unità di sistema.</summary>
    public static readonly (string Sigla, string Descrizione, short Decimali)[] Unita =
    [
        (UnitaMisura.SiglaOre, "ore", 2), ("pz", "pezzo", 0), ("m", "metro", 2), ("m²", "metro quadrato", 2),
        ("m³", "metro cubo", 3), ("kg", "chilogrammo", 3), ("l", "litro", 2), ("conf", "confezione", 0),
        ("rotolo", "rotolo", 0),
    ];

    public static IEnumerable<UnitaMisura> Nuove(int aziendaId) => Unita.Select((u, i) => new UnitaMisura
    {
        AziendaId = aziendaId, Sigla = u.Sigla, Descrizione = u.Descrizione, Decimali = u.Decimali, Ordine = (short)i,
        Sistema = u.Sigla == UnitaMisura.SiglaOre,
    });

    public async Task CreaAsync(int aziendaId, CancellationToken ct)
    {
        if (await db.UnitaMisura.IgnoreQueryFilters().AnyAsync(x => x.AziendaId == aziendaId, ct)) return;
        db.UnitaMisura.AddRange(Nuove(aziendaId));
        await db.SaveChangesAsync(ct);
    }
}
