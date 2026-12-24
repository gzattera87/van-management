using FluentValidation;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Api.Funzionalita;

// --- Modelli ---

public record VoceModelloDto(string Titolo, bool Obbligatoria, string? Descrizione = null, string? Riferimento = null);

public record ModelloElencoDto(int Id, string Nome, string? Descrizione, bool Attivo, DateOnly? ConfermatoIl, int NumeroVoci);

public record ModelloDto(int Id, string Nome, string? Descrizione, bool Attivo, DateOnly? ConfermatoIl,
    List<VoceModelloDto> Voci);

/// <param name="Confermato">Null = resta com'è; true segna la conferma di oggi, false la toglie.</param>
public record ModelloRequest(string Nome, List<VoceModelloDto> Voci, string? Descrizione = null, bool? Attivo = null,
    bool? Confermato = null);

// --- Fascicolo ---

/// <param name="Url">Indirizzo firmato a scadenza, o la rotta che serve il file con l'archivio locale.</param>
public record AllegatoDto(int Id, int? FotoId, string NomeFile, string TipoContenuto, int Byte, string Url);

public record VoceFascicoloDto(int Id, string Titolo, string? Descrizione, bool Obbligatoria, string? Riferimento,
    StatoVoce Stato, int? ResponsabileId, string? Responsabile, DateOnly? EntroIl, string? Note, List<AllegatoDto> Allegati);

/// <param name="DaConfermare">Il modello di partenza non è ancora confermato con il tecnico.</param>
/// <param name="Obbligatorie">Voci obbligatorie, escluse quelle non applicabili.</param>
public record FascicoloDto(int Id, int CommessaId, string NomeModello, bool DaConfermare, DateOnly? DataCollaudo,
    EsitoCollaudo? Esito, string? Protocollo, int? RiservaKg, string? Note, uint Xmin, int Obbligatorie, int Presenti,
    List<string> Mancanti, List<VoceFascicoloDto> Voci);

public record NuovoFascicoloRequest(int ModelloId);

public record FascicoloRequest(DateOnly? DataCollaudo = null, EsitoCollaudo? Esito = null, string? Protocollo = null,
    int? RiservaKg = null, string? Note = null, uint Xmin = 0);

public record NuovaVoceRequest(string Titolo, bool Obbligatoria = true, string? Descrizione = null, string? Riferimento = null);

public record VoceFascicoloRequest(StatoVoce Stato, int? ResponsabileId = null, DateOnly? EntroIl = null, string? Note = null);

public record FascicoloIncompletoDto(int CommessaId, short Anno, int Numero, string Titolo, string Cliente,
    DateOnly? ConsegnaPrevista, EsitoCollaudo? Esito, int Obbligatorie, int Presenti, List<string> Mancanti);

// --- Peso ---

/// <param name="Parziale">Qualche componente non ha il peso: è in <paramref name="SenzaPeso"/>.</param>
public record PesoDto(decimal PesoKg, int? RiservaPropostaKg, int? RiservaKg, bool RiservaCorretta,
    decimal? PortataResiduaKg, bool Parziale, List<string> SenzaPeso, List<string> DatiMancanti, int? VeicoloId);

public sealed class ModelloValidator : AbstractValidator<ModelloRequest>
{
    public const int Massimo = 60;

    public ModelloValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Indica il nome").MaximumLength(60);
        RuleFor(x => x.Descrizione).MaximumLength(500);
        RuleFor(x => x.Voci).NotEmpty().WithMessage("Indica almeno una voce")
            .Must(v => v is null || v.Count <= Massimo && v.All(x => x is not null)).WithMessage($"Al massimo {Massimo} voci");
        RuleForEach(x => x.Voci).ChildRules(v =>
        {
            v.RuleFor(x => x.Titolo).NotEmpty().WithMessage("Indica il titolo").MaximumLength(150);
            v.RuleFor(x => x.Descrizione).MaximumLength(500);
            v.RuleFor(x => x.Riferimento).MaximumLength(150);
        });
    }
}

public sealed class FascicoloValidator : AbstractValidator<FascicoloRequest>
{
    public FascicoloValidator()
    {
        RuleFor(x => x.Esito).IsInEnum().WithMessage("Esito non valido");
        RuleFor(x => x.DataCollaudo).NotNull().When(x => x.Esito is not null).WithMessage("Indica la data del collaudo");
        RuleFor(x => x.Protocollo).MaximumLength(60);
        RuleFor(x => x.RiservaKg).InclusiveBetween(0, 10_000).WithMessage("Riserva non valida");
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

public sealed class NuovaVoceValidator : AbstractValidator<NuovaVoceRequest>
{
    public NuovaVoceValidator()
    {
        RuleFor(x => x.Titolo).NotEmpty().WithMessage("Indica il titolo").MaximumLength(150);
        RuleFor(x => x.Descrizione).MaximumLength(500);
        RuleFor(x => x.Riferimento).MaximumLength(150);
    }
}

public sealed class VoceFascicoloValidator : AbstractValidator<VoceFascicoloRequest>
{
    public VoceFascicoloValidator()
    {
        RuleFor(x => x.Stato).IsInEnum().WithMessage("Stato non valido");
        RuleFor(x => x.Note).MaximumLength(500);
    }
}
