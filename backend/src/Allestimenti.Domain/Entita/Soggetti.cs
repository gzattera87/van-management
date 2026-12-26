namespace Allestimenti.Domain.Entita;

public enum FormaSoggetto : short { Privato = 1, Azienda = 2, Ente = 3 }

public enum StatoCliente : short { Potenziale = 1, Cliente = 2 }

/// <summary>
/// Anagrafica unica di clienti, potenziali e fornitori: ha uno stato cliente, è un fornitore, o entrambe le cose.
/// </summary>
public class Soggetto : IDiAzienda, IConAudit, IConAutore
{
    /// <summary>Listino di vendita; null = prezzo base.</summary>
    public int? ListinoId { get; set; }
    /// <summary>Accordo abituale quando è cliente.</summary>
    public int? CondizioneVenditaId { get; set; }
    public int? ModalitaVenditaId { get; set; }
    /// <summary>Accordo abituale quando è fornitore.</summary>
    public int? CondizioneAcquistoId { get; set; }
    public int? ModalitaAcquistoId { get; set; }
    public const string Italia = "IT";

    public int Id { get; set; }
    public int AziendaId { get; set; }
    public FormaSoggetto Forma { get; set; } = FormaSoggetto.Privato;
    public StatoCliente? StatoCliente { get; set; }
    public bool Fornitore { get; set; }
    /// <summary>Per aziende ed enti; nome e cognome restano separati perché l'XML FatturaPA li vuole così.</summary>
    public string? Denominazione { get; set; }
    public string? Nome { get; set; }
    public string? Cognome { get; set; }
    /// <summary>Calcolata dal database: denominazione, oppure "Cognome Nome". Per ricerca e ordinamento.</summary>
    public string NomeCompleto { get; private set; } = "";
    public string? PartitaIva { get; set; }
    public string IdPaese { get; set; } = Italia;
    public string? CodiceFiscale { get; set; }
    public string? CodiceSdi { get; set; }
    public string? Pec { get; set; }
    public string? Email { get; set; }
    public string? Telefono { get; set; }
    /// <summary>Calcolata dal database: le ultime 10 cifre del telefono, per riconoscere lo stesso numero.</summary>
    public string TelefonoCifre { get; private set; } = "";
    public string? Via { get; set; }
    public string? Cap { get; set; }
    public string? Comune { get; set; }
    public string? Provincia { get; set; }
    public bool ConsegnaDiversa { get; set; }
    public string? ConsegnaVia { get; set; }
    public string? ConsegnaCap { get; set; }
    public string? ConsegnaComune { get; set; }
    public string? ConsegnaProvincia { get; set; }
    public string? Origine { get; set; }
    public DateOnly? ProssimoContatto { get; set; }
    public string? Note { get; set; }
    public bool Attivo { get; set; } = true;
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Persona di riferimento; l'azienda è quella del soggetto.</summary>
public class ContattoSoggetto : IConAudit, IConAutore
{
    public int Id { get; set; }
    public int SoggettoId { get; set; }
    public string Nome { get; set; } = "";
    public string? Ruolo { get; set; }
    public string? Telefono { get; set; }
    public string? Email { get; set; }
    public bool Principale { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Voce del diario; l'azienda è quella del soggetto.</summary>
public class NotaSoggetto : IConAudit
{
    public int Id { get; set; }
    public int SoggettoId { get; set; }
    public DateTimeOffset Data { get; set; }
    public string Testo { get; set; } = "";
    public int? CreatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>Codice, prezzo di acquisto e consegna di un articolo presso un fornitore.</summary>
public class ArticoloFornitore : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    public int ArticoloId { get; set; }
    public int SoggettoId { get; set; }
    public string? CodiceFornitore { get; set; }
    public decimal Prezzo { get; set; }
    public short? GiorniConsegna { get; set; }
    public bool Preferito { get; set; }
    public DateOnly AggiornatoIl { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
