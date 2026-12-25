using FluentValidation;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Api.Funzionalita;

/// <param name="PreventivoId">Obbligatorio per un Allestimento; un Intervento può nascere senza.</param>
/// <param name="SoggettoId">Solo per un Intervento senza preventivo: con un preventivo il cliente è il suo.</param>
/// <param name="ListinoId">Solo per un Intervento senza preventivo, come il cliente.</param>
public record ApriCommessaRequest(TipoCommessa Tipo, int? PreventivoId = null, int? SoggettoId = null,
    int? VeicoloId = null, string? Titolo = null, DateOnly? ArrivoPrevisto = null, DateOnly? ConsegnaPrevista = null,
    int? ListinoId = null);

/// <summary>Dati generali; il cliente (il committente) non si cambia.</summary>
public record CommessaRequest(string Titolo, int? VeicoloId = null, DateOnly? ArrivoPrevisto = null,
    DateOnly? ConsegnaPrevista = null, DateOnly? ArrivatoIl = null, int? KmArrivo = null, string? NoteInterne = null,
    string? NoteOfficina = null, uint Xmin = 0, int? ListinoId = null);

/// <param name="ConfermaFasi">Serve per completare una commessa con fasi non ancora fatte.</param>
/// <param name="ConfermaDocumenti">Serve per consegnare con documenti obbligatori del fascicolo ancora mancanti.</param>
public record StatoCommessaRequest(StatoCommessa Stato, string? Motivo = null, bool ConfermaFasi = false,
    bool ConfermaDocumenti = false);

/// <param name="Id">Null per una fase nuova.</param>
public record FaseRequest(string Descrizione, int MinutiPrevisti, int? Id = null, int? TipoLavorazioneId = null);

public record FasiRequest(List<FaseRequest> Fasi);

/// <param name="Percentuale">Se c'è, l'importo si calcola sul ricavo previsto.</param>
public record AccontoRequest(string Descrizione, EventoRata Evento, decimal? Percentuale = null,
    decimal? Importo = null, DateOnly? DataPrevista = null);

public record AccontiRequest(List<AccontoRequest> Acconti);

public record VoceBudgetDto(int Id, int PreventivoId, TipoVoceBudget Tipo, int? ArticoloId, int? TipoLavorazioneId,
    string Descrizione, string? UnitaMisura, decimal Quantita, int Minuti, decimal? CostoUnitario, decimal? Costo);

public record FaseDto(int Id, int? TipoLavorazioneId, string Descrizione, int MinutiPrevisti, StatoFase Stato,
    DateTimeOffset? FattaIl, string? FattaDa, DateOnly? NonPrimaDel, DateOnly? EntroIl, int? DipendentePreferitoId,
    int? DopoFaseId);

/// <summary>Vincoli di pianificazione di una fase: sostituiscono quelli presenti.</summary>
public record VincoliFaseRequest(DateOnly? NonPrimaDel = null, DateOnly? EntroIl = null, int? DipendentePreferitoId = null,
    int? DopoFaseId = null);

public record AccontoDto(int Id, string Descrizione, decimal? Percentuale, decimal Importo, EventoRata Evento,
    DateOnly? DataPrevista);

public record VarianteDto(int PreventivoId, short Anno, int Numero, short Revisione, StatoPreventivo Stato,
    string Oggetto, decimal Imponibile);

public record CommessaDto(int Id, short Anno, int Numero, TipoCommessa Tipo, StatoCommessa Stato, int SoggettoId,
    string Soggetto, int? VeicoloId, string? Veicolo, int? PreventivoId, string? Preventivo, string Titolo,
    DateOnly? ArrivoPrevisto, DateOnly? ConsegnaPrevista, DateOnly? ArrivatoIl, DateOnly? ConsegnatoIl, int? KmArrivo,
    string? NoteInterne, string? NoteOfficina, string? MotivoAnnullo, decimal CostoPreventivato,
    decimal RicavoPrevisto, decimal CostoBudget, decimal Margine, bool CostoParziale, List<int> VociSenzaCosto,
    decimal TotaleAcconti, decimal Saldo, bool ConfermaArchiviata, uint Xmin, List<VoceBudgetDto> Voci,
    List<FaseDto> Fasi, List<AccontoDto> Acconti, List<VarianteDto> Varianti, int? ListinoId, string? Listino,
    bool ListinoModificabile);

public record CommessaElencoDto(int Id, short Anno, int Numero, TipoCommessa Tipo, StatoCommessa Stato, string Titolo,
    int SoggettoId, string Soggetto, string? Veicolo, DateOnly? ArrivoPrevisto, DateOnly? ConsegnaPrevista,
    decimal RicavoPrevisto);

// --- Area Officina: nessun importo, nessuna nota interna ---

public record FaseLavoroDto(int Id, string Descrizione, int MinutiPrevisti, StatoFase Stato, DateTimeOffset? FattaIl,
    string? FattaDa);

public record LavoroDto(int Id, short Anno, int Numero, TipoCommessa Tipo, StatoCommessa Stato, string Titolo,
    string Cliente, string? Veicolo, DateOnly? ArrivoPrevisto, DateOnly? ConsegnaPrevista, string? NoteOfficina,
    int FasiFatte, int FasiTotali);

public record LavoroDettaglioDto(int Id, short Anno, int Numero, TipoCommessa Tipo, StatoCommessa Stato,
    string Titolo, string Cliente, string? Veicolo, DateOnly? ArrivoPrevisto, DateOnly? ConsegnaPrevista,
    string? NoteOfficina, int FasiFatte, int FasiTotali, List<FaseLavoroDto> Fasi);

public record StatoFaseRequest(StatoFase Stato);

