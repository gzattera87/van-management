using Rapportini.Domain.Entita;

namespace Rapportini.Domain.Calcolo;

public sealed record RigaDaCalcolare(int TipoAttivitaId, int Minuti);
public sealed record UtilizzoDaCalcolare(int AttrezzaturaId, decimal Quantita);

/// <summary>Dati di un intervento che entrano nel calcolo (gli Id puntano al <see cref="ListinoCorrente"/>).</summary>
public sealed record InterventoDaCalcolare(
    int DipendenteId,
    int ClienteId,
    int IndirizzoClienteId,
    int? MezzoId,
    decimal? KmManuali,
    IReadOnlyList<RigaDaCalcolare> Attivita,
    IReadOnlyList<UtilizzoDaCalcolare> Attrezzature);

public sealed record PrezzoAttrezzatura(TipoCosto TipoCosto, decimal Costo);

/// <summary>
/// Prezzi e parametri in vigore di una sola azienda, per gli Id che servono al calcolo.
/// Un Id mancante è un errore di programmazione: il validatore garantisce che esista.
/// </summary>
public sealed class ListinoCorrente
{
    public required IReadOnlyDictionary<int, decimal?> CostiOrariDipendenti { get; init; }
    public required IReadOnlyDictionary<int, decimal?> TariffeAttivita { get; init; }
    public required IReadOnlyDictionary<int, PrezzoAttrezzatura> Attrezzature { get; init; }
    public required IReadOnlyDictionary<int, decimal?> CostiKmMezzi { get; init; }
    /// <summary>Distanza dalla sede (sola andata) per indirizzo; null se non calcolata.</summary>
    public required IReadOnlyDictionary<int, decimal?> DistanzeIndirizzi { get; init; }
    public required IReadOnlyDictionary<int, bool> AddebitaTrasfertaClienti { get; init; }
    public required decimal CostoKmPredefinito { get; init; }
    public required bool ContaAndataRitorno { get; init; }
}

public sealed record RigaCalcolata(decimal TariffaApplicata, decimal Importo);
public sealed record UtilizzoCalcolato(TipoCosto TipoCosto, decimal CostoApplicato, decimal Importo);

public sealed record RisultatoCalcolo(
    IReadOnlyList<RigaCalcolata> Attivita,
    IReadOnlyList<UtilizzoCalcolato> Attrezzature,
    int MinutiTotali,
    decimal? KmTrasferta,
    decimal? CostoKmApplicato,
    bool DistanzaMancante,
    decimal ImportoManodopera,
    decimal ImportoAttrezzature,
    decimal ImportoTrasferta,
    decimal ImportoTotale);

/// <summary>
/// Valorizzazione di un intervento: manodopera, attrezzature e trasferta. Pura, senza accesso ai dati:
/// la usano il salvataggio degli interventi e il ricalcolo di fine mese.
/// </summary>
public sealed class CalcolatoreImporti
{
    public RisultatoCalcolo Calcola(InterventoDaCalcolare i, ListinoCorrente listino)
    {
        var costoDipendente = listino.CostiOrariDipendenti[i.DipendenteId];
        var righe = i.Attivita.Select(r =>
        {
            var tariffa = listino.TariffeAttivita[r.TipoAttivitaId] ?? costoDipendente ?? 0m;
            return new RigaCalcolata(tariffa, Arrotonda(r.Minuti / 60m * tariffa));
        }).ToList();

        var utilizzi = i.Attrezzature.Select(u =>
        {
            var p = listino.Attrezzature[u.AttrezzaturaId];
            return new UtilizzoCalcolato(p.TipoCosto, p.Costo, Arrotonda(u.Quantita * p.Costo));
        }).ToList();

        decimal? km = 0m;
        decimal? costoKm = null;
        var distanzaMancante = false;
        if (i.MezzoId is { } mezzoId)
        {
            costoKm = listino.CostiKmMezzi[mezzoId] ?? listino.CostoKmPredefinito;
            if (i.KmManuali is { } manuali) km = manuali;
            else if (listino.DistanzeIndirizzi[i.IndirizzoClienteId] is { } distanza)
                km = distanza * (listino.ContaAndataRitorno ? 2 : 1);
            else
            {
                km = null;
                distanzaMancante = true;
            }
        }

        var trasferta = listino.AddebitaTrasfertaClienti[i.ClienteId] && km is { } k && costoKm is { } c
            ? Arrotonda(k * c)
            : 0m;
        var manodopera = righe.Sum(r => r.Importo);
        var attrezzature = utilizzi.Sum(u => u.Importo);

        return new RisultatoCalcolo(righe, utilizzi, i.Attivita.Sum(r => r.Minuti), km, costoKm, distanzaMancante,
            manodopera, attrezzature, trasferta, manodopera + attrezzature + trasferta);
    }

    public static decimal Arrotonda(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
