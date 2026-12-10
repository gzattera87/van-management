using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita.Importazioni;

public sealed record DatiTipoAttivita(int Riga, string? Nome, decimal? TariffaOraria);
public sealed record DatiUnitaMisura(int Riga, string? Sigla, string? Descrizione);
/// <param name="UnitaMisura">Sigla: quella dell'anagrafica se riconosciuta, altrimenti il testo del file.</param>
public sealed record DatiAttrezzatura(int Riga, string? Nome, TipoCosto TipoCosto, decimal? Costo, string? UnitaMisura,
    int? UnitaMisuraId = null);
public sealed record DatiMezzo(int Riga, string? Nome, string? Targa, decimal? CostoKm);

/// <summary>Costanti e piccole funzioni condivise dai tracciati.</summary>
internal static class Formati
{
    public const string Valuta = "#,##0.00";
    public const string Valuta3 = "#,##0.000";
    public const string Testo = "@";
    public const string Si = "Sì";
    public const string No = "No";
    public static readonly string[] SiNo = [Si, No];
    public static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");

    public static bool? SiNoDi(string? scelta) => scelta is null ? null : scelta == Si;
    public static string Euro(decimal v, int decimali = 2) => v.ToString("N" + decimali, It) + " €";
    public static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    /// <summary>Chiave di confronto dei nomi: trim e minuscole ("decespugliatore " = "Decespugliatore").</summary>
    public static string Chiave(string? s) => s?.Trim().ToLowerInvariant() ?? "";
    public static IEnumerable<string> Chiavi(params string?[] chiavi) => chiavi.Where(k => k is not null)!;
    public static string[] Nomi<TEnum>() where TEnum : struct, Enum => Enum.GetNames<TEnum>();
}

public sealed class TracciatoTipiAttivita : ITracciato<DatiTipoAttivita>
{
    private static readonly TipoAttivitaValidator Validator = new();

    public string Nome => "tipi-attivita";
    public string Foglio => "Tipi di attività";
    public IReadOnlyList<ColonnaModello> Colonne { get; } =
    [
        new("Nome", "Nome", Obbligatoria: true, Larghezza: 30),
        new("TariffaOraria", "Tariffa oraria", Tipo: TipoColonna.Numero, Formato: Formati.Valuta),
    ];
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Nome: obbligatorio, al massimo 60 caratteri (es. Tosatura, Potatura).",
        "Tariffa oraria: facoltativa, in euro; se indicata prevale sul costo orario del dipendente.",
    ];

    public List<ElementoLetto<DatiTipoAttivita>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe.Select(r => new ElementoLetto<DatiTipoAttivita>(
            new DatiTipoAttivita(r.Riga, r.Testo("Nome"), r.Numero("TariffaOraria")), r.Errori))];

    public int[] Righe(DatiTipoAttivita d) => [d.Riga];

    public List<Motivo> Valida(DatiTipoAttivita d)
        => Regole.Valida(Validator, new TipoAttivitaRequest(d.Nome!, d.TariffaOraria, true), d.Riga, Colonne);

    public IEnumerable<string> Chiavi(DatiTipoAttivita d) => Formati.Chiavi(Formati.Pulito(d.Nome) is { } n ? "n:" + Formati.Chiave(n) : null);

    public async Task<HashSet<string>> ChiaviEsistentiAsync(RapportiniDbContext db, CancellationToken ct)
        => [.. (await db.TipiAttivita.Where(x => x.Attivo).Select(x => x.Nome).ToListAsync(ct)).Select(n => "n:" + Formati.Chiave(n))];

    public string Descrizione(DatiTipoAttivita d)
        => d.TariffaOraria is { } t ? $"{d.Nome} · {Formati.Euro(t)}/h" : d.Nome ?? "";

    public async Task CreaAsync(IReadOnlyList<DatiTipoAttivita> elementi, ContestoImportazione c, CancellationToken ct)
    {
        // In coda all'ordine esistente, nell'ordine del file.
        var ordine = await AnagraficheEndpoints.ProssimoOrdineAsync(c.Db.TipiAttivita, ct);
        foreach (var d in elementi)
            c.Db.TipiAttivita.Add(new TipoAttivita
            {
                Nome = d.Nome!.Trim(), TariffaOraria = d.TariffaOraria, Attivo = true, Ordine = ordine++,
            });
    }
}

