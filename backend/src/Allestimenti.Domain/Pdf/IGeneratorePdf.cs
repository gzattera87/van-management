namespace Allestimenti.Domain.Pdf;

// Il modello del PDF non ha campi per costi, margine e note interne: non possono finire nel documento.

/// <param name="Righe">Indirizzo, contatti e dati fiscali, già composti.</param>
public record IntestazionePdf(string Nome, IReadOnlyList<string> Righe, byte[]? Logo);

public record ComponentePdf(string Descrizione, decimal Quantita, string Unita);

/// <param name="Nota">Solo testo, senza importi.</param>
public record RigaPdf(bool Nota, string Descrizione, string? Unita, decimal Quantita, decimal PrezzoUnitario,
    decimal ScontoPercento, decimal PercentualeIva, decimal Importo, IReadOnlyList<ComponentePdf> Componenti);

/// <param name="Importo">Somma delle righe, IVA esclusa, prima dello sconto finale.</param>
public record SezionePdf(string? Titolo, decimal Importo, IReadOnlyList<RigaPdf> Righe);

public record IvaPdf(decimal Percentuale, string? Natura, string? Riferimento, decimal Imponibile, decimal Iva);

/// <param name="Numero">Per esempio "12/2027 rev. 1".</param>
/// <param name="Sezioni">Quelle comprese nel totale.</param>
/// <param name="Opzioni">Sezioni facoltative non scelte: fuori dal totale.</param>
/// <param name="Lordo">Somma delle righe comprese, prima dello sconto finale.</param>
public record DocumentoPreventivo(IntestazionePdf Azienda, string Numero, DateOnly Data, DateOnly ValidoFino,
    bool Bozza, bool Rapido, string Destinatario, IReadOnlyList<string> RigheDestinatario, string? Veicolo,
    string Oggetto, IReadOnlyList<SezionePdf> Sezioni, IReadOnlyList<SezionePdf> Opzioni, decimal Lordo,
    decimal ScontoPercento, IReadOnlyList<IvaPdf> Riepilogo, decimal Imponibile, decimal Iva, decimal Totale,
    string? CondizioniPagamento, string? Note, string? Iban, string? PiePagina, string? Commessa = null,
    string? CondizioneDescrizione = null, string? ModalitaNome = null);

/// <param name="Importo">Imponibile della riga: niente costi né margine.</param>
public record RigaConfermaPdf(string Descrizione, string? Unita, decimal Quantita, decimal Importo);

/// <param name="Scadenza">Per esempio "alla conferma" o "all'arrivo del veicolo".</param>
public record AccontoPdf(string Descrizione, string Scadenza, decimal Importo);

/// <summary>Conferma d'ordine di una commessa: lavori, totali, acconti e date previste.</summary>
public record DocumentoConfermaOrdine(IntestazionePdf Azienda, string Numero, DateOnly Data, string Destinatario,
    IReadOnlyList<string> RigheDestinatario, string? Veicolo, string Titolo, IReadOnlyList<RigaConfermaPdf> Lavori,
    decimal Imponibile, decimal Iva, decimal Totale, IReadOnlyList<AccontoPdf> Acconti, decimal Saldo,
    DateOnly? ArrivoPrevisto, DateOnly? ConsegnaPrevista, string? Iban, string? PiePagina);

/// <summary>Isola la libreria PDF.</summary>
public interface IGeneratorePdf
{
    byte[] Preventivo(DocumentoPreventivo documento);
    byte[] ConfermaOrdine(DocumentoConfermaOrdine documento);
    byte[] Fattura(DocumentoFattura documento);
    byte[] OrdineFornitore(DocumentoOrdineFornitore documento);
}

/// <param name="Importo">Con segno: negativo per sconti e storni di acconto. Descrittiva: solo testo.</param>
public record RigaFatturaPdf(bool Descrittiva, string Descrizione, string? Unita, decimal Quantita,
    decimal PrezzoUnitario, decimal ScontoPercento, decimal PercentualeIva, decimal Importo);

public record ScadenzaPdf(DateOnly Data, decimal Importo);

/// <summary>Copia di cortesia di una fattura emessa: gli stessi totali dell'XML.</summary>
/// <param name="Titolo">"Fattura", "Fattura di acconto" o "Nota di credito".</param>
/// <param name="Collegati">Per esempio "Acconto: fattura 14/2027 del 01/03/2027".</param>
public record DocumentoFattura(IntestazionePdf Azienda, string Titolo, string Numero, DateOnly Data, string Destinatario,
    IReadOnlyList<string> RigheDestinatario, string? Causale, IReadOnlyList<DocumentoFatturaRiferimento> Collegati,
    IReadOnlyList<RigaFatturaPdf> Righe, IReadOnlyList<IvaPdf> Riepilogo, decimal Imponibile, decimal Iva, decimal Totale,
    IReadOnlyList<ScadenzaPdf> Scadenze, string? ModalitaPagamento, string? Iban, bool BolloVirtuale, string? Note,
    string? PiePagina);

public record DocumentoFatturaRiferimento(string Descrizione, string Numero, DateOnly Data);

public record RigaOrdinePdf(string? CodiceFornitore, string Descrizione, string? Unita, decimal Quantita,
    decimal PrezzoUnitario, decimal ScontoPercento, decimal Importo);

/// <summary>Ordine a un fornitore. Le commesse delle righe sono un dato interno e non compaiono.</summary>
/// <param name="Totale">IVA esclusa.</param>
public record DocumentoOrdineFornitore(IntestazionePdf Azienda, string Numero, DateOnly Data, bool Bozza,
    string Destinatario, IReadOnlyList<string> RigheDestinatario, DateOnly? ConsegnaPrevista,
    IReadOnlyList<RigaOrdinePdf> Righe, decimal Totale, string? Note, string? PiePagina);
