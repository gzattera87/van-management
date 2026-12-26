namespace Allestimenti.Domain;

/// <summary>Una rata di una condizione di pagamento: quota del totale e quando scade.</summary>
public record RataPagamento(decimal Percentuale, short Giorni, bool FineMese = false, short GiorniDopo = 0);

public record ScadenzaCalcolata(DateOnly Data, decimal Importo);

/// <summary>Le scadenze di un documento dalle rate della condizione. Lo stesso calcolo per fatture emesse e ricevute.</summary>
public static class CalcolatoreScadenze
{
    /// <summary>
    /// Con fine mese i multipli di 30 giorni contano come mesi (uso commerciale): 31 gennaio a 30 FM è il 28 febbraio.
    /// Senza fine mese si sommano i giorni di calendario.
    /// </summary>
    public static DateOnly Data(DateOnly documento, short giorni, bool fineMese, short giorniDopo)
    {
        if (!fineMese) return documento.AddDays(giorni);
        var spostata = giorni % 30 == 0 ? documento.AddMonths(giorni / 30) : documento.AddDays(giorni);
        return new DateOnly(spostata.Year, spostata.Month, DateTime.DaysInMonth(spostata.Year, spostata.Month))
            .AddDays(giorniDopo);
    }

    /// <summary>
    /// Una scadenza per rata, nell'ordine dato. La somma è sempre il totale: la differenza di arrotondamento va
    /// sull'ultima. Le rate che restano a zero si scartano.
    /// </summary>
    public static List<ScadenzaCalcolata> Calcola(DateOnly documento, decimal totale, IReadOnlyList<RataPagamento> rate)
    {
        var scadenze = new List<ScadenzaCalcolata>(rate.Count);
        var assegnato = 0m;
        for (var i = 0; i < rate.Count; i++)
        {
            var r = rate[i];
            var importo = i == rate.Count - 1
                ? totale - assegnato
                : Math.Min(CalcolatoreFattura.Arrotonda(totale * r.Percentuale / 100), totale - assegnato);
            assegnato += importo;
            if (importo != 0)
                scadenze.Add(new ScadenzaCalcolata(Data(documento, r.Giorni, r.FineMese, r.GiorniDopo), importo));
        }
        return scadenze;
    }
}
