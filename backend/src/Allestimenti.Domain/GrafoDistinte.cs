namespace Allestimenti.Domain;

/// <summary>
/// Chi contiene chi tra gli assiemi (distinte attive e in bozza): niente cicli e non più di
/// <see cref="LivelliMassimi"/> assiemi uno dentro l'altro.
/// </summary>
public static class GrafoDistinte
{
    public const int LivelliMassimi = 5;

    /// <summary>
    /// Il percorso da <paramref name="articoloId"/> a sé stesso passando per <paramref name="componenti"/>, o null.
    /// </summary>
    /// <param name="figli">Per ogni assieme, gli articoli che le sue distinte contengono.</param>
    public static IReadOnlyList<int>? Ciclo(int articoloId, IEnumerable<int> componenti,
        IReadOnlyDictionary<int, HashSet<int>> figli)
    {
        var visitati = new HashSet<int>();
        var percorso = new List<int> { articoloId };

        bool Cerca(int id)
        {
            percorso.Add(id);
            if (id == articoloId) return true;
            if (visitati.Add(id) && figli.TryGetValue(id, out var sotto) && sotto.Any(Cerca)) return true;
            percorso.RemoveAt(percorso.Count - 1);
            return false;
        }

        return componenti.Any(Cerca) ? percorso : null;
    }

    /// <summary>
    /// La catena di assiemi più lunga che passa per <paramref name="articoloId"/> se contenesse
    /// <paramref name="componenti"/>: conta sia chi lo contiene sia cosa contiene. Si usa dopo <see cref="Ciclo"/>.
    /// </summary>
    public static int Livelli(int articoloId, IEnumerable<int> componenti, IReadOnlyDictionary<int, HashSet<int>> figli)
    {
        var padri = figli.SelectMany(f => f.Value.Select(v => (Figlio: v, Padre: f.Key))).ToLookup(x => x.Figlio, x => x.Padre);
        var sotto = new Dictionary<int, int>();
        var sopra = new Dictionary<int, int>();

        // Solo un assieme con una distinta è un livello: un materiale vale 0.
        int Sotto(int id) => sotto.TryGetValue(id, out var n) ? n
            : sotto[id] = figli.TryGetValue(id, out var f) ? 1 + f.Select(Sotto).DefaultIfEmpty(0).Max() : 0;
        int Sopra(int id) => sopra.TryGetValue(id, out var n) ? n
            : sopra[id] = padri[id].Where(p => p != articoloId).Select(p => 1 + Sopra(p)).DefaultIfEmpty(0).Max();

        return Sopra(articoloId) + 1 + componenti.Select(Sotto).DefaultIfEmpty(0).Max();
    }
}
