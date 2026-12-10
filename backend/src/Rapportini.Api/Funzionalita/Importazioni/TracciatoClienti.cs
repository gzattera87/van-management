using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita.Importazioni;

public sealed record DatiIndirizzo(int Riga, string? Etichetta, string? Via, string? Cap, string? Comune, string? Provincia,
    string? NoteAccesso);

public sealed record DatiCliente(int[] Righe, TipoCliente Tipo, string? Nome, string? PartitaIva, string? CodiceFiscale,
    string? CodiceSdi, string? Pec, string? Email, string? Telefono, string? Note, bool AddebitaTrasferta,
    List<DatiIndirizzo> Indirizzi);

/// <summary>
/// Una riga per indirizzo: le righe con lo stesso nome (senza maiuscole, accenti e spazi ai bordi) sono un cliente solo,
/// con i dati della prima riga; il primo indirizzo è il predefinito.
/// </summary>
public sealed class TracciatoClienti : ITracciato<DatiCliente>
{
    private static readonly ClienteValidator Validator = new();
    private static readonly IndirizzoValidator ValidatorIndirizzo = new();

    /// <summary>Colonne con i dati del cliente: nelle righe successive alla prima devono essere vuote o uguali.</summary>
    private static readonly string[] CampiCliente =
        ["Tipo", "PartitaIva", "CodiceFiscale", "CodiceSdi", "Pec", "Email", "Telefono", "AddebitaTrasferta", "Note"];

    public string Nome => "clienti";
    public string Foglio => "Clienti";
    public IReadOnlyList<ColonnaModello> Colonne { get; } =
    [
        new("Nome", "Nome", Obbligatoria: true, Larghezza: 30),
        new("Tipo", "Tipo", Tipo: TipoColonna.Scelta, Scelte: Formati.Nomi<TipoCliente>()),
        new("PartitaIva", "Partita IVA", Formato: Formati.Testo, Cifre: 11),
        new("CodiceFiscale", "Codice fiscale", Formato: Formati.Testo, Cifre: 11),
        new("CodiceSdi", "Codice SDI", Formato: Formati.Testo),
        new("Pec", "PEC", Larghezza: 26),
        new("Email", "Email", Larghezza: 26),
        new("Telefono", "Telefono", Formato: Formati.Testo),
        new("AddebitaTrasferta", "Addebita trasferta", Tipo: TipoColonna.Scelta, Scelte: Formati.SiNo),
        new("Note", "Note", Larghezza: 30),
        new("Etichetta", "Etichetta indirizzo"),
        new("Via", "Via", Obbligatoria: true, Larghezza: 30),
        new("Cap", "CAP", Obbligatoria: true, Formato: Formati.Testo, Cifre: 5, Larghezza: 8),
        new("Comune", "Comune", Obbligatoria: true, Larghezza: 22),
        new("Provincia", "Provincia", Obbligatoria: true, Larghezza: 10),
        new("NoteAccesso", "Note accesso", Larghezza: 30),
    ];
    public IReadOnlyList<string> Istruzioni { get; } =
    [
        "Una riga per ogni indirizzo: per un cliente con più indirizzi ripeti il Nome su più righe.",
        "I dati del cliente (tipo, partita IVA, contatti...) si leggono dalla prima riga; nelle successive lasciali vuoti o uguali.",
        "Il primo indirizzo di ogni cliente è il predefinito.",
        "Nome: obbligatorio, nome e cognome o ragione sociale, al massimo 120 caratteri.",
        "Tipo: Privato, Azienda, Condominio o Ente. Se vuoto: Privato.",
        "Partita IVA: 11 cifre. Codice fiscale: 16 caratteri (persone) o 11 cifre. Codice SDI: 7 caratteri.",
        "Addebita trasferta: Sì oppure No. Se vuoto: Sì.",
        "Via (con numero civico), CAP (5 cifre), Comune e Provincia (sigla di 2 lettere): obbligatori su ogni riga.",
        "Un cliente con la stessa partita IVA, lo stesso codice fiscale o lo stesso nome (anche disattivato) è già presente.",
        "Le distanze dalla sede si calcolano dopo l'importazione.",
    ];

    public List<ElementoLetto<DatiCliente>> Costruisci(IReadOnlyList<RigaLetta> righe)
    {
        // Gruppi nell'ordine di prima comparsa; le righe senza nome restano separate (sono comunque in errore).
        var gruppi = righe.GroupBy(r => r.Testo("Nome") is { } n ? ClientiEndpoints.Normalizza(n) : "#" + r.Riga);
        return [.. gruppi.Select(g => Costruisci(g.ToList()))];
    }

