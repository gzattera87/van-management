using Microsoft.EntityFrameworkCore;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

/// <summary>
/// Percorso "Categoria / Sottocategoria" e indice delle categorie attive dell'azienda, condivisi dai tracciati che
/// leggono o creano categorie (articoli e categorie).
/// </summary>
internal sealed class CategorieImportate
{
    public const string ErrorePercorso =
        "Categoria: al massimo due livelli (\"Categoria / Sottocategoria\") di 60 caratteri ciascuno";

    /// <summary>Categorie attive per "nome" o "superiore/nome", in minuscolo.</summary>
    private Dictionary<string, int> _indice = [];

    /// <summary>Parti del percorso; vuoto se la cella è vuota.</summary>
    public static string[] Percorso(string? categoria)
        => Formati.Pulito(categoria) is { } c ? [.. c.Split('/').Select(p => p.Trim())] : [];

    /// <summary>Un percorso ha uno o due livelli non vuoti di al massimo 60 caratteri.</summary>
    public static bool Valido(string[] percorso) => percorso.Length is 1 or 2 && percorso.All(p => p.Length is > 0 and <= 60);

    /// <summary>Chiave di confronto dei primi <paramref name="livelli"/> livelli del percorso.</summary>
    public static string Chiave(string[] percorso, int? livelli = null)
        => Formati.Chiave(string.Join('/', percorso.Take(livelli ?? percorso.Length)));

    public IEnumerable<string> Chiavi => _indice.Keys;

    /// <summary>La categoria attiva con quel percorso; null se non c'è.</summary>
    public int? Id(string[] percorso, int? livelli = null)
        => _indice.TryGetValue(Chiave(percorso, livelli), out var id) ? id : null;

    public async Task CaricaAsync(AllestimentiDbContext db, CancellationToken ct)
    {
        var categorie = await db.CategorieArticolo.AsNoTracking().Where(x => x.Attivo).ToListAsync(ct);
        var nomi = categorie.ToDictionary(x => x.Id, x => x.Nome);
        _indice = categorie.ToDictionary(
            x => Formati.Chiave(x.CategoriaPadreId is { } p && nomi.TryGetValue(p, out var padre) ? $"{padre}/{x.Nome}" : x.Nome),
            x => x.Id);
    }
}
