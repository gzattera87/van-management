using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Da dove viene il ricavo del consuntivo.</summary>
public enum OrigineRicavo { Preventivo, Fatturato, DaFatturare }

/// <param name="Fatturato">Imponibile fatturato (bozze comprese), al netto delle note di credito emesse.</param>
/// <param name="Residuo">Imponibile ancora da fatturare.</param>
/// <param name="MinutiACorpo">Minuti compresi nel compenso a corpo di un collaboratore.</param>
public record DatiCommessa(DatiConsuntivo Dati, OrigineRicavo Origine, decimal Fatturato, decimal Residuo,
    List<string> MancanzeRicavo, int Minuti, bool HaPrelievi, int MinutiACorpo);

/// <summary>
/// La regola del compenso a corpo: se su una commessa c'è un costo intestato a un collaboratore, tutte le sue ore lì sono
/// già pagate da quel costo. Si applica in lettura, quindi non conta l'ordine in cui si inseriscono ore e accordo.
/// </summary>
public sealed class OreACorpo
{
    private readonly HashSet<(int CommessaId, int DipendenteId)> _accordi;

    private OreACorpo(IEnumerable<(int, int)> accordi) => _accordi = [.. accordi];

    public static OreACorpo Da(IEnumerable<CostoCommessa> costi)
        => new(costi.Where(c => c.CollaboratoreId is not null).Select(c => (c.CommessaId, c.CollaboratoreId!.Value)));

    /// <summary>Gli accordi di tutte le commesse dell'azienda corrente.</summary>
    public static async Task<OreACorpo> CaricaAsync(AllestimentiDbContext db, CancellationToken ct)
        => Da(await db.CostiCommessa.AsNoTracking().Where(c => c.CollaboratoreId != null).ToListAsync(ct));

    public bool Comprende(int? commessaId, int dipendenteId)
        => commessaId is { } id && _accordi.Contains((id, dipendenteId));

    public bool Comprende(RegistrazioneOre r) => Comprende(r.CommessaId, r.DipendenteId);
}

/// <summary>Ciò che serve a proporre la fattura di un Intervento senza preventivo (design D4).</summary>
public record DaFatturare(IReadOnlyList<(int ArticoloId, decimal Quantita)> Materiali,
    IReadOnlyList<(int? TipoLavorazioneId, int Minuti)> Manodopera, IReadOnlyList<CostoCommessa> Esterni);

public record ProposteFattura(List<RigaFattura> Righe, int MinutiSenzaTariffa, int RigheSenzaAliquota);

/// <summary>Legge insieme i dati di più commesse: serve sia alla scheda sia al cruscotto.</summary>
public sealed class CaricatoreConsuntivo(AllestimentiDbContext db)
{
    public const string RigaSenzaLavorazione = "Manodopera senza lavorazione: indica il prezzo";

    private Dictionary<int, Articolo> _articoli = [];
    private Dictionary<int, TipoLavorazione> _lavorazioni = [];
    private Dictionary<int, AliquotaIva> _aliquote = [];
    private Dictionary<int, string> _unita = [];
    private Dictionary<(int ListinoId, int ArticoloId), decimal> _prezzi = [];

    public IReadOnlyDictionary<int, TipoLavorazione> Lavorazioni => _lavorazioni;

    /// <summary>Fatturato netto per commessa: fatture e acconti (anche in bozza) meno le note di credito emesse.</summary>
    public async Task<Dictionary<int, decimal>> FatturatoAsync(IReadOnlyCollection<int> ids, CancellationToken ct)
        => await db.Fatture.AsNoTracking()
            .Where(f => f.CommessaId != null && ids.Contains(f.CommessaId.Value)
                && (f.Tipo != TipoFattura.NotaCredito || f.Numero != null))
            .GroupBy(f => f.CommessaId!.Value)
            .Select(g => new { g.Key, Imponibile = g.Sum(f => f.Tipo == TipoFattura.NotaCredito ? -f.Imponibile : f.Imponibile) })
            .ToDictionaryAsync(x => x.Key, x => x.Imponibile, ct);