public sealed class TracciatoUnitaMisura : ITracciato<DatiUnitaMisura>
{
    private static readonly UnitaMisuraValidator Validator = new();

    public string Nome => "unita-misura";
    public string Foglio => "Unità di misura";
    public IReadOnlyList<ColonnaModello> Colonne { get; } =
    [
        new("Sigla", "Sigla", Obbligatoria: true, Formato: Formati.Testo),
        new("Descrizione", "Descrizione", Larghezza: 30),
    ];
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Sigla: obbligatoria, al massimo 15 caratteri (es. pz, sacco, m³).",
        "Descrizione: facoltativa, al massimo 60 caratteri (es. metro cubo).",
        "L'unità delle ore (h) esiste già in ogni azienda.",
    ];

    public List<ElementoLetto<DatiUnitaMisura>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe.Select(r => new ElementoLetto<DatiUnitaMisura>(
            new DatiUnitaMisura(r.Riga, r.Testo("Sigla"), r.Testo("Descrizione")), r.Errori))];

    public int[] Righe(DatiUnitaMisura d) => [d.Riga];

    public List<Motivo> Valida(DatiUnitaMisura d)
        => Regole.Valida(Validator, new UnitaMisuraRequest(d.Sigla!, d.Descrizione, true), d.Riga, Colonne);

    public IEnumerable<string> Chiavi(DatiUnitaMisura d) => Formati.Chiavi(Formati.Pulito(d.Sigla) is { } s ? "s:" + Formati.Chiave(s) : null);

    public async Task<HashSet<string>> ChiaviEsistentiAsync(RapportiniDbContext db, CancellationToken ct)
        => [.. (await db.UnitaMisura.Where(x => x.Attivo).Select(x => x.Sigla).ToListAsync(ct)).Select(s => "s:" + Formati.Chiave(s))];

    public string Descrizione(DatiUnitaMisura d)
        => Formati.Pulito(d.Descrizione) is { } descrizione ? $"{d.Sigla} · {descrizione}" : d.Sigla ?? "";

    public async Task CreaAsync(IReadOnlyList<DatiUnitaMisura> elementi, ContestoImportazione c, CancellationToken ct)
    {
        var ordine = await AnagraficheEndpoints.ProssimoOrdineAsync(c.Db.UnitaMisura, ct);
        foreach (var d in elementi)
            c.Db.UnitaMisura.Add(new UnitaMisura
            {
                Sigla = d.Sigla!.Trim(), Descrizione = Formati.Pulito(d.Descrizione), Attivo = true, Ordine = ordine++,
            });
    }
}

public sealed class TracciatoAttrezzature : ITracciato<DatiAttrezzatura>
{
    private static readonly AttrezzaturaValidator Validator = new();

    // Unità attive dell'azienda senza le ore, nell'ordine dell'anagrafica (vedi PreparaAsync).
    private List<UnitaMisura> _unita = [];
    private int _oreId;

    public async Task PreparaAsync(RapportiniDbContext db, CancellationToken ct)
    {
        var attive = await db.UnitaMisura.AsNoTracking().Where(x => x.Attivo)
            .OrderBy(x => x.Ordine).ThenBy(x => x.Sigla).ToListAsync(ct);
        _oreId = attive.Single(x => x.Sistema).Id;
        _unita = [.. attive.Where(x => !x.Sistema)];
    }

    private UnitaMisura? Trova(string? sigla) => _unita.FirstOrDefault(u => Formati.Chiave(u.Sigla) == Formati.Chiave(sigla));

