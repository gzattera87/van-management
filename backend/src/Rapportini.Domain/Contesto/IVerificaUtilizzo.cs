namespace Rapportini.Domain.Contesto;

public enum TipoAnagrafica
{
    TipoAttivita,
    Attrezzatura,
    Mezzo,
    Cliente,
    IndirizzoCliente,
    UnitaMisura,
}

/// <summary>
/// Dice se un'anagrafica è referenziata (da un intervento o un lavoro pianificato; l'unità di misura da un'attrezzatura): in tal caso la
/// DELETE la disattiva invece di cancellarla.
/// </summary>
public interface IVerificaUtilizzo
{
    Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct);
}
