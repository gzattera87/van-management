using Allestimenti.Domain.Entita;

namespace Allestimenti.Domain.Contesto;

/// <summary>Azienda su cui lavora la richiesta corrente (0 = nessuna).</summary>
public interface IAziendaCorrente
{
    int Id { get; }
    bool Impostata { get; }
}

public interface IDipendenteCorrente
{
    int Id { get; }
    RuoloDipendente Ruolo { get; }
    bool RegistraOre { get; }
}

public interface IUtenteCorrente
{
    int Id { get; }
    string Email { get; }
    bool GestorePiattaforma { get; }
}

/// <summary>Punto di estensione: dati iniziali di una nuova azienda.</summary>
public interface IDatiInizialiAzienda
{
    Task CreaAsync(int aziendaId, CancellationToken ct);
}
