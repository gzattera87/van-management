using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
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

    /// <summary>Ordine della prossima categoria creata: le nuove vanno in coda.</summary>
    public short Ordine { get; set; }

    public IEnumerable<string> Chiavi => _indice.Keys;

    public bool Esiste(string[] percorso, int? livelli = null) => _indice.ContainsKey(Chiave(percorso, livelli));

    public async Task CaricaAsync(AllestimentiDbContext db, CancellationToken ct)
    {
        var categorie = await db.CategorieArticolo.Where(x => x.Attivo).ToListAsync(ct);
        var nomi = categorie.ToDictionary(x => x.Id, x => x.Nome);
        _indice = categorie.ToDictionary(
            x => Formati.Chiave(x.CategoriaPadreId is { } p && nomi.TryGetValue(p, out var padre) ? $"{padre}/{x.Nome}" : x.Nome),
            x => x.Id);
    }

    /// <summary>
    /// Crea le categorie del percorso che mancano (prima la superiore) e restituisce l'ultima. Il salvataggio
    /// intermedio sta nella transazione del motore.
    /// </summary>
    public async Task<int?> AssicuraAsync(string[] percorso, ContestoImportazione c, CancellationToken ct)
    {
        int? id = null;
        for (var i = 0; i < percorso.Length; i++)
        {
            var chiave = Chiave(percorso, i + 1);
            if (_indice.TryGetValue(chiave, out var esistente))
            {
                id = esistente;
                continue;
            }
            var nuova = new CategoriaArticolo { Nome = percorso[i], CategoriaPadreId = id, Ordine = Ordine++ };
            nuova.Firma(c.Ctx, true);
            c.Db.CategorieArticolo.Add(nuova);
            await c.Db.SaveChangesAsync(ct);
            id = _indice[chiave] = nuova.Id;
        }
        return id;
    }
}
