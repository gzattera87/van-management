using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

public sealed record DatiGiacenza(int Riga, string? Codice, decimal? Quantita, decimal? Costo);

/// <summary>Inventario iniziale e periodico: le quantità contate diventano carichi iniziali o rettifiche.</summary>
public sealed class TracciatoGiacenze(TimeProvider clock) : ITracciato<DatiGiacenza>
{
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");

    private sealed record Voce(int Id, string Codice, string Descrizione, decimal Giacenza, bool HaMovimenti);

    private Dictionary<string, Voce> _articoli = [];

    public string Nome => "giacenze";
    public string Foglio => "Giacenze";

    public IReadOnlyList<ColonnaModello> Colonne { get; } =
    [
        new("Codice", "Codice", Obbligatoria: true, Formato: Formati.Testo),
        new("Descrizione", "Descrizione", Larghezza: 40),
        new("Giacenza", "Giacenza attuale", Tipo: TipoColonna.Numero, Formato: "0.###"),
        new("Quantita", "Quantità contata", Obbligatoria: true, Tipo: TipoColonna.Numero, Formato: "0.###"),
        new("Costo", "Costo unitario", Tipo: TipoColonna.Numero, Formato: "#,##0.00##"),
    ];

    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Il modello elenca gli articoli gestiti a magazzino con la giacenza attuale.",
        "Quantità contata: quella a scaffale. Le righe lasciate vuote non cambiano nulla.",
        "Descrizione e giacenza attuale sono solo informative.",
        "Costo unitario: facoltativo, serve solo al primo inventario; se vuoto si usa il costo dell'articolo.",
    ];

    public IEnumerable<object?[]> RigheIniziali => _articoli.Values.OrderBy(a => a.Codice, StringComparer.OrdinalIgnoreCase)
        .Select(a => new object?[] { a.Codice, a.Descrizione, a.Giacenza, null, null });

    public async Task PreparaAsync(AllestimentiDbContext db, CancellationToken ct)
    {
        var voci = await db.Articoli.AsNoTracking().Where(a => a.GestitoAMagazzino && a.Attivo)
            .Select(a => new Voce(a.Id, a.Codice, a.Descrizione,
                db.SaldiMagazzino.Where(s => s.ArticoloId == a.Id).Select(s => (decimal?)s.Giacenza).FirstOrDefault() ?? 0,
                db.MovimentiMagazzino.Any(m => m.ArticoloId == a.Id)))
            .ToListAsync(ct);
        _articoli = voci.ToDictionary(v => Formati.Chiave(v.Codice));
    }

    public List<ElementoLetto<DatiGiacenza>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe
            // Le righe del modello non contate si saltano; un numero illeggibile resta, per segnalarlo.
            .Where(r => r.Numero("Quantita") is not null || r.Errori.Count > 0)
            .Select(r => new ElementoLetto<DatiGiacenza>(
                new DatiGiacenza(r.Riga, r.Testo("Codice"), r.Numero("Quantita"), r.Numero("Costo")), r.Errori))];

    public int[] Righe(DatiGiacenza d) => [d.Riga];

    private Voce? Trova(DatiGiacenza d)
        => Formati.Pulito(d.Codice) is { } c ? _articoli.GetValueOrDefault(Formati.Chiave(c)) : null;

    public List<Motivo> Valida(DatiGiacenza d)
    {
        var motivi = new List<Motivo>();
        if (Trova(d) is null)
            motivi.Add(new Motivo(d.Riga, "Codice", "Codice sconosciuto o articolo non gestito a magazzino"));
        if (d.Quantita is not { } q)
            motivi.Add(new Motivo(d.Riga, "Quantita", "Indica la quantità contata"));
        else if (q < 0 || q > 9_999_999.999m || decimal.Round(q, 3) != q)
            motivi.Add(new Motivo(d.Riga, "Quantita", "Quantità contata: un numero non negativo con al massimo 3 decimali"));
        if (d.Costo is { } costo && (costo < 0 || costo > 99_999_999.9999m || decimal.Round(costo, 4) != costo))
            motivi.Add(new Motivo(d.Riga, "Costo", "Costo unitario: un numero non negativo con al massimo 4 decimali"));
        return motivi;
    }

    private static string Numero(decimal v) => v.ToString("0.###", It);

    // La seconda chiave riconosce le righe che non cambiano nulla: coincide con la giacenza attuale.
    public IEnumerable<string> Chiavi(DatiGiacenza d)
        => Formati.Pulito(d.Codice) is { } c
            ? ["c:" + Formati.Chiave(c), d.Quantita is { } q ? $"q:{Formati.Chiave(c)}:{Numero(q)}" : ""]
            : [];

    public Task<HashSet<string>> ChiaviEsistentiAsync(AllestimentiDbContext db, CancellationToken ct)
        => Task.FromResult(_articoli.Select(a => $"q:{a.Key}:{Numero(a.Value.Giacenza)}").ToHashSet());

    public string MotivoGiaPresente => "La giacenza è già quella contata";

    public string Descrizione(DatiGiacenza d)
    {
        if (Trova(d) is not { } a || d.Quantita is not { } q) return d.Codice ?? "";
        var differenza = q - a.Giacenza;
        return $"{a.Codice} · {a.Descrizione}: contata {Numero(q)}, "
            + (differenza == 0 ? "invariata" : $"differenza {(differenza > 0 ? "+" : "")}{Numero(differenza)}");
    }

    public string? Avviso(DatiGiacenza d)
        => Trova(d) is { HaMovimenti: false } ? "Carico \"Inventario iniziale\"" : null;

    public string ErroreUnicita => "Le giacenze sono cambiate nel frattempo: ricarica il file";

    public async Task CreaAsync(IReadOnlyList<DatiGiacenza> elementi, ContestoImportazione c, CancellationToken ct)
    {
        var registro = new RegistroMagazzino(c.Db, c.Ctx);
        var oggi = await c.Db.OggiAsync(c.Ctx.AziendaId, clock, ct);
        foreach (var (voce, d) in elementi.Select(d => (Trova(d)!, d)).OrderBy(x => x.Item1.Id))
            await registro.ContaAsync(voce.Id, d.Quantita!.Value, d.Costo, oggi, ct);
    }
}
