using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>
/// Unità di misura, aliquote IVA, lavorazioni, modelli di fascicolo, condizioni e modalità di pagamento iniziali di ogni nuova azienda. Idempotente: non tocca un catalogo già
/// popolato.
/// </summary>
public sealed class DatiInizialiAzienda(AllestimentiDbContext db) : IDatiInizialiAzienda
{
    /// <summary>In ordine di visualizzazione; quella delle ore è l'unità di sistema.</summary>
    public static readonly (string Sigla, string Descrizione, short Decimali)[] Unita =
    [
        (UnitaMisura.SiglaOre, "ore", 2), ("pz", "pezzo", 0), ("m", "metro", 2), ("m²", "metro quadrato", 2),
        ("m³", "metro cubo", 3), ("kg", "chilogrammo", 3), ("l", "litro", 2), ("conf", "confezione", 0),
        ("rotolo", "rotolo", 0),
    ];

    /// <summary>La prima è la predefinita. Quelle senza imposta le aggiunge l'azienda con il commercialista.</summary>
    public static readonly decimal[] Aliquote = [22m, 10m, 4m];

    /// <summary>Con tariffa e costo a 0, da completare.</summary>
    public static readonly string[] Lavorazioni =
    [
        "Progettazione", "Falegnameria", "Impianto elettrico", "Impianto idrico", "Impianto gas", "Montaggio",
        "Manutenzione",
    ];

    public static IEnumerable<UnitaMisura> Nuove(int aziendaId) => Unita.Select((u, i) => new UnitaMisura
    {
        AziendaId = aziendaId, Sigla = u.Sigla, Descrizione = u.Descrizione, Decimali = u.Decimali, Ordine = (short)i,
        Sistema = u.Sigla == UnitaMisura.SiglaOre,
    });

    public static List<AliquotaIva> NuoveAliquote(int aziendaId) => [.. Aliquote.Select((p, i) => new AliquotaIva
    {
        AziendaId = aziendaId, Codice = $"{p:0}", Descrizione = $"IVA {p:0}%", Percentuale = p, Predefinita = i == 0,
    })];

    public static IEnumerable<TipoLavorazione> NuoveLavorazioni(int aziendaId, int aliquotaId) =>
        Lavorazioni.Select((nome, i) => new TipoLavorazione
        {
            AziendaId = aziendaId, Nome = nome, AliquotaIvaId = aliquotaId, Ordine = (short)i,
        });

    /// <summary>Bozze da confermare: nessuna ha <see cref="ModelloFascicolo.ConfermatoIl"/>.</summary>
    public static List<ModelloFascicolo> NuoviModelliFascicolo(int aziendaId) =>
        [.. ModelliInizialiFascicolo.Tutti.Select(m => new ModelloFascicolo
        {
            AziendaId = aziendaId, Nome = m.Nome, Descrizione = m.Descrizione,
            Voci = [.. m.Voci.Select((v, i) => new VoceModello
            {
                Titolo = v.Titolo, Descrizione = v.Descrizione, Obbligatoria = v.Obbligatoria, Ordine = (short)i,
            })],
        })];

    public static List<CondizionePagamento> NuoveCondizioni(int aziendaId) =>
        [.. PagamentiIniziali.Condizioni.Select(c => new CondizionePagamento
        {
            AziendaId = aziendaId, Nome = c.Nome, Predefinita = c.Nome == PagamentiIniziali.CondizionePredefinita,
            Rate = [.. c.Rate.Select((r, i) => new RataCondizione
            {
                Percentuale = r.Percentuale, Giorni = r.Giorni, FineMese = r.FineMese, GiorniDopo = r.GiorniDopo,
                Ordine = (short)i,
            })],
        })];

    public static List<ModalitaPagamento> NuoveModalita(int aziendaId) =>
        [.. PagamentiIniziali.Modalita.Select((m, i) => new ModalitaPagamento
        {
            AziendaId = aziendaId, Nome = m.Nome, Codice = m.Codice, Predefinita = i == 0,
        })];

    public async Task CreaAsync(int aziendaId, CancellationToken ct)
    {
        if (!await db.CondizioniPagamento.IgnoreQueryFilters().AnyAsync(x => x.AziendaId == aziendaId, ct))
        {
            db.CondizioniPagamento.AddRange(NuoveCondizioni(aziendaId));
            await db.SaveChangesAsync(ct);
        }

        if (!await db.ModalitaPagamento.IgnoreQueryFilters().AnyAsync(x => x.AziendaId == aziendaId, ct))
        {
            db.ModalitaPagamento.AddRange(NuoveModalita(aziendaId));
            await db.SaveChangesAsync(ct);
        }

        if (!await db.ModelliFascicolo.IgnoreQueryFilters().AnyAsync(x => x.AziendaId == aziendaId, ct))
        {
            db.ModelliFascicolo.AddRange(NuoviModelliFascicolo(aziendaId));
            await db.SaveChangesAsync(ct);
        }

        if (!await db.UnitaMisura.IgnoreQueryFilters().AnyAsync(x => x.AziendaId == aziendaId, ct))
        {
            db.UnitaMisura.AddRange(Nuove(aziendaId));
            await db.SaveChangesAsync(ct);
        }

        if (await db.AliquoteIva.IgnoreQueryFilters().AnyAsync(x => x.AziendaId == aziendaId, ct)) return;
        var aliquote = NuoveAliquote(aziendaId);
        db.AliquoteIva.AddRange(aliquote);
        await db.SaveChangesAsync(ct);
        db.TipiLavorazione.AddRange(NuoveLavorazioni(aziendaId, aliquote[0].Id));
        await db.SaveChangesAsync(ct);
    }
}
