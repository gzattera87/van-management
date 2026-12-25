using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

public sealed record DatiArticolo(int Riga, string? Descrizione, string? DescrizioneEstesa, string? Tipo,
    string? Categoria, string? Unita, decimal? PrezzoListino, decimal? Costo, string? AliquotaIva, decimal? PesoKg,
    string? CodiceBarre, string? GestitoAMagazzino, decimal? ScortaMinima);

/// <summary>
/// Articoli, di norma ricopiati dall'esportazione di Odoo. Categorie e unità mancanti sono un errore; il codice è
/// assegnato alla conferma e ogni riga valida crea un articolo nuovo.
/// </summary>
public sealed class TracciatoArticoli : ITracciato<DatiArticolo>
{
    private const string UnitaSconosciuta = "Unità di misura sconosciuta";
    private static readonly ArticoloValidator Validator = new();

    private Dictionary<string, int> _unita = [];
    private Dictionary<string, int> _aliquote = [];
    private int _predefinita;
    private readonly CategorieImportate _categorie = new();
    private IReadOnlyList<ColonnaModello> _colonne = [];

    public string Nome => "articoli";
    public string Foglio => "Articoli";
    public IReadOnlyList<ColonnaModello> Colonne => _colonne;
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Il codice non si scrive: lo assegna l'app alla conferma, con il prefisso della categoria e nell'ordine delle righe.",
        "Ogni riga valida crea un articolo nuovo: caricando di nuovo lo stesso file gli articoli si creano un'altra volta.",
        "Descrizione: obbligatoria, al massimo 200 caratteri.",
        "Tipo: Materiale, Servizio o Assieme. Se vuoto: Materiale.",
        "Categoria: obbligatoria; per una sottocategoria scrivi \"Categoria / Sottocategoria\". Deve esistere già: prima importa le categorie.",
        "Unità di misura: obbligatoria, la sigla di un'unità attiva dell'azienda.",
        "Prezzo di listino: obbligatorio. Costo: vuoto se sconosciuto (diverso da 0).",
        "Aliquota IVA: il codice dell'aliquota. Se vuoto: la predefinita.",
        "Gestito a magazzino (Sì/No) e scorta minima: solo per i materiali.",
        "Da Odoo conviene importare solo gli articoli usati nell'ultimo anno.",
    ];

    public async Task PreparaAsync(AllestimentiDbContext db, CancellationToken ct)
    {
        var unita = await db.UnitaMisura.Where(x => x.Attivo).OrderBy(x => x.Ordine).ToListAsync(ct);
        var aliquote = await db.AliquoteIva.Where(x => x.Attivo).ToListAsync(ct);
        _unita = unita.ToDictionary(x => Formati.Chiave(x.Sigla), x => x.Id);
        _aliquote = aliquote.ToDictionary(x => Formati.Chiave(x.Codice), x => x.Id);
        _predefinita = aliquote.FirstOrDefault(x => x.Predefinita)?.Id ?? 0;
        await _categorie.CaricaAsync(db, ct);
        _colonne =
        [
            new("Descrizione", "Descrizione", Obbligatoria: true, Larghezza: 40),
            new("Tipo", "Tipo", Tipo: TipoColonna.Scelta, Scelte: Formati.Nomi<TipoArticolo>()),
            new("CategoriaId", "Categoria", Obbligatoria: true, Larghezza: 30),
            new("UnitaMisuraId", "Unità di misura", Obbligatoria: true, Formato: Formati.Testo,
                Suggerimenti: [.. unita.Select(x => x.Sigla)]),
            new("PrezzoListino", "Prezzo di listino", Obbligatoria: true, Tipo: TipoColonna.Numero, Formato: "#,##0.00"),
            new("Costo", "Costo", Tipo: TipoColonna.Numero, Formato: "#,##0.00##"),
            new("AliquotaIvaId", "Aliquota IVA", Formato: Formati.Testo,
                Suggerimenti: [.. aliquote.Select(x => x.Codice)]),
            new("PesoKg", "Peso kg", Tipo: TipoColonna.Numero, Formato: "0.###"),
            new("CodiceBarre", "Codice a barre", Formato: Formati.Testo),
            new("GestitoAMagazzino", "Gestito a magazzino", Tipo: TipoColonna.Scelta, Scelte: Formati.SiNo),
            new("ScortaMinima", "Scorta minima", Tipo: TipoColonna.Numero, Formato: "0.###"),
            new("DescrizioneEstesa", "Descrizione estesa", Larghezza: 40),
        ];
    }

    public List<ElementoLetto<DatiArticolo>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe.Select(r => new ElementoLetto<DatiArticolo>(
            new DatiArticolo(r.Riga, r.Testo("Descrizione"), r.Testo("DescrizioneEstesa"),
                r.Testo("Tipo"), r.Testo("CategoriaId"), r.Testo("UnitaMisuraId"), r.Numero("PrezzoListino"),
                r.Numero("Costo"), r.Testo("AliquotaIvaId"), r.Numero("PesoKg"), r.Testo("CodiceBarre"),
                r.Testo("GestitoAMagazzino"), r.Numero("ScortaMinima")),
            r.Errori))];

    public int[] Righe(DatiArticolo d) => [d.Riga];


    private ArticoloRequest Richiesta(DatiArticolo d, int? categoriaId) => new(
        d.Descrizione!, d.DescrizioneEstesa,
        d.Tipo is null ? TipoArticolo.Materiale : Enum.TryParse<TipoArticolo>(d.Tipo, out var tipo) ? tipo : default,
        categoriaId, _unita.GetValueOrDefault(Formati.Chiave(d.Unita)), d.PrezzoListino, d.Costo,
        Formati.Pulito(d.AliquotaIva) is { } a ? _aliquote.GetValueOrDefault(Formati.Chiave(a)) : _predefinita,
        d.PesoKg, d.CodiceBarre, Formati.SiNoDi(d.GestitoAMagazzino) ?? false, d.ScortaMinima, true);

    public List<Motivo> Valida(DatiArticolo d)
    {
        var req = Richiesta(d, null);
        var sconosciuta = Formati.Pulito(d.Unita) is not null && req.UnitaMisuraId == 0;
        // Un'unità sconosciuta ha il suo motivo: non si ripete quello del validatore.
        var motivi = Regole.Valida(Validator, sconosciuta ? req with { UnitaMisuraId = 1 } : req, d.Riga, Colonne);
        if (sconosciuta) motivi.Add(new Motivo(d.Riga, "UnitaMisuraId", UnitaSconosciuta));
        if (req.AliquotaIvaId == 0) motivi.Add(new Motivo(d.Riga, "AliquotaIvaId", "Aliquota IVA sconosciuta"));

        var percorso = CategorieImportate.Percorso(d.Categoria);
        if (ErroreCategoria(percorso) is { } errore) motivi.Add(new Motivo(d.Riga, "CategoriaId", errore));
        return motivi;
    }

    private string? ErroreCategoria(string[] percorso)
        => percorso.Length == 0 ? "Categoria: obbligatoria"
            : !CategorieImportate.Valido(percorso) ? CategorieImportate.ErrorePercorso
            : _categorie.Id(percorso) is null
                ? $"La categoria \"{string.Join(" / ", percorso)}\" non esiste: importa prima le categorie"
                : null;

    // Senza codice nel file non si riconosce nessun articolo: ogni riga è nuova, anche con la stessa descrizione.
    public IEnumerable<string> Chiavi(DatiArticolo d) => [];

    public Task<HashSet<string>> ChiaviEsistentiAsync(AllestimentiDbContext db, CancellationToken ct)
        => Task.FromResult<HashSet<string>>([]);

    public string Descrizione(DatiArticolo d) => d.Descrizione ?? "";

    public string ErroreUnicita => "Alcuni articoli sono stati creati nel frattempo: ricarica il file";

    public async Task CreaAsync(IReadOnlyList<DatiArticolo> elementi, ContestoImportazione c, CancellationToken ct)
    {
        var righe = elementi.OrderBy(d => d.Riga)
            .Select(d => (Dati: d, CategoriaId: _categorie.Id(CategorieImportate.Percorso(d.Categoria))!.Value))
            .ToList();
        // Un blocco di codici per categoria, sempre in ordine di Id: due importazioni non si bloccano a vicenda.
        var codici = new Dictionary<int, Queue<string>>();
        foreach (var gruppo in righe.GroupBy(x => x.CategoriaId).OrderBy(g => g.Key))
            codici[gruppo.Key] = new(await c.Db.AssegnaAsync(c.Ctx.AziendaId, gruppo.Key, gruppo.Count(), ct));

        foreach (var (d, categoriaId) in righe)
        {
            var req = Richiesta(d, categoriaId);
            var x = new Articolo { Codice = codici[categoriaId].Dequeue() };
            ArticoliEndpoints.Applica(x, req, req.AliquotaIvaId!.Value);
            x.Firma(c.Ctx, true);
            c.Db.Articoli.Add(x);
        }
    }
}
