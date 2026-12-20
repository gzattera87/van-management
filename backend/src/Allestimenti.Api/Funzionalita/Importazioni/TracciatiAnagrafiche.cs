using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

public sealed record DatiUnitaMisura(int Riga, string? Sigla, string? Descrizione, decimal? Decimali);

/// <summary>Costanti e piccole funzioni condivise dai tracciati.</summary>
internal static class Formati
{
    public const string Testo = "@";
    public const string Si = "Sì";
    public const string No = "No";
    public static readonly string[] SiNo = [Si, No];
    public static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");

    public static bool? SiNoDi(string? scelta) => scelta is null ? null : scelta == Si;
    public static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    /// <summary>Chiave di confronto dei testi: trim e minuscole ("PZ " = "pz").</summary>
    public static string Chiave(string? s) => s?.Trim().ToLowerInvariant() ?? "";
    public static IEnumerable<string> Chiavi(params string?[] chiavi) => chiavi.Where(k => k is not null)!;
    public static string[] Nomi<TEnum>() where TEnum : struct, Enum => Enum.GetNames<TEnum>();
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
        new("Decimali", "Decimali", Tipo: TipoColonna.Numero, Formato: "0"),
    ];
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Sigla: obbligatoria, al massimo 15 caratteri (es. pz, m², rotolo).",
        "Descrizione: facoltativa, al massimo 60 caratteri (es. metro quadrato).",
        "Decimali: cifre decimali ammesse nelle quantità, da 0 a 3. Se vuoto: 0.",
        "L'unità delle ore (h) esiste già in ogni azienda.",
    ];

    public List<ElementoLetto<DatiUnitaMisura>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe.Select(r => new ElementoLetto<DatiUnitaMisura>(
            new DatiUnitaMisura(r.Riga, r.Testo("Sigla"), r.Testo("Descrizione"), r.Numero("Decimali")), r.Errori))];

    public int[] Righe(DatiUnitaMisura d) => [d.Riga];

    public List<Motivo> Valida(DatiUnitaMisura d)
    {
        var motivi = Regole.Valida(Validator, new UnitaMisuraRequest(d.Sigla!, d.Descrizione, true), d.Riga, Colonne);
        if (d.Decimali is { } n && (n != Math.Floor(n) || n is < 0 or > 3))
            motivi.Add(new Motivo(d.Riga, "Decimali", "Decimali: un numero intero da 0 a 3"));
        return motivi;
    }

    public IEnumerable<string> Chiavi(DatiUnitaMisura d) => Formati.Chiavi(Formati.Pulito(d.Sigla) is { } s ? "s:" + Formati.Chiave(s) : null);

    public async Task<HashSet<string>> ChiaviEsistentiAsync(AllestimentiDbContext db, CancellationToken ct)
        => [.. (await db.UnitaMisura.Where(x => x.Attivo).Select(x => x.Sigla).ToListAsync(ct)).Select(s => "s:" + Formati.Chiave(s))];

    public string Descrizione(DatiUnitaMisura d)
        => Formati.Pulito(d.Descrizione) is { } descrizione ? $"{d.Sigla} · {descrizione}" : d.Sigla ?? "";

    public async Task CreaAsync(IReadOnlyList<DatiUnitaMisura> elementi, ContestoImportazione c, CancellationToken ct)
    {
        // In coda all'ordine esistente, nell'ordine del file.
        var ordine = await UnitaMisuraEndpoints.ProssimoOrdineAsync(c.Db, ct);
        foreach (var d in elementi)
            c.Db.UnitaMisura.Add(new UnitaMisura
            {
                Sigla = d.Sigla!.Trim(), Descrizione = Formati.Pulito(d.Descrizione), Decimali = (short)(d.Decimali ?? 0),
                Attivo = true, Ordine = ordine++,
            });
    }
}
