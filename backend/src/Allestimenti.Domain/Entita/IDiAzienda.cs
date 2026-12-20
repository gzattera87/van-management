namespace Allestimenti.Domain.Entita;

/// <summary>Dato di dominio che appartiene a una sola azienda.</summary>
public interface IDiAzienda
{
    int AziendaId { get; set; }
}

/// <summary>Entità con colonne di audit valorizzate automaticamente dal DbContext.</summary>
public interface IConAudit
{
    DateTimeOffset CreatoIl { get; set; }
    DateTimeOffset ModificatoIl { get; set; }
}
