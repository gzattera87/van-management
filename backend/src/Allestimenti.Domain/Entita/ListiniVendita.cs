namespace Allestimenti.Domain.Entita;

/// <summary>Listino di vendita: prezzi per articolo in alternativa al prezzo base dell'anagrafica.</summary>
public class ListinoVendita : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public string Nome { get; set; } = "";
    public string? Descrizione { get; set; }
    public bool Attivo { get; set; } = true;
    public List<PrezzoListinoVendita> Prezzi { get; set; } = [];
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Prezzo di un articolo in un listino: riga figlia, l'azienda è quella del listino.</summary>
public class PrezzoListinoVendita : IConAudit
{
    public int Id { get; set; }
    public int ListinoId { get; set; }
    public int ArticoloId { get; set; }
    public decimal Prezzo { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
