using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

public sealed record DatiSoggetto(int Riga, string? Forma, string? Denominazione, string? Nome, string? Cognome,
    string? PartitaIva, string? IdPaese, string? CodiceFiscale, string? CodiceSdi, string? Pec, string? Email,
    string? Telefono, string? Via, string? Cap, string? Comune, string? Provincia, string? Origine, string? Note);

/// <summary>
/// Clienti o fornitori, una riga ciascuno. Chi è già presente senza il ruolo del file (riconosciuto da partita IVA,
/// codice fiscale o denominazione) non si duplica: gli si aggiunge il ruolo, senza toccarne i dati.
/// </summary>
public sealed class TracciatoSoggetti(bool fornitori) : ITracciato<DatiSoggetto>
{
    private static readonly SoggettoValidator Validator = new();

    private sealed record Esistente(int Id, string NomeCompleto, string IdPaese, string? PartitaIva, string? CodiceFiscale,
        bool Fornitore, StatoCliente? StatoCliente, bool Attivo);

    private List<Esistente> _esistenti = [];

    public string Nome => fornitori ? "fornitori" : "clienti";
    public string Foglio => fornitori ? "Fornitori" : "Clienti";

    public IReadOnlyList<ColonnaModello> Colonne { get; } =
    [
        new("Forma", "Forma", Tipo: TipoColonna.Scelta, Scelte: Formati.Nomi<FormaSoggetto>()),
        new("Denominazione", "Denominazione", Larghezza: 30),
        new("Nome", "Nome"),
        new("Cognome", "Cognome"),
        new("PartitaIva", "Partita IVA", Formato: Formati.Testo, Cifre: 11),
        new("IdPaese", "Paese", Larghezza: 8),
        new("CodiceFiscale", "Codice fiscale", Formato: Formati.Testo, Cifre: 11),
        new("CodiceSdi", "Codice SDI", Formato: Formati.Testo),
        new("Pec", "PEC", Larghezza: 26),
        new("Email", "Email", Larghezza: 26),
        new("Telefono", "Telefono", Formato: Formati.Testo),
        new("Via", "Via", Larghezza: 30),
        new("Cap", "CAP", Formato: Formati.Testo, Cifre: 5, Larghezza: 8),
        new("Comune", "Comune", Larghezza: 22),
        new("Provincia", "Provincia", Larghezza: 10),
        new("Origine", "Origine"),
        new("Note", "Note", Larghezza: 30),
    ];

    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Una riga per ogni soggetto.",
        "Forma: Privato, Azienda o Ente. Se vuota: Azienda se c'è la denominazione, altrimenti Privato.",
        "Aziende ed enti: compila Denominazione. Privati: compila Nome e Cognome (ne basta uno).",
        "Partita IVA: 11 cifre per l'Italia. Paese: sigla di 2 lettere, se vuoto IT.",
        "Codice fiscale: 16 caratteri (persone) o 11 cifre. Codice SDI: 7 caratteri.",
        "CAP: 5 cifre. Provincia: sigla di 2 lettere.",
        "Chi è già presente (stessa partita IVA, stesso codice fiscale o stessa denominazione) non viene duplicato.",
        "Se è presente con un altro ruolo, gli si aggiunge questo ruolo: i dati già registrati non cambiano.",
    ];

    public async Task PreparaAsync(AllestimentiDbContext db, CancellationToken ct)
        => _esistenti = await db.Soggetti.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new Esistente(x.Id, x.NomeCompleto, x.IdPaese, x.PartitaIva, x.CodiceFiscale, x.Fornitore,
                x.StatoCliente, x.Attivo))
            .ToListAsync(ct);

    public List<ElementoLetto<DatiSoggetto>> Costruisci(IReadOnlyList<RigaLetta> righe)
        => [.. righe.Select(r => new ElementoLetto<DatiSoggetto>(
            new DatiSoggetto(r.Riga, r.Testo("Forma"), r.Testo("Denominazione"), r.Testo("Nome"), r.Testo("Cognome"),
                r.Testo("PartitaIva"), r.Testo("IdPaese"), r.Testo("CodiceFiscale"), r.Testo("CodiceSdi"), r.Testo("Pec"),
                r.Testo("Email"), r.Testo("Telefono"), r.Testo("Via"), r.Testo("Cap"), r.Testo("Comune"),
                r.Testo("Provincia"), r.Testo("Origine"), r.Testo("Note")),
            r.Errori))];

    public int[] Righe(DatiSoggetto d) => [d.Riga];

    private SoggettoRequest Richiesta(DatiSoggetto d)
    {
        var forma = d.Forma is null
            ? Formati.Pulito(d.Denominazione) is null ? FormaSoggetto.Privato : FormaSoggetto.Azienda
            : Enum.TryParse<FormaSoggetto>(d.Forma, out var f) ? f : default;
        return new SoggettoRequest(forma, fornitori ? null : StatoCliente.Cliente, fornitori, d.Denominazione, d.Nome,
            d.Cognome, d.PartitaIva, d.IdPaese, d.CodiceFiscale, d.CodiceSdi, d.Pec, d.Email, d.Telefono, d.Via, d.Cap,
            d.Comune, d.Provincia, Origine: d.Origine, Note: d.Note, Attivo: true);
    }

    public List<Motivo> Valida(DatiSoggetto d) => Regole.Valida(Validator, Richiesta(d), d.Riga, Colonne);

    private static string? ChiaveIva(string paese, string? partitaIva) => partitaIva is null ? null : $"p:{paese}:{partitaIva}";
    private static string? ChiaveCodice(string? codice) => codice is null ? null : "c:" + codice;
    private static string? ChiaveNome(string? nome) => Formati.Pulito(nome) is { } n ? "n:" + Formati.Chiave(n) : null;

    /// <summary>Come sarà il nome completo una volta salvato.</summary>
    private string NomeDi(DatiSoggetto d)
    {
        var req = Richiesta(d);
        return req.Forma == FormaSoggetto.Privato
            ? $"{d.Cognome?.Trim()} {d.Nome?.Trim()}".Trim()
            : d.Denominazione?.Trim() ?? "";
    }

    public IEnumerable<string> Chiavi(DatiSoggetto d)
    {
        var req = Richiesta(d);
        return Formati.Chiavi(ChiaveIva(req.Paese, req.PartitaIvaPulita), ChiaveCodice(req.CodiceFiscalePulito),
            ChiaveNome(NomeDi(d)));
    }

    private bool HaIlRuolo(Esistente e) => fornitori ? e.Fornitore : e.StatoCliente == StatoCliente.Cliente;

    // Solo chi ha già il ruolo è "già presente" (anche se disattivato); gli altri lo ricevono.
    public async Task<HashSet<string>> ChiaviEsistentiAsync(AllestimentiDbContext db, CancellationToken ct)
    {
        await PreparaAsync(db, ct);
        return [.. _esistenti.Where(HaIlRuolo).SelectMany(e => Formati.Chiavi(
            ChiaveIva(e.IdPaese, e.PartitaIva), ChiaveCodice(e.CodiceFiscale), ChiaveNome(e.NomeCompleto)))];
    }

    /// <summary>
    /// Il soggetto a cui aggiungere il ruolo: per partita IVA, poi codice fiscale, poi denominazione. Con lo stesso nome
    /// ma dati fiscali diversi è un altro soggetto.
    /// </summary>
    private Esistente? Corrispondente(DatiSoggetto d)
    {
        var req = Richiesta(d);
        var (paese, iva, codice) = (req.Paese, req.PartitaIvaPulita, req.CodiceFiscalePulito);
        var nome = ChiaveNome(NomeDi(d));
        return _esistenti.FirstOrDefault(e => iva is not null && e.IdPaese == paese && e.PartitaIva == iva)
            ?? _esistenti.FirstOrDefault(e => codice is not null && e.CodiceFiscale == codice)
            ?? _esistenti.FirstOrDefault(e => nome is not null && ChiaveNome(e.NomeCompleto) == nome
                && (iva is null || e.PartitaIva is null) && (codice is null || e.CodiceFiscale is null));
    }

    public string? Avviso(DatiSoggetto d)
    {
        if (Corrispondente(d) is not { } e) return null;
        var effetto = fornitori ? "gli si aggiunge il ruolo Fornitore" : "diventa cliente";
        return $"\"{e.NomeCompleto}\" è già presente: {effetto}" + (e.Attivo ? "" : " e torna attivo");
    }

    public string Descrizione(DatiSoggetto d)
        => string.Join(" · ", new[] { NomeDi(d), d.PartitaIva ?? d.CodiceFiscale, d.Comune }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

    public string ErroreUnicita => "Alcuni soggetti sono stati creati nel frattempo: ricarica il file";

    public async Task CreaAsync(IReadOnlyList<DatiSoggetto> elementi, ContestoImportazione c, CancellationToken ct)
    {
        foreach (var d in elementi)
        {
            if (Corrispondente(d) is { } esistente)
            {
                var x = await c.Db.Soggetti.FirstAsync(s => s.Id == esistente.Id, ct);
                if (fornitori) x.Fornitore = true;
                else x.StatoCliente = StatoCliente.Cliente;
                x.Attivo = true;
                x.Firma(c.Ctx, false);
            }
            else
            {
                var x = new Soggetto();
                SoggettiEndpoints.Applica(x, Richiesta(d));
                x.Firma(c.Ctx, true);
                c.Db.Soggetti.Add(x);
            }
        }
    }
}
