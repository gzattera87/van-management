namespace Allestimenti.Domain;

/// <summary>Codici "ModalitaPagamento" della fattura elettronica (schema 1.2.x), con la descrizione ufficiale.</summary>
public static class CodiciPagamento
{
    public static readonly IReadOnlyList<(string Codice, string Descrizione)> Tutti =
    [
        ("MP01", "Contanti"), ("MP02", "Assegno"), ("MP03", "Assegno circolare"), ("MP04", "Contanti presso Tesoreria"),
        ("MP05", "Bonifico"), ("MP06", "Vaglia cambiario"), ("MP07", "Bollettino bancario"), ("MP08", "Carta di pagamento"),
        ("MP09", "RID"), ("MP10", "RID utenze"), ("MP11", "RID veloce"), ("MP12", "Ri.Ba."), ("MP13", "MAV"),
        ("MP14", "Quietanza erario"), ("MP15", "Giroconto su conti di contabilità speciale"),
        ("MP16", "Domiciliazione bancaria"), ("MP17", "Domiciliazione postale"), ("MP18", "Bollettino di c/c postale"),
        ("MP19", "SEPA Direct Debit"), ("MP20", "SEPA Direct Debit CORE"), ("MP21", "SEPA Direct Debit B2B"),
        ("MP22", "Trattenuta su somme già riscosse"), ("MP23", "PagoPA"),
    ];

    public static bool Valido(string? codice) => Tutti.Any(c => c.Codice == codice);
}
