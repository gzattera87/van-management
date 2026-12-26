using FluentValidation;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Api.Funzionalita;

/// <param name="Id">Null per una riga nuova: i campi lasciati vuoti si copiano dall'anagrafica scelta.</param>
public record RigaPreventivoRequest(TipoRiga Tipo, int? Id = null, int? ArticoloId = null, int? TipoLavorazioneId = null,
    int? DistintaBaseId = null, string? Descrizione = null, string? UnitaMisura = null, decimal? Quantita = null,
    decimal? PrezzoUnitario = null, decimal? CostoUnitario = null, decimal ScontoPercento = 0,
    int? AliquotaIvaId = null, bool MostraComponenti = false);

public record SezionePreventivoRequest(List<RigaPreventivoRequest> Righe, int? Id = null, string? Titolo = null,
    bool Facoltativa = false, bool Selezionata = false);

/// <summary>Il documento intero: l'ordine di sezioni e righe è quello degli elenchi. Gli importi li calcola il server.</summary>
/// <param name="Xmin">Da rimandare al salvataggio: cambia a ogni modifica.</param>
/// <param name="ListinoId">Null = prezzo base.</param>
/// <param name="RicalcolaPrezzi">Le righe da articolo prendono il prezzo del listino, ignorando quello inviato.</param>
public record PreventivoRequest(int SoggettoId, string Oggetto, int? VeicoloId = null, DateOnly? Data = null,
    DateOnly? ValidoFino = null, bool Rapido = false, decimal ScontoPercento = 0, string? CondizioniPagamento = null,
    string? Note = null, string? NoteInterne = null, List<SezionePreventivoRequest>? Sezioni = null, uint Xmin = 0,
    int? ListinoId = null, bool RicalcolaPrezzi = false, int? CondizionePagamentoId = null, int? ModalitaPagamentoId = null);

/// <param name="ConfermaScaduto">Serve per accettare un preventivo inviato con la validità passata.</param>
public record AccettaRequest(DateOnly? Data = null, List<int>? SezioniSelezionate = null, bool ConfermaScaduto = false);

public record RifiutaRequest(DateOnly? Data = null, string? Motivo = null);

public record InviaRequest(uint? Xmin = null);

public record RigaPreventivoDto(int Id, TipoRiga Tipo, int? ArticoloId, int? DistintaBaseId, int? TipoLavorazioneId,
    string? Codice, string Descrizione, string? UnitaMisura, decimal Quantita, decimal PrezzoUnitario,
    decimal? CostoUnitario, decimal ScontoPercento, int? AliquotaIvaId, decimal PercentualeIva, string? NaturaIva,
    bool MostraComponenti, decimal Importo);

public record SezionePreventivoDto(int Id, string? Titolo, bool Facoltativa, bool Selezionata, decimal Importo,
    List<RigaPreventivoDto> Righe);

public record RevisioneDto(int Id, short Revisione, StatoPreventivo Stato);

public record PreventivoDto(int Id, short Anno, int Numero, short Revisione, StatoPreventivo Stato, bool Scaduto,
    bool Rapido, int SoggettoId, string Soggetto, string? SoggettoEmail, int? VeicoloId, string? Veicolo,
    string Oggetto, DateOnly Data, DateOnly ValidoFino, decimal ScontoPercento, string? CondizioniPagamento,
    string? Note, string? NoteInterne, decimal Imponibile, decimal Iva, decimal Totale, decimal CostoTotale,
    decimal Margine, bool CostoParziale, List<RiepilogoIva> Riepilogo, DateTimeOffset? InviatoIl, DateOnly? DecisoIl,
    string? MotivoRifiuto, uint Xmin, List<SezionePreventivoDto> Sezioni, List<RevisioneDto> Revisioni,
    int? CommessaId = null, string? Commessa = null, int? ListinoId = null, string? Listino = null,
    List<InvioPreventivoDto>? Invii = null, int? CondizionePagamentoId = null, string? CondizioneDescrizione = null,
    int? ModalitaPagamentoId = null, string? ModalitaNome = null);

