using FluentValidation;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Api.Funzionalita;

/// <param name="PortataKg">Massa massima meno massa in ordine di marcia; null se ne manca una.</param>
/// <param name="Storico">Proprietari dal più recente; solo nella scheda del singolo veicolo.</param>
public record VeicoloDto(int Id, string? Targa, string? Telaio, string Marca, string Modello, string? Versione, short? Anno,
    int? MassaMassimaKg, int? MassaInOrdineDiMarciaKg, int? PortataKg, short? PostiOmologati, int? Chilometri,
    DateOnly? ChilometriAl, Proprieta Proprieta, int? ProprietarioId, string? Proprietario, string? Note, bool Attivo,
    List<ProprietaDto>? Storico = null, int? LunghezzaMm = null, DateOnly? PrimaImmatricolazione = null);

public record ProprietaDto(int SoggettoId, string Proprietario, DateOnly Dal, DateOnly? Al);

/// <param name="ProprietarioId">Obbligatorio per un nuovo veicolo; poi cambia solo con il passaggio di proprietà.</param>
public record VeicoloRequest(string? Marca, string? Modello, string? Targa = null, string? Telaio = null,
    string? Versione = null, short? Anno = null, int? MassaMassimaKg = null, int? MassaInOrdineDiMarciaKg = null,
    short? PostiOmologati = null, int? Chilometri = null, DateOnly? ChilometriAl = null,
    Proprieta Proprieta = Proprieta.Cliente, int? ProprietarioId = null, string? Note = null, bool? Attivo = null,
    int? LunghezzaMm = null, DateOnly? PrimaImmatricolazione = null)
{
    /// <summary>Targa come si salva: senza spazi, maiuscola; null se vuota.</summary>
    public string? TargaPulita => Compatto(Targa);
    public string? TelaioPulito => Compatto(Telaio);

    private static string? Compatto(string? s)
        => string.IsNullOrWhiteSpace(s) ? null : string.Concat(s.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
}

public sealed class VeicoloValidator : AbstractValidator<VeicoloRequest>
{
    private const int TelaioMinimo = 5;
    private const int TelaioModerno = 17;

    public VeicoloValidator(TimeProvider clock)
    {
        RuleFor(x => x.Proprieta).IsInEnum().WithMessage("Proprietà non valida")
            .NotEqual(Proprieta.Azienda).WithMessage("Funzione non attiva");

        RuleFor(x => x.Marca).NotEmpty().WithMessage("Indica la marca").MaximumLength(60);
        RuleFor(x => x.Modello).NotEmpty().WithMessage("Indica il modello").MaximumLength(60);
        RuleFor(x => x.Versione).MaximumLength(60);

        // --- Identificativi ---
        RuleFor(x => x.Targa).Must((x, _) => x.TargaPulita is not null || x.TelaioPulito is not null)
            .WithMessage("Indica la targa o il telaio");
        RuleFor(x => x.Targa).Must((x, _) => x.TargaPulita!.Length <= 12).When(x => x.TargaPulita is not null)
            .WithMessage("La targa ha al massimo 12 caratteri");
        RuleFor(x => x.Telaio)
            .Must((x, _) => x.TelaioPulito!.Length is >= TelaioMinimo and <= TelaioModerno
                && x.TelaioPulito.All(char.IsAsciiLetterOrDigit))
            .When(x => x.TelaioPulito is not null)
            .WithMessage("Il telaio ha da 5 a 17 lettere e cifre");
        RuleFor(x => x.Telaio).Must((x, _) => x.TelaioPulito!.IndexOfAny(['I', 'O', 'Q']) < 0)
            .When(x => x.TelaioPulito?.Length == TelaioModerno)
            .WithMessage("Un telaio di 17 caratteri non contiene le lettere I, O, Q");

        // --- Dati tecnici ---
        RuleFor(x => x.Anno).InclusiveBetween((short)1900, (short)(clock.GetUtcNow().Year + 1))
            .WithMessage("Anno non valido");
        RuleFor(x => x.MassaMassimaKg).GreaterThan(0).WithMessage("La massa deve essere positiva");
        RuleFor(x => x.MassaInOrdineDiMarciaKg).GreaterThan(0).WithMessage("La massa deve essere positiva");
        RuleFor(x => x.MassaInOrdineDiMarciaKg).Must((x, m) => m < x.MassaMassimaKg)
            .When(x => x.MassaInOrdineDiMarciaKg is not null && x.MassaMassimaKg is not null)
            .WithMessage("La massa in ordine di marcia deve essere inferiore alla massa massima");
        RuleFor(x => x.PostiOmologati).InclusiveBetween((short)1, (short)99).WithMessage("Numero di posti non valido");
        RuleFor(x => x.LunghezzaMm).InclusiveBetween(2000, 15000).WithMessage("La lunghezza va da 2.000 a 15.000 mm");
        RuleFor(x => x.PrimaImmatricolazione)
            .Must(d => d <= DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)).When(x => x.PrimaImmatricolazione is not null)
            .WithMessage("La prima immatricolazione non può essere nel futuro");
        RuleFor(x => x.Chilometri).GreaterThanOrEqualTo(0).WithMessage("I chilometri non possono essere negativi");
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

public record PassaggioRequest(int SoggettoId, DateOnly? Dal);

public sealed class PassaggioValidator : AbstractValidator<PassaggioRequest>
{
    public PassaggioValidator() => RuleFor(x => x.Dal).NotNull().WithMessage("Indica la data del passaggio");
}
