using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

public sealed record DatiTipoLavorazione(int Riga, string? Nome, decimal? TariffaOraria, decimal? CostoOrarioStandard,
    string? AliquotaIva);

/// <summary>Tipi di lavorazione. L'aliquota IVA è il codice di un'aliquota attiva; se vuota, la predefinita.</summary>
public sealed class TracciatoTipiLavorazione : ITracciato<DatiTipoLavorazione>
{
    private static readonly TipoLavorazioneValidator Validator = new();

    private Dictionary<string, int> _aliquote = [];
    private int _predefinita;
    private IReadOnlyList<ColonnaModello> _colonne = [];

    public string Nome => "tipi-lavorazione";
    public string Foglio => "Tipi di lavorazione";
    public IReadOnlyList<ColonnaModello> Colonne => _colonne;
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Nome: obbligatorio, al massimo 60 caratteri. Un tipo attivo con lo stesso nome non viene importato.",
        "Tariffa oraria: obbligatoria, il prezzo di vendita di un'ora di lavoro.",
        "Costo orario standard: obbligatorio, il costo di un'ora usato per preventivi e margini.",
        "Aliquota IVA: il codice di un'aliquota attiva. Se vuoto: la predefinita.",
        "I tipi nuovi vanno in fondo all'ordine esistente, nell'ordine del file.",
    ];

    public async Task PreparaAsync(AllestimentiDbContext db, CancellationToken ct)
    {
        var aliquote = await db.AliquoteIva.Where(x => x.Attivo).ToListAsync(ct);
        _aliquote = aliquote.ToDictionary(x => Formati.Chiave(x.Codice), x => x.Id);
        _predefinita = aliquote.FirstOrDefault(x => x.Predefinita)?.Id ?? 0;
        _colonne =
        [
            new("Nome", "Nome", Obbligatoria: true, Larghezza: 30),
            new("TariffaOraria", "Tariffa oraria", Obbligatoria: true, Tipo: TipoColonna.Numero, Formato: "#,##0.00"),
            new("CostoOrarioStandard", "Costo orario standard", Obbligatoria: true, Tipo: TipoColonna.Numero,
                Formato: "#,##0.00##"),
            new("AliquotaIvaId", "Aliquota IVA", Formato: Formati.Testo,
                Suggerimenti: [.. aliquote.Select(x => x.Codice)]),
        ];
    }

    public List<ElementoLetto<DatiTipoLavorazione>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe.Select(r => new ElementoLetto<DatiTipoLavorazione>(
            new DatiTipoLavorazione(r.Riga, r.Testo("Nome"), r.Numero("TariffaOraria"), r.Numero("CostoOrarioStandard"),
                r.Testo("AliquotaIvaId")),
            r.Errori))];

    public int[] Righe(DatiTipoLavorazione d) => [d.Riga];

    private int AliquotaId(DatiTipoLavorazione d)
        => Formati.Pulito(d.AliquotaIva) is { } a ? _aliquote.GetValueOrDefault(Formati.Chiave(a)) : _predefinita;

    private TipoLavorazioneRequest Richiesta(DatiTipoLavorazione d)
        => new(d.Nome!, d.TariffaOraria, d.CostoOrarioStandard, AliquotaId(d), null, true);

    public List<Motivo> Valida(DatiTipoLavorazione d)
    {
        var motivi = Regole.Valida(Validator, Richiesta(d), d.Riga, Colonne);
        if (AliquotaId(d) == 0) motivi.Add(new Motivo(d.Riga, "AliquotaIvaId", "Aliquota IVA sconosciuta"));
        return motivi;
    }

    public IEnumerable<string> Chiavi(DatiTipoLavorazione d)
        => Formati.Chiavi(Formati.Pulito(d.Nome) is { } n ? "n:" + Formati.Chiave(n) : null);

    public async Task<HashSet<string>> ChiaviEsistentiAsync(AllestimentiDbContext db, CancellationToken ct)
        => [.. (await db.TipiLavorazione.Where(x => x.Attivo).Select(x => x.Nome).ToListAsync(ct))
            .Select(n => "n:" + Formati.Chiave(n))];

    public string Descrizione(DatiTipoLavorazione d) => d.Nome ?? "";

    public string ErroreUnicita => "Alcuni tipi di lavorazione sono stati creati nel frattempo: ricarica il file";

    public async Task CreaAsync(IReadOnlyList<DatiTipoLavorazione> elementi, ContestoImportazione c, CancellationToken ct)
    {
        var ordine = (short)((await c.Db.TipiLavorazione.MaxAsync(t => (short?)t.Ordine, ct) ?? -1) + 1);
        foreach (var d in elementi)
        {
            var x = new TipoLavorazione
            {
                Nome = d.Nome!.Trim(), TariffaOraria = d.TariffaOraria!.Value, CostoOrarioStandard = d.CostoOrarioStandard!.Value,
                AliquotaIvaId = AliquotaId(d), Ordine = ordine++, Attivo = true,
            };
            x.Firma(c.Ctx, true);
            c.Db.TipiLavorazione.Add(x);
        }
    }
}
