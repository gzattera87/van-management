using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

public sealed record DatiAliquotaIva(int Riga, string? Codice, string? Descrizione, decimal? Percentuale, string? Natura,
    string? RiferimentoNormativo);

/// <summary>Aliquote IVA. Le importate non sono mai predefinite: la predefinita si cambia dall'app.</summary>
public sealed class TracciatoAliquoteIva : ITracciato<DatiAliquotaIva>
{
    private static readonly AliquotaIvaValidator Validator = new();

    public string Nome => "aliquote-iva";
    public string Foglio => "Aliquote IVA";
    public IReadOnlyList<ColonnaModello> Colonne { get; } =
    [
        new("Codice", "Codice", Obbligatoria: true, Formato: Formati.Testo),
        new("Descrizione", "Descrizione", Obbligatoria: true, Larghezza: 30),
        new("Percentuale", "Percentuale", Obbligatoria: true, Tipo: TipoColonna.Numero, Formato: "0.##"),
        new("Natura", "Natura", Formato: Formati.Testo, Suggerimenti: NatureIva.Ammesse),
        new("RiferimentoNormativo", "Riferimento normativo", Larghezza: 40),
    ];
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Codice: obbligatorio, al massimo 10 caratteri. Un'aliquota attiva con lo stesso codice non viene importata.",
        "Descrizione: obbligatoria, al massimo 60 caratteri.",
        "Percentuale: obbligatoria, da 0 a 100.",
        "Natura e Riferimento normativo: obbligatori con percentuale 0 (natura: N1, N2.1, N3.2, ...); vuoti altrimenti.",
        "Le aliquote importate non sono predefinite: la predefinita si sceglie dall'app.",
    ];

    public List<ElementoLetto<DatiAliquotaIva>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe.Select(r => new ElementoLetto<DatiAliquotaIva>(
            new DatiAliquotaIva(r.Riga, r.Testo("Codice"), r.Testo("Descrizione"), r.Numero("Percentuale"), r.Testo("Natura"),
                r.Testo("RiferimentoNormativo")),
            r.Errori))];

    public int[] Righe(DatiAliquotaIva d) => [d.Riga];

    public List<Motivo> Valida(DatiAliquotaIva d)
        => Regole.Valida(Validator,
            new AliquotaIvaRequest(d.Codice!, d.Descrizione!, d.Percentuale, d.Natura, d.RiferimentoNormativo, false, true),
            d.Riga, Colonne);

    public IEnumerable<string> Chiavi(DatiAliquotaIva d)
        => Formati.Chiavi(Formati.Pulito(d.Codice) is { } c ? "c:" + Formati.Chiave(c) : null);

    public async Task<HashSet<string>> ChiaviEsistentiAsync(AllestimentiDbContext db, CancellationToken ct)
        => [.. (await db.AliquoteIva.Where(x => x.Attivo).Select(x => x.Codice).ToListAsync(ct))
            .Select(c => "c:" + Formati.Chiave(c))];

    public string Descrizione(DatiAliquotaIva d) => $"{d.Codice} · {d.Descrizione}";

    public string ErroreUnicita => "Alcune aliquote IVA sono state create nel frattempo: ricarica il file";

    public Task CreaAsync(IReadOnlyList<DatiAliquotaIva> elementi, ContestoImportazione c, CancellationToken ct)
    {
        foreach (var d in elementi)
        {
            var x = new AliquotaIva
            {
                Codice = d.Codice!.Trim(), Descrizione = d.Descrizione!.Trim(), Percentuale = d.Percentuale!.Value,
                Natura = Formati.Pulito(d.Natura)?.ToUpperInvariant(), RiferimentoNormativo = Formati.Pulito(d.RiferimentoNormativo),
                Predefinita = false, Attivo = true,
            };
            x.Firma(c.Ctx, true);
            c.Db.AliquoteIva.Add(x);
        }
        return Task.CompletedTask;
    }
}