    /// <param name="reale">Costo orario della persona (solo Amministratore); altrimenti costo standard della lavorazione.</param>
    public async Task<Dictionary<int, DatiCommessa>> CaricaAsync(IReadOnlyList<Commessa> commesse, bool reale,
        CancellationToken ct)
    {
        var ids = commesse.Select(c => c.Id).ToList();
        var voci = (await db.VociBudget.AsNoTracking().Where(v => ids.Contains(v.CommessaId)).OrderBy(v => v.Id)
            .ToListAsync(ct)).ToLookup(v => v.CommessaId);
        var ore = await db.RegistrazioniOre.AsNoTracking().Where(r => r.CommessaId != null && ids.Contains(r.CommessaId.Value))
            .ToListAsync(ct);
        var movimenti = await db.MovimentiMagazzino.AsNoTracking()
            .Where(m => m.CommessaId != null && ids.Contains(m.CommessaId.Value)).ToListAsync(ct);
        var esterni = await db.CostiCommessa.AsNoTracking().Where(c => ids.Contains(c.CommessaId))
            .OrderBy(c => c.Data).ThenBy(c => c.Id).ToListAsync(ct);
        var fatturato = await FatturatoAsync(ids, ct);

        var articoliIds = movimenti.Select(m => m.ArticoloId)
            .Concat(voci.SelectMany(g => g).Select(v => v.ArticoloId).OfType<int>()).Distinct().ToList();
        _articoli = await db.Articoli.AsNoTracking().Where(a => articoliIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        _prezzi = await PrezziVendita.DaListiniAsync(db,
            [.. commesse.Select(c => c.ListinoId).OfType<int>().Distinct()], articoliIds, ct);
        _lavorazioni = await db.TipiLavorazione.AsNoTracking().ToDictionaryAsync(t => t.Id, ct);
        _aliquote = await db.AliquoteIva.AsNoTracking().ToDictionaryAsync(a => a.Id, ct);
        _unita = await db.UnitaMisura.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Sigla, ct);
        var aCorpo = OreACorpo.Da(esterni);
        var costoPersona = reale ? await CostiRealiAsync(ore, ct) : CostoStandard;
        decimal? CostoOrario(RegistrazioneOre r) => aCorpo.Comprende(r) ? 0 : costoPersona(r);

        var orePer = ore.ToLookup(r => r.CommessaId!.Value);
        var movimentiPer = movimenti.ToLookup(m => m.CommessaId!.Value);
        var esterniPer = esterni.ToLookup(c => c.CommessaId);

        return commesse.ToDictionary(c => c.Id, c =>
        {
            var netto = fatturato.GetValueOrDefault(c.Id);
            var mancanze = new List<string>();
            decimal ricavo, residuo;
            OrigineRicavo origine;
            if (c.PreventivoId is not null)
            {
                (ricavo, origine) = (c.RicavoPrevisto, OrigineRicavo.Preventivo);
                residuo = Math.Max(0, c.RicavoPrevisto - netto);
            }
            else if (netto > 0)
            {
                (ricavo, origine, residuo) = (netto, OrigineRicavo.Fatturato, 0);
            }
            else
            {
                var proposta = Proposta(Cose(orePer[c.Id], movimentiPer[c.Id], [.. esterniPer[c.Id]]), 0, c.ListinoId);
                ricavo = residuo = proposta.Righe.Sum(r => r.Importo);
                origine = OrigineRicavo.DaFatturare;
                if (proposta.MinutiSenzaTariffa > 0)
                    mancanze.Add($"Nel ricavo manca la tariffa di {CalcolatoreConsuntivo.Durata(proposta.MinutiSenzaTariffa)} di ore senza lavorazione");
            }
            if (c.Stato == StatoCommessa.Annullata) residuo = 0;

            var dati = new DatiConsuntivo(ricavo,
                [
                    .. voci[c.Id].Select(v => new VoceConsuntivo(v.Tipo, v.ArticoloId, v.TipoLavorazioneId, v.Descrizione,
                        v.Quantita, v.Minuti, v.Costo,
                        v.ArticoloId is not { } a || (_articoli.GetValueOrDefault(a)?.GestitoAMagazzino ?? false))),
                ],
                [.. orePer[c.Id].Select(r => new OraConsuntivo(r.Minuti, CostoOrario(r), r.TipoLavorazioneId))],
                [
                    .. movimentiPer[c.Id].Select(m => new MovimentoConsuntivo(m.Id, m.ArticoloId,
                        _articoli[m.ArticoloId].Descrizione, m.Quantita, m.Valore, m.StornoDiId)),
                ],
                [.. esterniPer[c.Id].Select(x => x.Importo)]);
            return new DatiCommessa(dati, origine, netto, residuo, mancanze, orePer[c.Id].Sum(r => r.Minuti),
                movimentiPer[c.Id].Sum(m => m.Quantita) != 0, orePer[c.Id].Where(aCorpo.Comprende).Sum(r => r.Minuti));
        });
    }

    private decimal? CostoStandard(RegistrazioneOre r)
        => r.TipoLavorazioneId is { } t ? _lavorazioni.GetValueOrDefault(t)?.CostoOrarioStandard : null;

