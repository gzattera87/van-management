using FluentValidation;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Api.Funzionalita;

public record RigaFatturaDto(int Id, TipoRigaFattura Tipo, string Descrizione, string? UnitaMisura, decimal Quantita,
    decimal PrezzoUnitario, decimal ScontoPercento, int? AliquotaIvaId, decimal PercentualeIva, string? NaturaIva,
    string? RiferimentoNormativo, decimal Importo, int? FatturaAccontoId, int? ArticoloId);

public record ScadenzaDto(int Id, DateOnly Data, decimal Importo, decimal Pagato);

public record RiepilogoIvaDto(decimal Percentuale, string? Natura, decimal Imponibile, decimal Iva);

public record FatturaCollegataDto(int Id, string? NumeroStampato, DateOnly Data, TipoFattura Tipo, decimal Totale);

public record FatturaElencoDto(int Id, TipoFattura Tipo, StatoFattura Stato, short Anno, int? Numero, string? NumeroStampato,
    DateOnly Data, int SoggettoId, string Cliente, int? CommessaId, decimal Imponibile, decimal Iva, decimal Totale);

public record TotaliElencoDto(decimal Imponibile, decimal Iva, decimal Totale);

public record FattureElencoRisposta(List<FatturaElencoDto> Elementi, int Totale, TotaliElencoDto Totali);

/// <param name="Xmin">Da rimandare al salvataggio: cambia a ogni modifica.</param>
/// <param name="Modificabile">Bozza: si può salvare; le righe solo se la fattura è libera.</param>
/// <param name="RigheModificabili">Fattura libera in bozza.</param>
/// <param name="Cliente">Dati fiscali: la fotografia dell'emissione, o l'anagrafica corrente in bozza.</param>
public record FatturaDto(int Id, TipoFattura Tipo, StatoFattura Stato, short Anno, int? Numero, string? NumeroStampato,
    DateOnly Data, int SoggettoId, string NomeCliente, CessionarioDto Cliente, int? CommessaId, string? Commessa,
    int? FatturaOrigineId, string? Causale, string? Note, string ModalitaPagamento, bool BolloVirtuale, bool BolloSuggerito,
    decimal Imponibile, decimal Iva, decimal Totale, IReadOnlyList<RiepilogoIvaDto> Riepilogo, string? NomeFile,
    DateTimeOffset? EmessaIl, DateOnly? CaricataIl, string? MotivoScarto, bool Modificabile, bool RigheModificabili,
    IReadOnlyList<RigaFatturaDto> Righe, IReadOnlyList<ScadenzaDto> Scadenze,
    IReadOnlyList<FatturaCollegataDto> NoteCredito, FatturaCollegataDto? Origine, IReadOnlyList<FatturaCollegataDto> Acconti,
    uint Xmin, int? ListinoId, string? Listino, bool ListinoModificabile);

public record CessionarioDto(FormaSoggetto Forma, string? Denominazione, string? Nome, string? Cognome, string IdPaese,
    string? PartitaIva, string? CodiceFiscale, string? CodiceSdi, string? Pec, string? Via, string? Cap, string? Comune,
    string? Provincia);

/// <summary>Riga di una fattura libera: gli importi li calcola il server.</summary>
public record RigaFatturaRequest(TipoRigaFattura Tipo = TipoRigaFattura.Normale, int? ArticoloId = null,
    int? TipoLavorazioneId = null, string? Descrizione = null, string? UnitaMisura = null, decimal? Quantita = null,
    decimal? PrezzoUnitario = null, decimal ScontoPercento = 0, int? AliquotaIvaId = null);

/// <param name="SoggettoId">Solo per le fatture libere.</param>
/// <param name="Righe">Solo per le fatture libere: nelle altre le righe derivano dalla commessa.</param>
public record FatturaRequest(int? SoggettoId = null, DateOnly? Data = null, string? Causale = null, string? Note = null,
    string? ModalitaPagamento = null, bool BolloVirtuale = false, List<RigaFatturaRequest>? Righe = null, uint Xmin = 0,
    int? ListinoId = null, bool RicalcolaPrezzi = false);

public record AccontoFatturaRequest(int? RataId = null, decimal? Importo = null);

/// <param name="RicaricoEsterni">Percentuale aggiunta ai costi esterni.</param>
public record FatturaConsuntivoRequest(decimal RicaricoEsterni = 0);

