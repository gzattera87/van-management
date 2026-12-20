using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

public sealed record DatiArticolo(int Riga, string? Codice, string? Descrizione, string? DescrizioneEstesa, string? Tipo,
    string? Categoria, string? Unita, decimal? PrezzoListino, decimal? Costo, string? AliquotaIva, decimal? PesoKg,
    string? CodiceBarre, string? GestitoAMagazzino, decimal? ScortaMinima);

/// <summary>
/// Articoli, di norma ricopiati dall'esportazione di Odoo. Le categorie mancanti si creano alla conferma; le unità
/// mancanti sono un errore.
/// </summary>
public sealed class TracciatoArticoli : ITracciato<DatiArticolo>
{
    private const string UnitaSconosciuta = "Unità di misura sconosciuta";
    private static readonly ArticoloValidator Validator = new();

    private Dictionary<string, int> _unita = [];
    private Dictionary<string, int> _aliquote = [];
    private int _predefinita;
    /// <summary>Categorie attive per "nome" o "superiore/nome", in minuscolo.</summary>
    private Dictionary<string, int> _categorie = [];
    private IReadOnlyList<ColonnaModello> _colonne = [];

    public string Nome => "articoli";
    public string Foglio => "Articoli";
    public IReadOnlyList<ColonnaModello> Colonne => _colonne;
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Codice: obbligatorio, al massimo 30 caratteri. Un codice già presente non viene importato.",
        "Descrizione: obbligatoria, al massimo 200 caratteri.",
        "Tipo: Materiale, Servizio o Assieme. Se vuoto: Materiale.",
        "Categoria: facoltativa; per una sottocategoria scrivi \"Categoria / Sottocategoria\". Quelle mancanti vengono create.",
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
        var categorie = await db.CategorieArticolo.Where(x => x.Attivo).ToListAsync(ct);
        _unita = unita.ToDictionary(x => Formati.Chiave(x.Sigla), x => x.Id);
        _aliquote = aliquote.ToDictionary(x => Formati.Chiave(x.Codice), x => x.Id);
        _predefinita = aliquote.FirstOrDefault(x => x.Predefinita)?.Id ?? 0;
        var nomi = categorie.ToDictionary(x => x.Id, x => x.Nome);
        _categorie = categorie.ToDictionary(
            x => Formati.Chiave(x.CategoriaPadreId is { } p ? $"{nomi[p]}/{x.Nome}" : x.Nome), x => x.Id);
        _colonne =
        [
            new("Codice", "Codice", Obbligatoria: true, Formato: Formati.Testo),
            new("Descrizione", "Descrizione", Obbligatoria: true, Larghezza: 40),
            new("Tipo", "Tipo", Tipo: TipoColonna.Scelta, Scelte: Formati.Nomi<TipoArticolo>()),
            new("CategoriaId", "Categoria", Larghezza: 30),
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
            new DatiArticolo(r.Riga, r.Testo("Codice"), r.Testo("Descrizione"), r.Testo("DescrizioneEstesa"),
                r.Testo("Tipo"), r.Testo("CategoriaId"), r.Testo("UnitaMisuraId"), r.Numero("PrezzoListino"),
                r.Numero("Costo"), r.Testo("AliquotaIvaId"), r.Numero("PesoKg"), r.Testo("CodiceBarre"),
                r.Testo("GestitoAMagazzino"), r.Numero("ScortaMinima")),
            r.Errori))];

    public int[] Righe(DatiArticolo d) => [d.Riga];

    /// <summary>Parti del percorso "Categoria / Sottocategoria"; vuoto se la cella è vuota.</summary>
    private static string[] Percorso(string? categoria)
        => Formati.Pulito(categoria) is { } c ? [.. c.Split('/').Select(p => p.Trim())] : [];

    private ArticoloRequest Richiesta(DatiArticolo d, int? categoriaId) => new(
        d.Codice!, d.Descrizione!, d.DescrizioneEstesa,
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

        var percorso = Percorso(d.Categoria);
        if (percorso.Length > 2 || percorso.Any(p => p.Length is 0 or > 60))
            motivi.Add(new Motivo(d.Riga, "CategoriaId",
                "Categoria: al massimo due livelli (\"Categoria / Sottocategoria\") di 60 caratteri ciascuno"));
        return motivi;
    }

    public string? Avviso(DatiArticolo d)
    {
        var percorso = Percorso(d.Categoria);
        return percorso.Length > 0 && !_categorie.ContainsKey(Formati.Chiave(string.Join('/', percorso)))
            ? $"La categoria \"{string.Join(" / ", percorso)}\" verrà creata"
            : null;
    }

    public IEnumerable<string> Chiavi(DatiArticolo d)
        => Formati.Chiavi(Formati.Pulito(d.Codice) is { } c ? "c:" + Formati.Chiave(c) : null);

    public async Task<HashSet<string>> ChiaviEsistentiAsync(AllestimentiDbContext db, CancellationToken ct)
        => [.. (await db.Articoli.Select(x => x.Codice).ToListAsync(ct)).Select(c => "c:" + Formati.Chiave(c))];

    public string Descrizione(DatiArticolo d) => $"{d.Codice} · {d.Descrizione}";

    public string ErroreUnicita => "Alcuni articoli o categorie sono stati creati nel frattempo: ricarica il file";

    public async Task CreaAsync(IReadOnlyList<DatiArticolo> elementi, ContestoImportazione c, CancellationToken ct)
    {
        var ordine = await CategorieArticoloEndpoints.ProssimoOrdineAsync(c.Db, ct);

        // Ogni categoria mancante si crea una volta sola; il salvataggio intermedio sta nella transazione del motore.
        async Task<int> CategoriaAsync(string nome, int? padreId, string chiave)
        {
            if (_categorie.TryGetValue(chiave, out var id)) return id;
            var nuova = new CategoriaArticolo { Nome = nome, CategoriaPadreId = padreId, Ordine = ordine++ };
            nuova.Firma(c.Ctx, true);
            c.Db.CategorieArticolo.Add(nuova);
            await c.Db.SaveChangesAsync(ct);
            return _categorie[chiave] = nuova.Id;
        }

        foreach (var d in elementi)
        {
            var percorso = Percorso(d.Categoria);
            int? categoriaId = null;
            for (var i = 0; i < percorso.Length; i++)
                categoriaId = await CategoriaAsync(percorso[i], categoriaId,
                    Formati.Chiave(string.Join('/', percorso.Take(i + 1))));

            var req = Richiesta(d, categoriaId);
            var x = new Articolo();
            ArticoliEndpoints.Applica(x, req, req.AliquotaIvaId!.Value);
            x.Firma(c.Ctx, true);
            c.Db.Articoli.Add(x);
        }
    }
}