    public string Nome => "attrezzature";
    public string Foglio => "Attrezzature";
    public IReadOnlyList<ColonnaModello> Colonne =>
    [
        new("Nome", "Nome", Obbligatoria: true, Larghezza: 30),
        new("TipoCosto", "Tipo costo", Obbligatoria: true, Tipo: TipoColonna.Scelta, Scelte: Formati.Nomi<TipoCosto>()),
        new("Costo", "Costo", Obbligatoria: true, Tipo: TipoColonna.Numero, Formato: Formati.Valuta),
        new("UnitaMisuraId", "Unità di misura", Suggerimenti: [.. _unita.Select(u => u.Sigla)]),
    ];
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Nome: obbligatorio, al massimo 80 caratteri (attrezzatura o materiale).",
        "Tipo costo: Orario (costo per ora di utilizzo) oppure Unitario (costo per pezzo, sacco, viaggio...).",
        "Costo: obbligatorio, in euro per ora o per unità.",
        "Unità di misura: obbligatoria per i costi unitari, da scegliere tra le unità dell'azienda (menu a tendina); " +
            "se ne manca una, aggiungila prima in Anagrafiche › Unità. Per i costi orari è sempre h.",
    ];

    public List<ElementoLetto<DatiAttrezzatura>> Costruisci(IReadOnlyList<RigaLetta> righe) => [.. righe.Select(r =>
    {
        var errori = new List<Motivo>(r.Errori);
        var tipo = r.Testo("TipoCosto") is { } t ? Enum.Parse<TipoCosto>(t) : default;
        if (r.Testo("TipoCosto") is null && !r.Errori.Any(e => e.Colonna == "TipoCosto"))
            errori.Add(new Motivo(r.Riga, "TipoCosto", "Il tipo costo è obbligatorio: Orario o Unitario"));
        // Il costo orario si misura sempre in ore: l'unità indicata nel file è ignorata, come nell'app.
        var testo = r.Testo("UnitaMisuraId");
        var trovata = Trova(testo);
        var (sigla, id) = tipo == TipoCosto.Orario ? (UnitaMisura.SiglaOre, _oreId) : (trovata?.Sigla ?? testo, trovata?.Id);
        return new ElementoLetto<DatiAttrezzatura>(
            new DatiAttrezzatura(r.Riga, r.Testo("Nome"), tipo, r.Numero("Costo"), sigla, id), errori);
    })];

    public int[] Righe(DatiAttrezzatura d) => [d.Riga];

    // La sigla si risolve di nuovo qui: in conferma i dati arrivano dal client e le unità possono essere cambiate.
    public List<Motivo> Valida(DatiAttrezzatura d)
    {
        var unita = Trova(d.UnitaMisura);
        var motivi = Regole.Valida(Validator, new AttrezzaturaRequest(d.Nome!, d.TipoCosto, d.Costo, unita?.Id, true), d.Riga, Colonne);
        if (d.TipoCosto == TipoCosto.Unitario && unita is null && Formati.Pulito(d.UnitaMisura) is { } sconosciuta)
        {
            // Al posto di "obbligatoria": l'unità è indicata ma non esiste.
            motivi.RemoveAll(m => m.Colonna == "UnitaMisuraId");
            motivi.Add(new Motivo(d.Riga, "UnitaMisuraId", $"Unità di misura sconosciuta: {sconosciuta}"));
        }
        return motivi;
    }

    public IEnumerable<string> Chiavi(DatiAttrezzatura d) => Formati.Chiavi(Formati.Pulito(d.Nome) is { } n ? "n:" + Formati.Chiave(n) : null);

    public async Task<HashSet<string>> ChiaviEsistentiAsync(RapportiniDbContext db, CancellationToken ct)
        => [.. (await db.Attrezzature.Where(x => x.Attivo).Select(x => x.Nome).ToListAsync(ct)).Select(n => "n:" + Formati.Chiave(n))];

    public string Descrizione(DatiAttrezzatura d)
        => d.Costo is { } c ? $"{d.Nome} · {Formati.Euro(c)}/{d.UnitaMisura}" : d.Nome ?? "";

    public async Task CreaAsync(IReadOnlyList<DatiAttrezzatura> elementi, ContestoImportazione c, CancellationToken ct)
    {
        var ordine = await AnagraficheEndpoints.ProssimoOrdineAsync(c.Db.Attrezzature, ct);
        foreach (var d in elementi)
            c.Db.Attrezzature.Add(new Attrezzatura
            {
                Nome = d.Nome!.Trim(),
                TipoCosto = d.TipoCosto,
                Costo = d.Costo!.Value,
                UnitaMisuraId = d.TipoCosto == TipoCosto.Orario ? _oreId : Trova(d.UnitaMisura)!.Id,
                Attivo = true,
                Ordine = ordine++,
            });
    }
}

