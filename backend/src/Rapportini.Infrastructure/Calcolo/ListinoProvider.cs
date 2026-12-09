using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Calcolo;
using Rapportini.Domain.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Infrastructure.Calcolo;

/// <summary>
/// Carica, una volta per richiesta, il listino dell'azienda corrente limitato agli Id usati dagli interventi da
/// calcolare. Le query passano dal filtro per azienda: i prezzi di un'altra azienda non entrano mai nel calcolo.
/// </summary>
public sealed class ListinoProvider(RapportiniDbContext db, IAziendaCorrente azienda)
{
    public async Task<ListinoCorrente> CaricaAsync(IReadOnlyCollection<InterventoDaCalcolare> interventi, CancellationToken ct)
    {
        var dipendenti = interventi.Select(i => i.DipendenteId).Distinct().ToList();
        var clienti = interventi.Select(i => i.ClienteId).Distinct().ToList();
        var indirizzi = interventi.Select(i => i.IndirizzoClienteId).Distinct().ToList();
        var mezzi = interventi.Where(i => i.MezzoId != null).Select(i => i.MezzoId!.Value).Distinct().ToList();
        var attivita = interventi.SelectMany(i => i.Attivita).Select(r => r.TipoAttivitaId).Distinct().ToList();
        var attrezzature = interventi.SelectMany(i => i.Attrezzature).Select(u => u.AttrezzaturaId).Distinct().ToList();

        var a = await db.Aziende.AsNoTracking().Where(x => x.Id == azienda.Id)
            .Select(x => new { x.CostoKmPredefinito, x.ContaAndataRitorno }).FirstAsync(ct);

        return new ListinoCorrente
        {
            CostiOrariDipendenti = await db.Dipendenti.AsNoTracking().Where(x => dipendenti.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.CostoOrario, ct),
            TariffeAttivita = await db.TipiAttivita.AsNoTracking().Where(x => attivita.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.TariffaOraria, ct),
            Attrezzature = await db.Attrezzature.AsNoTracking().Where(x => attrezzature.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => new PrezzoAttrezzatura(x.TipoCosto, x.Costo), ct),
            CostiKmMezzi = await db.Mezzi.AsNoTracking().Where(x => mezzi.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.CostoKm, ct),
            DistanzeIndirizzi = await db.IndirizziClienti.AsNoTracking().Where(x => indirizzi.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DistanzaKm, ct),
            AddebitaTrasfertaClienti = await db.Clienti.AsNoTracking().Where(x => clienti.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.AddebitaTrasferta, ct),
            CostoKmPredefinito = a.CostoKmPredefinito,
            ContaAndataRitorno = a.ContaAndataRitorno,
        };
    }
}
