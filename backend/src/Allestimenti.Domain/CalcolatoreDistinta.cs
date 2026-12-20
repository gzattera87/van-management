namespace Allestimenti.Domain;

/// <summary>Materiale richiesto da un assieme.</summary>
public record ComponenteDistinta(int ArticoloId, decimal Quantita, decimal ScartoPercento);

/// <summary>Fase di lavoro con i valori correnti della lavorazione.</summary>
public record LavoroDistinta(int Minuti, decimal CostoOrario, decimal TariffaOraria);

public record ContenutoDistinta(IReadOnlyList<ComponenteDistinta> Componenti, IReadOnlyList<LavoroDistinta> Fasi);

/// <param name="Distinta">La distinta attiva, se l'articolo è un assieme che ne ha una: allora costo, prezzo e peso
/// si calcolano da lì e quelli dell'articolo non contano.</param>
public record ArticoloCalcolo(int Id, decimal PrezzoListino, decimal? Costo, decimal? PesoKg,
    ContenutoDistinta? Distinta = null);

/// <param name="Costo">Somma dei costi noti: parziale se <paramref name="SenzaCosto"/> non è vuoto.</param>
/// <param name="SenzaCosto">Id dei componenti senza costo, a qualunque livello.</param>
/// <param name="SenzaPeso">Id dei componenti senza peso, a qualunque livello.</param>
public record RisultatoDistinta(decimal Costo, decimal PrezzoSuggerito, int Minuti, decimal PesoKg,
    IReadOnlyList<int> SenzaCosto, IReadOnlyList<int> SenzaPeso);

/// <summary>Costo, prezzo suggerito, ore e peso di una distinta, comprese le sottodistinte.</summary>
public static class CalcolatoreDistinta
{
    private sealed record Parziale(decimal Costo, decimal Prezzo, decimal Minuti, decimal Peso);

    public static RisultatoDistinta Calcola(ContenutoDistinta distinta,
        IReadOnlyDictionary<int, ArticoloCalcolo> articoli)
    {
        var senzaCosto = new SortedSet<int>();
        var senzaPeso = new SortedSet<int>();
        var calcolati = new Dictionary<int, Parziale>();
        var inCorso = new HashSet<int>();

        Parziale Somma(ContenutoDistinta d)
        {
            decimal costo = 0, prezzo = 0, minuti = 0, peso = 0;
            foreach (var riga in d.Componenti)
            {
                var unitario = Unitario(riga.ArticoloId);
                var conScarto = riga.Quantita * (1 + riga.ScartoPercento / 100);
                costo += conScarto * unitario.Costo;
                prezzo += conScarto * unitario.Prezzo;
                minuti += conScarto * unitario.Minuti;
                peso += riga.Quantita * unitario.Peso;
            }
            foreach (var fase in d.Fasi)
            {
                // Si divide per ultimo: 20 minuti a 30 €/h fanno esattamente 10 €.
                costo += fase.Minuti * fase.CostoOrario / 60;
                prezzo += fase.Minuti * fase.TariffaOraria / 60;
                minuti += fase.Minuti;
            }
            return new(costo, prezzo, minuti, peso);
        }

        Parziale Unitario(int id)
        {
            if (calcolati.TryGetValue(id, out var fatto)) return fatto;
            var a = articoli[id];
            Parziale valore;
            if (a.Distinta is { } sotto)
            {
                // I cicli sono già rifiutati al salvataggio: qui si evita solo una ricorsione senza fine.
                if (!inCorso.Add(id)) throw new InvalidOperationException($"Ciclo nella distinta dell'articolo {id}");
                valore = Somma(sotto);
                inCorso.Remove(id);
            }
            else
            {
                if (a.Costo is null) senzaCosto.Add(id);
                if (a.PesoKg is null) senzaPeso.Add(id);
                valore = new(a.Costo ?? 0, a.PrezzoListino, 0, a.PesoKg ?? 0);
            }
            return calcolati[id] = valore;
        }

        var totale = Somma(distinta);
        return new(Arrotonda(totale.Costo, 2), Arrotonda(totale.Prezzo, 2), (int)Arrotonda(totale.Minuti, 0),
            Arrotonda(totale.Peso, 3), [.. senzaCosto], [.. senzaPeso]);
    }

    private static decimal Arrotonda(decimal v, int decimali) => Math.Round(v, decimali, MidpointRounding.AwayFromZero);
}
