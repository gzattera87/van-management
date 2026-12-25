using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

public sealed record DatiCategoria(int Riga, string? Categoria, string? Prefisso);

/// <summary>
/// Categorie di articolo, una per riga ("Categoria" o "Categoria / Sottocategoria"), ciascuna con il suo prefisso. La
/// superiore esiste già o ha la sua riga nel file; le nuove vanno in coda all'ordine esistente.
/// </summary>
public sealed class TracciatoCategorie : ITracciato<DatiCategoria>
{
    private static readonly CategoriaArticoloValidator Validator = new();

    private readonly CategorieImportate _categorie = new();
    /// <summary>Nome della categoria, anche disattivata, che usa ciascun prefisso.</summary>
    private Dictionary<string, string> _prefissi = [];
    /// <summary>Superiori che il file crea con una riga valida.</summary>
    private HashSet<string> _nuoveSuperiori = [];

    public string Nome => "categorie";
    public string Foglio => "Categorie";
    public IReadOnlyList<ColonnaModello> Colonne { get; } =
    [
        new("Nome", "Categoria", Obbligatoria: true, Formato: Formati.Testo, Larghezza: 40),
        new("Prefisso", "Prefisso", Obbligatoria: true, Formato: Formati.Testo),
    ];
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Categoria: obbligatoria. Scrivi \"Categoria\" oppure \"Categoria / Sottocategoria\" (al massimo due livelli, 60 caratteri per livello).",
        "Prefisso: obbligatorio, da 1 a 6 lettere dalla A alla Z, diverso per ogni categoria e sottocategoria. È l'inizio del codice degli articoli.",
        "Una categoria attiva con lo stesso percorso, senza distinguere le maiuscole, non viene importata e tiene il suo prefisso.",
        "La categoria superiore deve esistere già o avere la sua riga nel file, con il suo prefisso.",
        "Le nuove categorie vanno in fondo all'ordine esistente, nell'ordine del file.",
    ];

    public async Task PreparaAsync(AllestimentiDbContext db, CancellationToken ct)
    {
        await _categorie.CaricaAsync(db, ct);
        _prefissi = await db.CategorieArticolo.AsNoTracking().ToDictionaryAsync(x => x.Prefisso, x => x.Nome, ct);
    }

    public List<ElementoLetto<DatiCategoria>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe.Select(r => new ElementoLetto<DatiCategoria>(
            new DatiCategoria(r.Riga, r.Testo("Nome"), r.Testo("Prefisso")), r.Errori))];

    public void Contesto(IReadOnlyList<DatiCategoria> elementi)
    {
        _nuoveSuperiori = [];
        var viste = new HashSet<string>();
        foreach (var d in elementi)
        {
            // Come il motore: una riga che ripete il percorso o il prefisso di una precedente non è valida.
            var chiavi = Chiavi(d).ToList();
            var ripetuta = chiavi.Any(viste.Contains);
            viste.UnionWith(chiavi);
            var percorso = CategorieImportate.Percorso(d.Categoria);
            if (percorso.Length == 1 && !ripetuta && Valida(d).Count == 0)
                _nuoveSuperiori.Add(CategorieImportate.Chiave(percorso));
        }
    }

    public int[] Righe(DatiCategoria d) => [d.Riga];

    public List<Motivo> Valida(DatiCategoria d)
    {
        // Il nome si controlla con il percorso: al validatore dell'app si chiede il prefisso.
        var motivi = Regole.Valida(Validator, new CategoriaArticoloRequest("x", d.Prefisso), d.Riga, Colonne);
        var percorso = CategorieImportate.Percorso(d.Categoria);
        if (!CategorieImportate.Valido(percorso))
        {
            motivi.Add(new Motivo(d.Riga, "Nome", CategorieImportate.ErrorePercorso));
            return motivi;
        }
        if (percorso.Length == 2 && _categorie.Id(percorso, 1) is null
            && !_nuoveSuperiori.Contains(CategorieImportate.Chiave(percorso, 1)))
            motivi.Add(new Motivo(d.Riga, "Nome",
                $"La categoria superiore \"{percorso[0]}\" non esiste: aggiungi la sua riga con il suo prefisso"));
        // Una categoria già presente non cambia, qualunque prefisso indichi il file.
        if (_categorie.Id(percorso) is null
            && _prefissi.TryGetValue(CodiceArticolo.Normalizza(d.Prefisso), out var altra))
            motivi.Add(new Motivo(d.Riga, "Prefisso", $"Prefisso già usato dalla categoria \"{altra}\""));
        return motivi;
    }

    public IEnumerable<string> Chiavi(DatiCategoria d)
    {
        var percorso = CategorieImportate.Percorso(d.Categoria);
        var prefisso = CodiceArticolo.Normalizza(d.Prefisso);
        return Formati.Chiavi(
            percorso.Length > 0 ? "c:" + CategorieImportate.Chiave(percorso) : null,
            prefisso.Length > 0 ? "p:" + prefisso : null);
    }

    // Solo i percorsi: con i prefissi la riga risulterebbe "Già presente" anziché in errore.
    public Task<HashSet<string>> ChiaviEsistentiAsync(AllestimentiDbContext db, CancellationToken ct)
        => Task.FromResult<HashSet<string>>([.. _categorie.Chiavi.Select(k => "c:" + k)]);

    public string Descrizione(DatiCategoria d)
        => $"{string.Join(" / ", CategorieImportate.Percorso(d.Categoria))} · {CodiceArticolo.Normalizza(d.Prefisso)}";

    public string ErroreUnicita => "Alcune categorie sono state create nel frattempo: ricarica il file";

    public async Task CreaAsync(IReadOnlyList<DatiCategoria> elementi, ContestoImportazione c, CancellationToken ct)
    {
        var ordine = await CategorieArticoloEndpoints.ProssimoOrdineAsync(c.Db, ct);
        var create = new Dictionary<string, int>();
        // Prima le superiori; l'ordine resta quello del file.
        foreach (var (d, i) in elementi.Select((d, i) => (d, i))
                     .OrderBy(x => CategorieImportate.Percorso(x.d.Categoria).Length))
        {
            var percorso = CategorieImportate.Percorso(d.Categoria);
            var nuova = new CategoriaArticolo
            {
                Nome = percorso[^1],
                Prefisso = CodiceArticolo.Normalizza(d.Prefisso),
                CategoriaPadreId = percorso.Length == 1
                    ? null
                    : _categorie.Id(percorso, 1) ?? create[CategorieImportate.Chiave(percorso, 1)],
                Ordine = (short)(ordine + i),
            };
            nuova.Firma(c.Ctx, true);
            c.Db.CategorieArticolo.Add(nuova);
            // Il salvataggio intermedio sta nella transazione del motore.
            await c.Db.SaveChangesAsync(ct);
            create[CategorieImportate.Chiave(percorso)] = nuova.Id;
        }
    }
}
