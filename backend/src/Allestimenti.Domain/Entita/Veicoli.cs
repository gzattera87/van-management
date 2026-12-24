namespace Allestimenti.Domain.Entita;

/// <summary>Di chi è il veicolo. <see cref="Azienda"/> è prevista dal modello ma non ancora attiva.</summary>
public enum Proprieta : short { Cliente = 1, Azienda = 2 }

/// <summary>Veicolo su cui lavora l'officina: la scheda resta la stessa anche se cambia proprietario.</summary>
public class Veicolo : IDiAzienda, IConAudit, IConAutore
{
    public int Id { get; set; }
    public int AziendaId { get; set; }
    /// <summary>Maiuscola e senza spazi; unica tra i veicoli attivi.</summary>
    public string? Targa { get; set; }
    public string? Telaio { get; set; }
    public string Marca { get; set; } = "";
    public string Modello { get; set; } = "";
    public string? Versione { get; set; }
    public short? Anno { get; set; }
    public int? MassaMassimaKg { get; set; }
    public int? MassaInOrdineDiMarciaKg { get; set; }
    public short? PostiOmologati { get; set; }
    public int? LunghezzaMm { get; set; }
    public DateOnly? PrimaImmatricolazione { get; set; }
    public int? Chilometri { get; set; }
    public DateOnly? ChilometriAl { get; set; }
    public Proprieta Proprieta { get; set; } = Proprieta.Cliente;
    /// <summary>Proprietario corrente; lo storico è in <see cref="ProprietaVeicolo"/>.</summary>
    public int? ProprietarioId { get; set; }
    public string? Note { get; set; }
    public bool Attivo { get; set; } = true;
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}

/// <summary>
/// Periodo di proprietà; l'azienda è quella del veicolo. <see cref="Al"/> è null per il proprietario corrente.
/// </summary>
public class ProprietaVeicolo : IConAudit, IConAutore
{
    public int Id { get; set; }
    public int VeicoloId { get; set; }
    public int SoggettoId { get; set; }
    public DateOnly Dal { get; set; }
    public DateOnly? Al { get; set; }
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }
}