public sealed class FatturaConsuntivoValidator : AbstractValidator<FatturaConsuntivoRequest>
{
    public FatturaConsuntivoValidator() => RuleFor(x => x.RicaricoEsterni).InclusiveBetween(0m, 500m)
        .WithMessage("Il ricarico va da 0 a 500").PrecisionScale(5, 2, true).WithMessage("Al massimo 2 decimali");
}

public record ScadenzaRequest(DateOnly Data, decimal Importo);

/// <param name="Scadenze">Senza: una sola scadenza per l'intero totale, dopo i giorni di pagamento predefiniti.</param>
public record EmettiRequest(List<ScadenzaRequest>? Scadenze = null, uint? Xmin = null);

public record CaricataRequest(DateOnly? Data = null);

public record ScartataRequest(string Motivo);

/// <param name="Righe">Senza: storno totale. Con: storno parziale, riga per riga.</param>
public record NotaCreditoRequest(List<RigaFatturaRequest>? Righe = null, string? Causale = null);

public sealed class FatturaValidator : AbstractValidator<FatturaRequest>
{
    public static readonly string[] Modalita = ["MP01", "MP05", "MP08", "MP12"];
    public const int MassimoRighe = 200;

    public FatturaValidator()
    {
        RuleFor(x => x.Causale).MaximumLength(200);
        RuleFor(x => x.Note).MaximumLength(2000);
        RuleFor(x => x.ModalitaPagamento).Must(m => Modalita.Contains(m))
            .When(x => x.ModalitaPagamento is not null).WithMessage("Valori ammessi: " + string.Join(", ", Modalita));
        RuleFor(x => x.Righe).Must(r => r!.Count <= MassimoRighe).When(x => x.Righe is not null)
            .WithMessage($"Al massimo {MassimoRighe} righe");
        RuleForEach(x => x.Righe).SetValidator(new RigaFatturaValidator());
    }
}

public sealed class RigaFatturaValidator : AbstractValidator<RigaFatturaRequest>
{
    public RigaFatturaValidator()
    {
        RuleFor(x => x.Tipo).Must(t => t is TipoRigaFattura.Normale or TipoRigaFattura.Descrittiva)
            .WithMessage("Una riga è normale o descrittiva");
        RuleFor(x => x.Descrizione).MaximumLength(1000);
        RuleFor(x => x.UnitaMisura).MaximumLength(10);
        RuleFor(x => x.Quantita).GreaterThan(0m).When(x => x.Quantita is not null).WithMessage("La quantità è positiva")
            .PrecisionScale(10, 3, true).WithMessage("Al massimo 3 decimali");
        RuleFor(x => x.PrezzoUnitario).GreaterThanOrEqualTo(0m).When(x => x.PrezzoUnitario is not null)
            .PrecisionScale(12, 2, true).WithMessage("Al massimo 2 decimali");
        RuleFor(x => x.ScontoPercento).InclusiveBetween(0m, 100m).PrecisionScale(5, 2, true);
    }
}

public sealed class AccontoFatturaValidator : AbstractValidator<AccontoFatturaRequest>
{
    public AccontoFatturaValidator()
    {
        RuleFor(x => x).Must(x => x.RataId is null != x.Importo is null)
            .WithMessage("Indica una rata o un importo, non entrambi").OverridePropertyName("importo");
        RuleFor(x => x.Importo).GreaterThan(0m).When(x => x.Importo is not null)
            .PrecisionScale(12, 2, true).WithMessage("Al massimo 2 decimali");
    }
}

public sealed class ScartataValidator : AbstractValidator<ScartataRequest>
{
    public ScartataValidator() => RuleFor(x => x.Motivo).NotEmpty().MaximumLength(500);
}

public sealed class NotaCreditoValidator : AbstractValidator<NotaCreditoRequest>
{
    public NotaCreditoValidator()
    {
        RuleFor(x => x.Causale).MaximumLength(200);
        RuleFor(x => x.Righe).Must(r => r!.Count is > 0 and <= FatturaValidator.MassimoRighe).When(x => x.Righe is not null)
            .WithMessage("Indica da 1 a 200 righe, oppure nessuna per lo storno totale");
        RuleForEach(x => x.Righe).SetValidator(new RigaFatturaValidator());
    }
}
