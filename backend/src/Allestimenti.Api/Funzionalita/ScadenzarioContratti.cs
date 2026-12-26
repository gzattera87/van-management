using FluentValidation;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Api.Funzionalita;

public record ScadenzaElencoDto(int Id, VersoScadenza Verso, DateOnly Data, string Descrizione, int? SoggettoId,
    string? Soggetto, int? FatturaId, int? FatturaFornitoreId, decimal Importo, decimal Pagato, decimal Residuo,
    bool Scaduta, DateOnly? SollecitataIl, bool InSerie, string? Note, string? Modalita, MetodoPagamento MetodoProposto);

/// <param name="TotaleResiduo">Di tutte le scadenze filtrate, non solo della pagina; le note di credito in meno.</param>
public record ScadenzeElencoRisposta(List<ScadenzaElencoDto> Elementi, int Totale, decimal TotaleResiduo, decimal TotaleScaduto);

public record PagamentoDto(int Id, DateOnly Data, decimal Importo, MetodoPagamento Metodo, string? Note, bool Compensazione,
    string? Autore);

public record ScadenzaSchedaDto(ScadenzaElencoDto Scadenza, List<PagamentoDto> Pagamenti);

/// <param name="RipetiFino">Ripete ogni mese, dalla data indicata fino a questa compresa.</param>
/// <param name="TutteLeSuccessive">Solo in modifica: anche le successive della serie non ancora pagate.</param>
public record ScadenzaLiberaRequest(VersoScadenza Verso, string Descrizione, DateOnly Data, decimal Importo,
    int? SoggettoId = null, string? Note = null, DateOnly? RipetiFino = null, bool TutteLeSuccessive = false);

public record PagamentoRequest(decimal Importo, DateOnly? Data = null, MetodoPagamento Metodo = MetodoPagamento.Bonifico,
    string? Note = null);

public record CompensaRequest(int ScadenzaId, int NotaId);

public record SollecitoDto(string? Destinatario, string Oggetto, string Testo, DateOnly SollecitataIl);

public record ImportiPrevisti(decimal Incassi, decimal Pagamenti);
public record SettimanaPrevisioneDto(DateOnly Dal, DateOnly Al, decimal Incassi, decimal Pagamenti, decimal Saldo);

/// <summary>Solo Amministratore: l'Ufficio riceve <see cref="PrevisioneDto"/>, dove gli stipendi non compaiono.</summary>
/// <param name="Stipendi">Netto dei compensi non ancora pagati, fuori dalle settimane e dal saldo.</param>
public record PrevisioneConStipendiDto(decimal SaldoIniziale, ImportiPrevisti Scadute,
    List<SettimanaPrevisioneDto> Settimane, decimal Stipendi);

/// <param name="Scadute">Aperte con data passata: fuori dalle settimane e dal saldo.</param>
public record PrevisioneDto(decimal SaldoIniziale, ImportiPrevisti Scadute, List<SettimanaPrevisioneDto> Settimane);

public class ScadenzaLiberaValidator : AbstractValidator<ScadenzaLiberaRequest>
{
    public ScadenzaLiberaValidator()
    {
        RuleFor(x => x.Verso).IsInEnum();
        RuleFor(x => x.Descrizione).NotEmpty().WithMessage("Scrivi una descrizione").MaximumLength(200);
        RuleFor(x => x.Importo).GreaterThan(0).WithMessage("L'importo deve essere positivo").PrecisionScale(12, 2, true);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public class PagamentoValidator : AbstractValidator<PagamentoRequest>
{
    public PagamentoValidator()
    {
        RuleFor(x => x.Importo).NotEqual(0).WithMessage("L'importo non può essere zero").PrecisionScale(12, 2, true);
        RuleFor(x => x.Metodo).IsInEnum();
        RuleFor(x => x.Note).MaximumLength(500);
    }
}