public record PreventivoElencoDto(int Id, short Anno, int Numero, short Revisione, StatoPreventivo Stato, bool Scaduto,
    bool Rapido, DateOnly Data, DateOnly ValidoFino, int SoggettoId, string Soggetto, string? Veicolo, string Oggetto,
    decimal Totale);

/// <summary>I valori che una riga copia dall'articolo o dalla lavorazione scelta.</summary>
public record RigaPropostaDto(TipoRiga Tipo, int? ArticoloId, int? DistintaBaseId, int? TipoLavorazioneId,
    string? Codice, string Descrizione, string UnitaMisura, decimal PrezzoUnitario, decimal? CostoUnitario,
    int AliquotaIvaId, decimal PercentualeIva, string? NaturaIva);

public sealed class PreventivoValidator : AbstractValidator<PreventivoRequest>
{
    public const int MassimoSezioni = 50;
    public const int MassimoRighe = 500;

    public PreventivoValidator()
    {
        RuleFor(x => x.SoggettoId).GreaterThan(0).WithMessage("Scegli il cliente");
        RuleFor(x => x.Oggetto).NotEmpty().WithMessage("Indica l'oggetto").MaximumLength(200);
        RuleFor(x => x.ScontoPercento).InclusiveBetween(0m, 100m).WithMessage("Lo sconto va da 0 a 100")
            .PrecisionScale(5, 2, true).WithMessage("Al massimo 2 decimali");
        RuleFor(x => x.CondizioniPagamento).MaximumLength(2000);
        RuleFor(x => x.Note).MaximumLength(2000);
        RuleFor(x => x.NoteInterne).MaximumLength(2000);
        RuleFor(x => x.Sezioni)
            .Must(s => s is null || s.Count <= MassimoSezioni && s.All(x => x?.Righe is not null
                && x.Righe.All(r => r is not null)) && s.Sum(x => x.Righe.Count) <= MassimoRighe)
            .WithMessage($"Al massimo {MassimoSezioni} sezioni e {MassimoRighe} righe");
        RuleFor(x => x.Sezioni).Must(s => s is null || s.Count <= 1 && s.All(x => x is { Facoltativa: false }))
            .When(x => x.Rapido).WithMessage("Un preventivo rapido non ha sezioni");
        RuleForEach(x => x.Sezioni).ChildRules(s =>
        {
            s.RuleFor(x => x.Titolo).MaximumLength(200);
            s.RuleForEach(x => x.Righe).ChildRules(r =>
            {
                r.RuleFor(x => x.Tipo).IsInEnum().WithMessage("Tipo di riga non valido");
                r.RuleFor(x => x.ArticoloId).NotNull().When(x => x.Tipo == TipoRiga.Articolo)
                    .WithMessage("Scegli l'articolo");
                r.RuleFor(x => x.TipoLavorazioneId).NotNull().When(x => x.Tipo == TipoRiga.Manodopera)
                    .WithMessage("Scegli la lavorazione");
                r.RuleFor(x => x.Descrizione).NotEmpty().When(x => x.Tipo is TipoRiga.Libera or TipoRiga.Nota)
                    .WithMessage("Scrivi la descrizione");
                r.RuleFor(x => x.Descrizione).MaximumLength(2000);
                r.RuleFor(x => x.UnitaMisura).MaximumLength(15);
                // Il segno lo controlla l'endpoint: solo le varianti ammettono quantità negative.
                r.RuleFor(x => x.Quantita).PrecisionScale(10, 3, true).WithMessage("Al massimo 3 decimali e 7 cifre intere");
                r.RuleFor(x => x.PrezzoUnitario).Importo(12, 2);
                r.RuleFor(x => x.CostoUnitario).Importo(12, 4);
                r.RuleFor(x => x.ScontoPercento).InclusiveBetween(0m, 100m).WithMessage("Lo sconto va da 0 a 100")
                    .PrecisionScale(5, 2, true).WithMessage("Al massimo 2 decimali");
            });
        });
    }
}

public sealed class RifiutaValidator : AbstractValidator<RifiutaRequest>
{
    public RifiutaValidator() => RuleFor(x => x.Motivo).MaximumLength(500);
}
