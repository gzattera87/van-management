using Allestimenti.Domain.Entita;

namespace Allestimenti.Domain.FatturaPa;

public record CedenteFatturaPa(string RagioneSociale, string? PartitaIva, string? CodiceFiscale, string RegimeFiscale,
    string? Via, string? Cap, string? Comune, string? Provincia, string? ReaUfficio, string? ReaNumero,
    decimal? CapitaleSociale, bool? SocioUnico, bool InLiquidazione, string? Telefono, string? Email);

/// <summary>I dati fiscali del cliente fotografati all'emissione.</summary>
public record CessionarioFatturaPa(FormaSoggetto Forma, string? Denominazione, string? Nome, string? Cognome,
    string IdPaese, string? PartitaIva, string? CodiceFiscale, string? CodiceSdi, string? Pec,
    string? Via, string? Cap, string? Comune, string? Provincia);

/// <param name="Importo">Importo di riga con segno (negativo per sconti e storni); 0 per le descrittive.</param>
public record RigaFatturaPa(TipoRigaFattura Tipo, string Descrizione, string? UnitaMisura, decimal Quantita,
    decimal PrezzoUnitario, decimal ScontoPercento, decimal Percentuale, string? Natura, string? RiferimentoNormativo,
    decimal Importo);

public record DocumentoCollegato(string Numero, DateOnly Data);

public record ScadenzaFatturaPa(DateOnly Data, decimal Importo);

public record DocumentoFatturaPa(TipoFattura Tipo, DateOnly Data, string Numero, string? Causale,
    CedenteFatturaPa Cedente, CessionarioFatturaPa Cessionario, IReadOnlyList<RigaFatturaPa> Righe,
    IReadOnlyList<DocumentoCollegato> Collegati, string ModalitaPagamento, IReadOnlyList<ScadenzaFatturaPa> Scadenze,
    string? Iban, bool BolloVirtuale, string Progressivo);