    /// <summary>Il costo applicato se il mese è chiuso, altrimenti quello in vigore quel giorno.</summary>
    public async Task<Func<RegistrazioneOre, decimal?>> CostiRealiAsync(IReadOnlyCollection<RegistrazioneOre> ore,
        CancellationToken ct)
    {
        var dipendenti = ore.Select(r => r.DipendenteId).Distinct().ToList();
        var costi = (await db.CostiDipendenti.AsNoTracking().Where(c => dipendenti.Contains(c.DipendenteId)).ToListAsync(ct))
            .ToLookup(c => c.DipendenteId);
        var chiusi = (await db.PeriodiMensili.AsNoTracking().Where(p => p.Stato == StatoPeriodo.Chiuso)
            .Select(p => new { p.Anno, p.Mese }).ToListAsync(ct)).Select(p => ((int)p.Anno, (int)p.Mese)).ToHashSet();
        return r => chiusi.Contains((r.Data.Year, r.Data.Month))
            ? r.CostoOrarioApplicato
            : CostoInVigore.Alla(costi[r.DipendenteId], r.Data);
    }

    /// <summary>
    /// Netto prelevato per articolo, ore per lavorazione e costi esterni. Le ore a corpo mancano: si fattura il costo.
    /// </summary>
    public static DaFatturare Cose(IEnumerable<RegistrazioneOre> ore, IEnumerable<MovimentoMagazzino> movimenti,
        IReadOnlyCollection<CostoCommessa> esterni)
    {
        var aCorpo = OreACorpo.Da(esterni);
        return new(
            [
                .. movimenti.GroupBy(m => m.ArticoloId).Select(g => (g.Key, -g.Sum(m => m.Quantita)))
                    .Where(x => x.Item2 > 0),
            ],
            [.. ore.Where(r => !aCorpo.Comprende(r)).GroupBy(r => r.TipoLavorazioneId).Select(g => (g.Key, g.Sum(r => r.Minuti)))],
            [.. esterni]);
    }

    /// <summary>
    /// Le righe della fattura a consuntivo: materiali al listino della commessa (o al prezzo base), ore alla tariffa della lavorazione, costi
    /// esterni con il ricarico. Usa le anagrafiche lette da <see cref="CaricaAsync"/>.
    /// </summary>
    public ProposteFattura Proposta(DaFatturare cose, decimal ricaricoEsterni, int? listinoId)
    {
        var righe = new List<RigaFattura>();
        var senzaAliquota = 0;
        var senzaTariffa = 0;
        var predefinita = _aliquote.Values.FirstOrDefault(a => a.Predefinita);

        void Riga(string descrizione, string? unita, decimal quantita, decimal prezzo, int? aliquotaId,
            int? articoloId = null)
        {
            var aliquota = aliquotaId is { } id ? _aliquote.GetValueOrDefault(id) : predefinita;
            if (aliquota is null) senzaAliquota++;
            righe.Add(new RigaFattura
            {
                Tipo = TipoRigaFattura.Normale, Ordine = (short)righe.Count, ArticoloId = articoloId,
                Descrizione = descrizione.Length > 1000 ? descrizione[..1000] : descrizione,
                UnitaMisura = unita is { Length: > 10 } ? unita[..10] : unita,
                Quantita = quantita, PrezzoUnitario = prezzo,
                Importo = CalcolatorePreventivo.ImportoRiga(quantita, prezzo, 0),
                AliquotaIvaId = aliquota?.Id, PercentualeIva = aliquota?.Percentuale ?? 0, NaturaIva = aliquota?.Natura,
                RiferimentoNormativo = aliquota?.RiferimentoNormativo,
            });
        }

        foreach (var (a, quantita) in cose.Materiali.Select(m => (_articoli[m.ArticoloId], m.Quantita))
                     .OrderBy(x => x.Item1.Codice, StringComparer.OrdinalIgnoreCase))
            Riga(a.Descrizione, _unita.GetValueOrDefault(a.UnitaMisuraId), quantita,
                listinoId is { } l && _prezzi.TryGetValue((l, a.Id), out var prezzo) ? prezzo : a.PrezzoListino,
                a.AliquotaIvaId, a.Id);

        foreach (var (tipo, minuti) in cose.Manodopera
                     .OrderBy(m => m.TipoLavorazioneId is { } t ? _lavorazioni[t].Ordine : short.MaxValue))
        {
            var ore = Math.Round(minuti / 60m, 3, MidpointRounding.AwayFromZero);
            if (tipo is { } t)
                Riga(_lavorazioni[t].Nome, "h", ore, _lavorazioni[t].TariffaOraria, _lavorazioni[t].AliquotaIvaId);
            else
            {
                senzaTariffa += minuti;
                Riga(RigaSenzaLavorazione, "h", ore, 0, null);
            }
        }

        foreach (var c in cose.Esterni)
            Riga(c.Descrizione, null, 1, CalcolatoreConsuntivo.Arrotonda(c.Importo * (1 + ricaricoEsterni / 100)), null);

        return new(righe, senzaTariffa, senzaAliquota);
    }
}