    private static ElementoLetto<DatiCliente> Costruisci(List<RigaLetta> righe)
    {
        var prima = righe[0];
        var errori = righe.SelectMany(r => r.Errori).ToList();
        foreach (var r in righe.Skip(1))
        {
            var diversi = CampiCliente.Any(c => r.Valori.GetValueOrDefault(c) is { } v
                && !string.Equals(Convert.ToString(v, Formati.It), Convert.ToString(prima.Valori.GetValueOrDefault(c), Formati.It),
                    StringComparison.OrdinalIgnoreCase));
            if (diversi) errori.Add(new Motivo(r.Riga, null, $"Dati del cliente diversi dalla riga {prima.Riga}"));
        }

        var dati = new DatiCliente(
            [.. righe.Select(r => r.Riga)],
            prima.Testo("Tipo") is { } tipo ? Enum.Parse<TipoCliente>(tipo) : TipoCliente.Privato,
            prima.Testo("Nome"),
            prima.Testo("PartitaIva"),
            prima.Testo("CodiceFiscale")?.ToUpperInvariant(),
            prima.Testo("CodiceSdi"),
            prima.Testo("Pec"),
            prima.Testo("Email"),
            prima.Testo("Telefono"),
            prima.Testo("Note"),
            Formati.SiNoDi(prima.Testo("AddebitaTrasferta")) ?? true,
            [.. righe.Select(r => new DatiIndirizzo(r.Riga, r.Testo("Etichetta"), r.Testo("Via"), r.Testo("Cap"),
                r.Testo("Comune"), r.Testo("Provincia"), r.Testo("NoteAccesso")))]);
        return new ElementoLetto<DatiCliente>(dati, errori);
    }

    public int[] Righe(DatiCliente d)
        => d.Righe is { Length: > 0 } ? d.Righe : [.. (d.Indirizzi ?? []).Select(i => i.Riga)];

    public List<Motivo> Valida(DatiCliente d)
    {
        var riga = Righe(d).FirstOrDefault();
        var errori = Regole.Valida(Validator, Request(d, null), riga, Colonne);
        var indirizzi = d.Indirizzi ?? [];
        if (indirizzi.Count == 0) errori.Add(new Motivo(riga, null, "Il cliente deve avere almeno un indirizzo"));
        foreach (var i in indirizzi)
        {
            if (new[] { i.Via, i.Cap, i.Comune, i.Provincia }.All(string.IsNullOrWhiteSpace))
                errori.Add(new Motivo(i.Riga, null,
                    "Indirizzo mancante: un cliente deve avere almeno un indirizzo (Via, CAP, Comune e Provincia su ogni riga)"));
            else errori.AddRange(Regole.Valida(ValidatorIndirizzo, Indirizzo(i), i.Riga, Colonne));
        }
        return errori;
    }

    private static IndirizzoRequest Indirizzo(DatiIndirizzo i)
        => new(i.Etichetta, i.Via!, i.Cap!, i.Comune!, i.Provincia!, i.NoteAccesso, null, true);

    private static ClienteRequest Request(DatiCliente d, List<IndirizzoRequest>? indirizzi)
        => new(d.Tipo, d.Nome!, d.PartitaIva, d.CodiceFiscale, d.CodiceSdi, d.Pec, d.Email, d.Telefono, d.Note,
            d.AddebitaTrasferta, true, indirizzi);

    public IEnumerable<string> Chiavi(DatiCliente d) => Formati.Chiavi(
        Formati.Pulito(d.PartitaIva) is { } p ? "p:" + p : null,
        Formati.Pulito(d.CodiceFiscale) is { } c ? "c:" + c.ToUpperInvariant() : null,
        Formati.Pulito(d.Nome) is { } n ? "n:" + ClientiEndpoints.Normalizza(n) : null);

    // Anche i disattivati: un cliente archiviato non va ricreato.
    public async Task<HashSet<string>> ChiaviEsistentiAsync(RapportiniDbContext db, CancellationToken ct)
    {
        var clienti = await db.Clienti.Select(x => new { x.Nome, x.PartitaIva, x.CodiceFiscale }).ToListAsync(ct);
        return [.. clienti.SelectMany(x => Formati.Chiavi(
            x.PartitaIva is { } p ? "p:" + p.Trim() : null,
            x.CodiceFiscale is { } c ? "c:" + c.Trim().ToUpperInvariant() : null,
            "n:" + ClientiEndpoints.Normalizza(x.Nome)))];
    }

    public string Descrizione(DatiCliente d)
    {
        var indirizzi = d.Indirizzi ?? [];
        var dove = indirizzi.Count == 1 ? $"{indirizzi[0].Via}, {indirizzi[0].Comune}" : $"{indirizzi.Count} indirizzi";
        return string.Join(" · ", new[] { d.Nome, d.Tipo.ToString(), d.PartitaIva ?? d.CodiceFiscale, dove }.Where(s => s is not null));
    }

    public Task CreaAsync(IReadOnlyList<DatiCliente> elementi, ContestoImportazione c, CancellationToken ct)
    {
        foreach (var d in elementi)
        {
            var cliente = new Cliente { CreatoDaId = c.Ctx.DipendenteId, DaVerificare = false, Attivo = true };
            ClientiEndpoints.Applica(cliente, Request(d, null), c.Ctx);
            for (var n = 0; n < d.Indirizzi.Count; n++)
            {
                // Nessuna geocodifica qui: le distanze (StatoDistanza = DaCalcolare) le calcola poi l'app a blocchi.
                var ind = ClientiEndpoints.NuovoIndirizzo(Indirizzo(d.Indirizzi[n]));
                ind.Predefinito = n == 0;
                cliente.Indirizzi.Add(ind);
            }
            c.Db.Clienti.Add(cliente);
        }
        return Task.CompletedTask;
    }
}