public record FotoDto(int Id, int? FaseId, string? Fase, MomentoFoto Momento, string? Didascalia,
    DateTimeOffset ScattataIl, int? AutoreId, string? Autore, string Url, string UrlMiniatura, bool Eliminabile);

public record SpazioFotoCommessaDto(int CommessaId, short Anno, int Numero, string Titolo, long Byte);

public record SpazioFotoDto(long Byte, long Soglia, bool Superata, List<SpazioFotoCommessaDto> Maggiori);

public sealed class ApriCommessaValidator : AbstractValidator<ApriCommessaRequest>
{
    public ApriCommessaValidator()
    {
        RuleFor(x => x.Tipo).IsInEnum().WithMessage("Tipo non valido");
        RuleFor(x => x.Titolo).MaximumLength(200);
        RuleFor(x => x.PreventivoId).NotNull().When(x => x.Tipo == TipoCommessa.Allestimento)
            .WithMessage("Un allestimento nasce da un preventivo accettato");
        RuleFor(x => x.SoggettoId).NotNull().When(x => x.PreventivoId is null).WithMessage("Scegli il cliente");
        RuleFor(x => x.Titolo).NotEmpty().When(x => x.PreventivoId is null).WithMessage("Indica il titolo");
        RuleFor(x => x.ConsegnaPrevista).GreaterThanOrEqualTo(x => x.ArrivoPrevisto)
            .When(x => x.ArrivoPrevisto is not null && x.ConsegnaPrevista is not null)
            .WithMessage("La consegna non può precedere l'arrivo");
    }
}

public sealed class CommessaValidator : AbstractValidator<CommessaRequest>
{
    public CommessaValidator()
    {
        RuleFor(x => x.Titolo).NotEmpty().WithMessage("Indica il titolo").MaximumLength(200);
        RuleFor(x => x.KmArrivo).InclusiveBetween(0, 5_000_000).When(x => x.KmArrivo is not null);
        RuleFor(x => x.NoteInterne).MaximumLength(2000);
        RuleFor(x => x.NoteOfficina).MaximumLength(2000);
        RuleFor(x => x.ConsegnaPrevista).GreaterThanOrEqualTo(x => x.ArrivoPrevisto)
            .When(x => x.ArrivoPrevisto is not null && x.ConsegnaPrevista is not null)
            .WithMessage("La consegna non può precedere l'arrivo");
    }
}

public sealed class StatoCommessaValidator : AbstractValidator<StatoCommessaRequest>
{
    public StatoCommessaValidator()
    {
        RuleFor(x => x.Stato).IsInEnum().WithMessage("Stato non valido");
        RuleFor(x => x.Motivo).MaximumLength(500);
        RuleFor(x => x.Motivo).NotEmpty().When(x => x.Stato == StatoCommessa.Annullata)
            .WithMessage("Indica il motivo dell'annullamento");
    }
}

public sealed class FasiValidator : AbstractValidator<FasiRequest>
{
    public const int Massimo = 100;

    public FasiValidator()
    {
        RuleFor(x => x.Fasi).NotNull().Must(f => f is null || f.Count <= Massimo && f.All(x => x is not null))
            .WithMessage($"Al massimo {Massimo} fasi");
        RuleForEach(x => x.Fasi).ChildRules(f =>
        {
            f.RuleFor(x => x.Descrizione).NotEmpty().WithMessage("Indica la descrizione").MaximumLength(200);
            f.RuleFor(x => x.MinutiPrevisti).InclusiveBetween(0, 600_000).WithMessage("Minuti non validi");
        }).When(x => x.Fasi is not null);
    }
}

public sealed class VincoliFaseValidator : AbstractValidator<VincoliFaseRequest>
{
    public VincoliFaseValidator()
        => RuleFor(x => x.EntroIl).GreaterThanOrEqualTo(x => x.NonPrimaDel)
            .When(x => x.NonPrimaDel is not null && x.EntroIl is not null)
            .WithMessage("La scadenza non può precedere l'inizio minimo");
}

public sealed class AccontiValidator : AbstractValidator<AccontiRequest>
{
    public const int Massimo = 20;

    public AccontiValidator()
    {
        RuleFor(x => x.Acconti).NotNull().Must(a => a is null || a.Count <= Massimo && a.All(x => x is not null))
            .WithMessage($"Al massimo {Massimo} acconti");
        RuleForEach(x => x.Acconti).ChildRules(a =>
        {
            a.RuleFor(x => x.Descrizione).NotEmpty().WithMessage("Indica la descrizione").MaximumLength(100);
            a.RuleFor(x => x.Evento).IsInEnum().WithMessage("Evento non valido");
            a.RuleFor(x => x.Percentuale).InclusiveBetween(0m, 100m).When(x => x.Percentuale is not null)
                .WithMessage("La percentuale va da 0 a 100")
                .PrecisionScale(5, 2, true).WithMessage("Al massimo 2 decimali");
            a.RuleFor(x => x.Importo).GreaterThanOrEqualTo(0m).When(x => x.Importo is not null)
                .WithMessage("Non può essere negativo")
                .PrecisionScale(12, 2, true).WithMessage("Al massimo 2 decimali");
            a.RuleFor(x => x).Must(x => x.Percentuale is not null || x.Importo is not null)
                .WithMessage("Indica una percentuale o un importo").OverridePropertyName("importo");
            a.RuleFor(x => x.DataPrevista).NotNull().When(x => x.Evento == EventoRata.Data)
                .WithMessage("Indica la data");
        }).When(x => x.Acconti is not null);
    }
}

public sealed class StatoFaseValidator : AbstractValidator<StatoFaseRequest>
{
    public StatoFaseValidator() => RuleFor(x => x.Stato).IsInEnum().WithMessage("Stato non valido");
}
