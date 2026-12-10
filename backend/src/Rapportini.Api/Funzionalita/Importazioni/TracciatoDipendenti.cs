using Microsoft.EntityFrameworkCore;
using Rapportini.Api.Auth;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita.Importazioni;

public sealed record DatiDipendente(int Riga, string? Nome, string? Cognome, string? Email, RuoloDipendente Ruolo,
    bool RegistraOre, decimal? CostoOrario, decimal? CostoInternoOrario);

public sealed class TracciatoDipendenti : ITracciato<DatiDipendente>
{
    private static readonly DipendenteValidator Validator = new();

    public string Nome => "dipendenti";
    public string Foglio => "Dipendenti";
    public string ErroreUnicita => "Email già usata da un altro dipendente dell'azienda: ricarica il file";
    public IReadOnlyList<ColonnaModello> Colonne { get; } =
    [
        new("Nome", "Nome", Obbligatoria: true),
        new("Cognome", "Cognome", Obbligatoria: true),
        new("Email", "Email", Obbligatoria: true, Larghezza: 30),
        new("Ruolo", "Ruolo", Tipo: TipoColonna.Scelta, Scelte: Formati.Nomi<RuoloDipendente>()),
        new("RegistraOre", "Registra ore", Tipo: TipoColonna.Scelta, Scelte: Formati.SiNo),
        new("CostoOrario", "Costo orario", Tipo: TipoColonna.Numero, Formato: Formati.Valuta),
        new("CostoInternoOrario", "Costo interno orario", Tipo: TipoColonna.Numero, Formato: Formati.Valuta, Larghezza: 22),
    ];
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Nome e Cognome: obbligatori, al massimo 60 caratteri.",
        "Email: obbligatoria; è l'account con cui il dipendente accede all'app (Google o email e password).",
        "Ruolo: Amministratore (vede e modifica tutto) oppure Operatore (registra i propri interventi). Se vuoto: Operatore.",
        "Registra ore: Sì oppure No. Se vuoto: Sì.",
        "Costo orario: tariffa addebitata al cliente per un'ora di lavoro; obbligatoria per chi registra le ore.",
        "Costo interno orario: facoltativo, serve solo per la marginalità.",
        "Un dipendente con la stessa email, anche disattivato, è già presente e non viene importato.",
    ];

    public List<ElementoLetto<DatiDipendente>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe.Select(r => new ElementoLetto<DatiDipendente>(new DatiDipendente(
            r.Riga, r.Testo("Nome"), r.Testo("Cognome"), r.Testo("Email")?.ToLowerInvariant(),
            r.Testo("Ruolo") is { } ruolo ? Enum.Parse<RuoloDipendente>(ruolo) : RuoloDipendente.Operatore,
            Formati.SiNoDi(r.Testo("RegistraOre")) ?? true,
            r.Numero("CostoOrario"), r.Numero("CostoInternoOrario")), r.Errori))];

    public int[] Righe(DatiDipendente d) => [d.Riga];

    public List<Motivo> Valida(DatiDipendente d) => Regole.Valida(Validator, Request(d), d.Riga, Colonne);

    private static DipendenteRequest Request(DatiDipendente d)
        => new(d.Nome!, d.Cognome!, d.Email!, d.Ruolo, d.RegistraOre, d.CostoOrario, d.CostoInternoOrario);

    public IEnumerable<string> Chiavi(DatiDipendente d) => Formati.Chiavi(Formati.Pulito(d.Email) is { } e ? "e:" + Formati.Chiave(e) : null);

    // Anche i disattivati: l'email è unica per azienda (indice UNIQUE).
    public async Task<HashSet<string>> ChiaviEsistentiAsync(RapportiniDbContext db, CancellationToken ct)
        => [.. (await db.Dipendenti.Select(x => x.Email).ToListAsync(ct)).Select(e => "e:" + Formati.Chiave(e))];

    public string Descrizione(DatiDipendente d) => $"{d.Cognome} {d.Nome} · {d.Email} · {d.Ruolo}";

    public async Task CreaAsync(IReadOnlyList<DatiDipendente> elementi, ContestoImportazione c, CancellationToken ct)
    {
        foreach (var dati in elementi)
        {
            var d = new Dipendente { Email = dati.Email!.Trim().ToLowerInvariant(), ModificatoDaId = c.Ctx.DipendenteId };
            DipendentiEndpoints.Applica(d, Request(dati));
            await DipendentiEndpoints.CollegaAsync(d, c.Db, ct);
            c.Db.Dipendenti.Add(d);
        }
    }

    public void DopoConferma(ContestoImportazione c) => c.Servizi.GetRequiredService<CacheAccessi>().InvalidaAzienda(c.Ctx.AziendaId);
}
