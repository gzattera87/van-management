using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

public sealed record DatiCategoria(int Riga, string? Categoria);

/// <summary>
/// Categorie di articolo, una per riga ("Categoria" o "Categoria / Sottocategoria"). La categoria superiore mancante si
/// crea alla conferma; le nuove vanno in coda all'ordine esistente.
/// </summary>
public sealed class TracciatoCategorie : ITracciato<DatiCategoria>
{
    private readonly CategorieImportate _categorie = new();

    public string Nome => "categorie";
    public string Foglio => "Categorie";
    public IReadOnlyList<ColonnaModello> Colonne { get; } =
    [
        new("Nome", "Categoria", Obbligatoria: true, Formato: Formati.Testo, Larghezza: 40),
    ];
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Categoria: obbligatoria. Scrivi \"Categoria\" oppure \"Categoria / Sottocategoria\" (al massimo due livelli, 60 caratteri per livello).",
        "Una categoria attiva con lo stesso percorso, senza distinguere le maiuscole, non viene importata.",
        "La categoria superiore che manca viene creata insieme alla sottocategoria.",
        "Le nuove categorie vanno in fondo all'ordine esistente, nell'ordine del file.",
    ];

    public Task PreparaAsync(AllestimentiDbContext db, CancellationToken ct) => _categorie.CaricaAsync(db, ct);

    public List<ElementoLetto<DatiCategoria>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe.Select(r => new ElementoLetto<DatiCategoria>(new DatiCategoria(r.Riga, r.Testo("Nome")), r.Errori))];

    public int[] Righe(DatiCategoria d) => [d.Riga];

    public List<Motivo> Valida(DatiCategoria d)
        => CategorieImportate.Valido(CategorieImportate.Percorso(d.Categoria))
            ? []
            : [new Motivo(d.Riga, "Nome", CategorieImportate.ErrorePercorso)];

    public string? Avviso(DatiCategoria d)
    {
        var percorso = CategorieImportate.Percorso(d.Categoria);
        return percorso.Length == 2 && !_categorie.Esiste(percorso, 1)
            ? $"La categoria superiore \"{percorso[0]}\" verrà creata"
            : null;
    }

    public IEnumerable<string> Chiavi(DatiCategoria d)
        => CategorieImportate.Percorso(d.Categoria) is { Length: > 0 } p ? ["c:" + CategorieImportate.Chiave(p)] : [];

    public Task<HashSet<string>> ChiaviEsistentiAsync(AllestimentiDbContext db, CancellationToken ct)
        => Task.FromResult<HashSet<string>>([.. _categorie.Chiavi.Select(k => "c:" + k)]);

    public string Descrizione(DatiCategoria d) => string.Join(" / ", CategorieImportate.Percorso(d.Categoria));

    public string ErroreUnicita => "Alcune categorie sono state create nel frattempo: ricarica il file";

    public async Task CreaAsync(IReadOnlyList<DatiCategoria> elementi, ContestoImportazione c, CancellationToken ct)
    {
        _categorie.Ordine = await CategorieArticoloEndpoints.ProssimoOrdineAsync(c.Db, ct);
        foreach (var d in elementi)
            await _categorie.AssicuraAsync(CategorieImportate.Percorso(d.Categoria), c, ct);
    }
}
