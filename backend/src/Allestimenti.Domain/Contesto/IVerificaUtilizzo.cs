namespace Allestimenti.Domain.Contesto;

public enum TipoAnagrafica
{
    UnitaMisura,
    CategoriaArticolo,
    AliquotaIva,
    TipoLavorazione,
    Articolo,
    Soggetto,
    Veicolo,
    ListinoVendita,
    CondizionePagamento,
    ModalitaPagamento,
}

/// <summary>
/// Dice se un'anagrafica è referenziata: in tal caso la DELETE la disattiva invece di cancellarla. Ogni change che
/// aggiunge un riferimento la estende.
/// </summary>
public interface IVerificaUtilizzo
{
    Task<bool> InUsoAsync(TipoAnagrafica tipo, int id, CancellationToken ct);
}
