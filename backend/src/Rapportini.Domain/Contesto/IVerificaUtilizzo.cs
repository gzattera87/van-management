namespace Rapportini.Domain.Contesto;

public enum TipoAnagrafica
{
    TipoAttivita,
    Attrezzatura,
    Mezzo,
    Cliente,
    IndirizzoCliente,
}

/// <summary>
/// Dice se un'anagrafica è referenziata da un intervento: in tal caso la DELETE la disattiva
/// invece di cancellarla. Gli interventi arrivano con add-interventi, che fornirà l'implementazione reale.
/// </summary>
public interface IVerificaUtilizzo
{
    Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct);
}
