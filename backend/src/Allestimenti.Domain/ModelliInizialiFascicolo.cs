namespace Allestimenti.Domain;

public record VoceIniziale(string Titolo, bool Obbligatoria, string? Descrizione = null);

public record ModelloIniziale(string Nome, string Descrizione, IReadOnlyList<VoceIniziale> Voci);

/// <summary>
/// Modelli di partenza di ogni azienda (design D2 di add-fascicolo-collaudo): sono bozze, da confermare con il tecnico.
/// </summary>
public static class ModelliInizialiFascicolo
{
    public const string Avvertenza = "Da confermare con il tecnico";
    private const string SePresente = "Se l'impianto non c'è, segnare la voce come non applicabile";

    private const string Relazione = "Relazione tecnica con disegni e schemi";
    private const string NullaOsta = "Nulla osta del costruttore del veicolo, o relazione sostitutiva";
    private const string Conformita = "Dichiarazione di conformità alle norme UNI EN 1645-1 e seguenti";
    private const string Elettrico = "Impianto elettrico: dichiarazione secondo CEI 64-8, sezione 721";
    private const string Gas = "Impianto gas: attestazione secondo UNI EN 1949";
    private const string Lavori = "Dichiarazione dei lavori eseguiti";
    private const string Carta = "Carta di circolazione e foto del telaio";
    private const string Intestatario = "Documenti dell'intestatario";
    private const string Pesata = "Pesata del veicolo finito";

    public static readonly IReadOnlyList<ModelloIniziale> Tutti =
    [
        new("Autocaravan (M1)", Avvertenza,
        [
            new(Relazione, true), new(NullaOsta, true), new(Conformita, true), new(Elettrico, true),
            new(Gas, true, SePresente), new("Dotazioni minime: sedili, tavolo, cuccette, cucina, armadi", true),
            new(Lavori, true), new(Carta, true), new(Intestatario, true), new(Pesata, true),
        ]),
        new("Uso speciale abitazione", Avvertenza,
        [
            new(Relazione, true), new(NullaOsta, true), new(Conformita, true), new(Elettrico, true),
            new(Gas, true, SePresente), new("Documentazione del vano servizi igienici", true),
            new(Lavori, true), new(Carta, true), new(Intestatario, true), new(Pesata, true),
        ]),
        new("Allestimento amovibile", Avvertenza,
        [
            new(Elettrico, false), new(Gas, true, SePresente), new(Lavori, false), new(Carta, true), new(Pesata, false),
        ]),
    ];
}
