using Allestimenti.Domain.Entita;

namespace Allestimenti.Domain;

/// <summary>Un mese chiuso di un dipendente: i suoi compensi e le ore registrate, attività interne comprese.</summary>
public record MeseLavorato(int Anno, int Mese, IReadOnlyList<CompensoMensile> Compensi, int Minuti)
{
    /// <summary>C'è lo stipendio ordinario e di ogni compenso si conosce il costo azienda.</summary>
    public bool Completo => Compensi.Any(c => c.Tipo == TipoCompenso.Ordinario) && Compensi.All(c => c.CostoAzienda is not null);
}

/// <param name="CostoOrario">Null se i mesi completi sono meno di 3 o non ci sono ore.</param>
public record CostoEffettivo(int Mesi, decimal CostoAzienda, int Minuti, decimal? CostoOrario);

public static class CalcolatoreCostoOrario
{
    public const int MesiMinimi = 3;
    public const int MesiPieni = 12;

    /// <summary>
    /// Costo azienda diviso ore, sui mesi completi tra quelli passati (al più gli ultimi 12 chiusi). Un mese incompleto
    /// non conta né per il costo né per le ore.
    /// </summary>
    public static CostoEffettivo Calcola(IEnumerable<MeseLavorato> mesi)
    {
        var completi = mesi.Where(m => m.Completo).ToList();
        var costo = completi.Sum(m => m.Compensi.Sum(c => c.CostoAzienda!.Value));
        var minuti = completi.Sum(m => m.Minuti);
        decimal? orario = completi.Count >= MesiMinimi && minuti > 0
            ? Math.Round(costo * 60m / minuti, 4, MidpointRounding.AwayFromZero)
            : null;
        return new CostoEffettivo(completi.Count, costo, minuti, orario);
    }
}