public sealed class TracciatoMezzi : ITracciato<DatiMezzo>
{
    private static readonly MezzoValidator Validator = new();

    public string Nome => "mezzi";
    public string Foglio => "Mezzi";
    public IReadOnlyList<ColonnaModello> Colonne { get; } =
    [
        new("Nome", "Nome", Obbligatoria: true, Larghezza: 30),
        new("Targa", "Targa", Formato: Formati.Testo),
        new("CostoKm", "Costo al km", Tipo: TipoColonna.Numero, Formato: Formati.Valuta3),
    ];
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Nome: obbligatorio, al massimo 60 caratteri (es. Furgone Iveco).",
        "Targa: facoltativa, al massimo 10 caratteri; spazi e minuscole sono normalizzati (ab 123 cd → AB123CD).",
        "Costo al km: facoltativo, fino a tre decimali (es. 0,350); se vuoto vale il costo al km dell'azienda.",
        "Un mezzo è già presente se ha la stessa targa di un mezzo attivo o, senza targa, lo stesso nome.",
    ];

    public List<ElementoLetto<DatiMezzo>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe.Select(r => new ElementoLetto<DatiMezzo>(
            new DatiMezzo(r.Riga, r.Testo("Nome"), MezzoValidator.NormalizzaTarga(r.Testo("Targa")), r.Numero("CostoKm")), r.Errori))];

    public int[] Righe(DatiMezzo d) => [d.Riga];

    public List<Motivo> Valida(DatiMezzo d)
        => Regole.Valida(Validator, new MezzoRequest(d.Nome!, d.Targa, d.CostoKm, true), d.Riga, Colonne);

    public IEnumerable<string> Chiavi(DatiMezzo d)
        => Formati.Chiavi(MezzoValidator.NormalizzaTarga(d.Targa) is { } t ? "t:" + t
            : Formati.Pulito(d.Nome) is { } n ? "n:" + Formati.Chiave(n) : null);

    public async Task<HashSet<string>> ChiaviEsistentiAsync(RapportiniDbContext db, CancellationToken ct)
    {
        var mezzi = await db.Mezzi.Where(x => x.Attivo).Select(x => new { x.Nome, x.Targa }).ToListAsync(ct);
        return [.. mezzi.Select(m => "n:" + Formati.Chiave(m.Nome)),
            .. mezzi.Where(m => m.Targa != null).Select(m => "t:" + MezzoValidator.NormalizzaTarga(m.Targa))];
    }

    public string Descrizione(DatiMezzo d)
        => string.Join(" · ", new[] { d.Nome, d.Targa, d.CostoKm is { } c ? Formati.Euro(c, 3) + "/km" : null }.Where(s => s is not null));

    public Task CreaAsync(IReadOnlyList<DatiMezzo> elementi, ContestoImportazione c, CancellationToken ct)
    {
        foreach (var d in elementi)
            c.Db.Mezzi.Add(new Mezzo
            {
                Nome = d.Nome!.Trim(), Targa = MezzoValidator.NormalizzaTarga(d.Targa), CostoKm = d.CostoKm, Attivo = true,
            });
        return Task.CompletedTask;
    }
}
