using FluentValidation;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita.Importazioni;

public enum TipoColonna { Testo, Numero, Scelta }

/// <summary>
/// Colonna di un modello Excel. <see cref="Chiave"/> è il nome della proprietà della request dell'app che la colonna
/// alimenta (serve a mostrare gli errori del validatore con l'intestazione della colonna).
/// </summary>
/// <param name="Formato">Formato numerico Excel (es. <c>#,##0.00</c>, <c>@</c> per il testo).</param>
/// <param name="Cifre">Se la cella è un numero intero, lo si riporta a questo numero di cifre con zeri a sinistra
/// (CAP, partita IVA: Excel perde gli zeri iniziali).</param>
/// <param name="Suggerimenti">Valori proposti a tendina per una colonna di testo: il lettore non li impone, li controlla
/// il tracciato.</param>
public sealed record ColonnaModello(string Chiave, string Intestazione, bool Obbligatoria = false,
    TipoColonna Tipo = TipoColonna.Testo, IReadOnlyList<string>? Scelte = null, string? Formato = null,
    int? Cifre = null, double Larghezza = 18, IReadOnlyList<string>? Suggerimenti = null);

/// <summary>
/// Motivo d'errore di una riga del file. <see cref="Colonna"/> (chiave) evita di ripetere per la stessa cella l'errore
/// del validatore quando la cella era già illeggibile.
/// </summary>
public sealed record Motivo(int Riga, string? Colonna, string Testo)
{
    public override string ToString() => $"Riga {Riga}: {Testo}";
}

/// <summary>Riga del foglio letta dalle celle: valori per chiave di colonna (string, decimal o scelta canonica).</summary>
public sealed record RigaLetta(int Riga, IReadOnlyDictionary<string, object?> Valori, List<Motivo> Errori)
{
    public string? Testo(string chiave) => Valori.GetValueOrDefault(chiave) as string;
    public decimal? Numero(string chiave) => Valori.GetValueOrDefault(chiave) as decimal?;
}

/// <summary>Elemento costruito da una o più righe: i dati per la conferma e gli errori di lettura/raggruppamento.</summary>
public sealed record ElementoLetto<TDati>(TDati Dati, List<Motivo> Errori);

public enum StatoElemento { Valido, Errore, GiaPresente }

public sealed record ElementoAnteprima<T>(int[] Righe, StatoElemento Stato, List<string> Errori, string Descrizione, T? Dati,
    string? Avviso = null);

public sealed record AnteprimaDto<T>(List<ElementoAnteprima<T>> Elementi, int Valide, int Errori, int GiaPresenti);

public sealed record ConfermaRequest<T>(List<T>? Elementi);

public sealed record EsitoImportazioneDto(int Creati);

public sealed class ConfermaValidator<T> : AbstractValidator<ConfermaRequest<T>>
{
    public ConfermaValidator()
    {
        RuleFor(x => x.Elementi).NotEmpty().WithMessage("Seleziona almeno un elemento da importare")
            .Must(e => e is null || e.Count <= LettoreExcel.RigheMassime)
            .WithMessage($"Si importano al massimo {LettoreExcel.RigheMassime} elementi alla volta");
    }
}

/// <summary>File non leggibile come modello: nessuna anteprima, risposta 400.</summary>
public sealed class FileNonValidoException(string messaggio) : Exception(messaggio);

/// <summary>Quanto serve a un tracciato per registrare gli elementi nell'azienda corrente.</summary>
public sealed record ContestoImportazione(AllestimentiDbContext Db, ContestoRichiesta Ctx, IServiceProvider Servizi);

/// <summary>Forma del modello Excel di un'anagrafica: serve al generatore e al lettore.</summary>
public interface IModello
{
    /// <summary>Segmento di rotta e nome del file: <c>mezzi</c> → <c>modello-mezzi.xlsx</c>.</summary>
    string Nome { get; }
    /// <summary>Nome del foglio dati ("Mezzi").</summary>
    string Foglio { get; }
    IReadOnlyList<ColonnaModello> Colonne { get; }
    IReadOnlyList<string> Istruzioni { get; }
    /// <summary>Righe già compilate nel modello, con i valori nell'ordine delle colonne.</summary>
    IEnumerable<object?[]> RigheIniziali => [];
    /// <summary>
    /// Carica dall'azienda corrente quanto serve a colonne e regole; il motore la chiama prima di usare il tracciato.
    /// </summary>
    Task PreparaAsync(AllestimentiDbContext db, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>
/// Descrive l'importazione di un'anagrafica: colonne del modello, costruzione degli elementi dalle righe, regole (gli
/// stessi validatori dell'app), chiavi per riconoscere gli elementi già presenti e creazione.
/// </summary>
public interface ITracciato<TDati> : IModello
{
    /// <summary>Messaggio se la conferma viola un indice unico per una scrittura concorrente.</summary>
    string ErroreUnicita => "Alcuni elementi sono stati creati nel frattempo: ricarica il file";
    /// <summary>Messaggio per un elemento che alla conferma risulta già presente.</summary>
    string MotivoGiaPresente => MotoreImportazione.MotivoGiaPresente;

    List<ElementoLetto<TDati>> Costruisci(IReadOnlyList<RigaLetta> righe);
    /// <summary>
    /// Tutti gli elementi, prima di validarli uno per uno (in anteprima e in conferma): serve a chi deve cercare nel file.
    /// </summary>
    void Contesto(IReadOnlyList<TDati> elementi) { }
    /// <summary>Numeri di riga del file da cui viene l'elemento (il primo identifica l'elemento negli errori).</summary>
    int[] Righe(TDati dati);
    /// <summary>Errori delle regole dell'app (gli stessi validatori dei moduli), riga per riga.</summary>
    List<Motivo> Valida(TDati dati);
    /// <summary>Chiavi normalizzate: basta che una coincida con un esistente (o con un elemento precedente del file).</summary>
    IEnumerable<string> Chiavi(TDati dati);
    Task<HashSet<string>> ChiaviEsistentiAsync(AllestimentiDbContext db, CancellationToken ct);
    string Descrizione(TDati dati);
    /// <summary>Effetto collaterale da mostrare in anteprima per un elemento valido.</summary>
    string? Avviso(TDati dati) => null;
    /// <summary>Aggiunge gli elementi al DbContext (senza salvare): il motore salva in un'unica transazione.</summary>
    Task CreaAsync(IReadOnlyList<TDati> elementi, ContestoImportazione c, CancellationToken ct);
    /// <summary>Dopo il commit (es. invalidare la cache degli accessi).</summary>
    void DopoConferma(ContestoImportazione c) { }
}
