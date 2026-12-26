using FluentValidation;
using Allestimenti.Domain;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Api.Funzionalita;

public record SoggettoDto(int Id, FormaSoggetto Forma, StatoCliente? StatoCliente, bool Fornitore, string? Denominazione,
    string? Nome, string? Cognome, string NomeCompleto, string? PartitaIva, string IdPaese, string? CodiceFiscale,
    string? CodiceSdi, string? Pec, string? Email, string? Telefono, string? Via, string? Cap, string? Comune,
    string? Provincia, bool ConsegnaDiversa, string? ConsegnaVia, string? ConsegnaCap, string? ConsegnaComune,
    string? ConsegnaProvincia, string? Origine, DateOnly? ProssimoContatto, string? Note, bool Attivo, int? ListinoId,
    int? CondizioneVenditaId, int? ModalitaVenditaId, int? CondizioneAcquistoId, int? ModalitaAcquistoId);

public record SoggettoRequest(FormaSoggetto Forma, StatoCliente? StatoCliente, bool Fornitore, string? Denominazione = null,
    string? Nome = null, string? Cognome = null, string? PartitaIva = null, string? IdPaese = null,
    string? CodiceFiscale = null, string? CodiceSdi = null, string? Pec = null, string? Email = null,
    string? Telefono = null, string? Via = null, string? Cap = null, string? Comune = null, string? Provincia = null,
    bool ConsegnaDiversa = false, string? ConsegnaVia = null, string? ConsegnaCap = null, string? ConsegnaComune = null,
    string? ConsegnaProvincia = null, string? Origine = null, DateOnly? ProssimoContatto = null, string? Note = null,
    bool? Attivo = null, int? ListinoId = null, int? CondizioneVenditaId = null, int? ModalitaVenditaId = null,
    int? CondizioneAcquistoId = null, int? ModalitaAcquistoId = null)
{
    public string Paese => string.IsNullOrWhiteSpace(IdPaese) ? Soggetto.Italia : IdPaese.Trim().ToUpperInvariant();

    /// <summary>Partita IVA come si salva: senza spazi, maiuscola; null se vuota.</summary>
    public string? PartitaIvaPulita => Compatto(PartitaIva);
    public string? CodiceFiscalePulito => Compatto(CodiceFiscale);

    private static string? Compatto(string? s)
        => string.IsNullOrWhiteSpace(s) ? null : string.Concat(s.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
}

public sealed class SoggettoValidator : AbstractValidator<SoggettoRequest>
{
    public SoggettoValidator()
    {
        // --- Forma del soggetto e ruoli ---
        RuleFor(x => x.Forma).IsInEnum().WithMessage("Scegli privato, azienda o ente");
        RuleFor(x => x.StatoCliente).IsInEnum().WithMessage("Stato cliente non valido");
        RuleFor(x => x.Fornitore).Must((x, f) => f || x.StatoCliente is not null)
            .WithMessage("Indica se è potenziale, cliente o fornitore");

        RuleFor(x => x.Denominazione).NotEmpty().When(x => x.Forma != FormaSoggetto.Privato)
            .WithMessage("Indica la denominazione");
        RuleFor(x => x.Cognome).NotEmpty()
            .When(x => x.Forma == FormaSoggetto.Privato && string.IsNullOrWhiteSpace(x.Nome))
            .WithMessage("Indica il nome o il cognome");
        RuleFor(x => x.Denominazione).MaximumLength(120);
        RuleFor(x => x.Nome).MaximumLength(60);
        RuleFor(x => x.Cognome).MaximumLength(60);

        // Un potenziale deve potersi ricontattare.
        RuleFor(x => x.Telefono).NotEmpty()
            .When(x => x.StatoCliente == StatoCliente.Potenziale
                && string.IsNullOrWhiteSpace(x.Email) && string.IsNullOrWhiteSpace(x.Pec))
            .WithMessage("Indica almeno un recapito: telefono, email o PEC");

        // --- Dati fiscali ---
        RuleFor(x => x.IdPaese).Matches(@"^\s*[A-Za-z]{2}\s*$").When(x => !string.IsNullOrWhiteSpace(x.IdPaese))
            .WithMessage("Il paese è la sigla di 2 lettere");
        RuleFor(x => x.PartitaIva).Must((x, _) => CodiciFiscali.PartitaIvaValida(x.PartitaIvaPulita))
            .When(x => x.Paese == Soggetto.Italia && x.PartitaIvaPulita is not null)
            .WithMessage("Partita IVA non valida: 11 cifre con carattere di controllo corretto");
        RuleFor(x => x.PartitaIva).Must((x, _) => x.PartitaIvaPulita!.Length is >= 2 and <= 28)
            .When(x => x.Paese != Soggetto.Italia && x.PartitaIvaPulita is not null)
            .WithMessage("La partita IVA estera ha da 2 a 28 caratteri");
        RuleFor(x => x.CodiceFiscale).Must((x, _) => CodiciFiscali.CodiceFiscaleValido(x.CodiceFiscalePulito))
            .When(x => x.Paese == Soggetto.Italia && x.CodiceFiscalePulito is not null)
            .WithMessage("Codice fiscale non valido");
        RuleFor(x => x.CodiceFiscale).Must((x, _) => x.CodiceFiscalePulito!.Length <= 16)
            .When(x => x.Paese != Soggetto.Italia && x.CodiceFiscalePulito is not null)
            .WithMessage("Il codice fiscale ha al massimo 16 caratteri");
        RuleFor(x => x.CodiceSdi).Matches(@"^\s*[A-Za-z0-9]{7}\s*$").When(x => !string.IsNullOrWhiteSpace(x.CodiceSdi))
            .WithMessage("Il codice SDI ha 7 caratteri");

        // --- Recapiti e indirizzi ---
        RuleFor(x => x.Pec).MaximumLength(256).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Pec));
        RuleFor(x => x.Email).MaximumLength(256).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Telefono).MaximumLength(30);
        RuleFor(x => x.Via).MaximumLength(150);
        RuleFor(x => x.Comune).MaximumLength(80);
        RuleFor(x => x.Cap).MaximumLength(10);
        RuleFor(x => x.Cap).Matches(@"^\s*\d{5}\s*$")
            .When(x => x.Paese == Soggetto.Italia && !string.IsNullOrWhiteSpace(x.Cap))
            .WithMessage("Il CAP ha 5 cifre");
        RuleFor(x => x.Provincia).Matches(@"^\s*[A-Za-z]{2}\s*$").When(x => !string.IsNullOrWhiteSpace(x.Provincia))
            .WithMessage("La provincia è la sigla di 2 lettere");

        RuleFor(x => x.ConsegnaVia).MaximumLength(150);
        RuleFor(x => x.ConsegnaCap).MaximumLength(10);
        RuleFor(x => x.ConsegnaComune).MaximumLength(80);
        RuleFor(x => x.ConsegnaVia).NotEmpty().When(x => x.ConsegnaDiversa).WithMessage("Indica la via di consegna");
        RuleFor(x => x.ConsegnaComune).NotEmpty().When(x => x.ConsegnaDiversa).WithMessage("Indica il comune di consegna");
        RuleFor(x => x.ConsegnaProvincia).Matches(@"^\s*[A-Za-z]{2}\s*$")
            .When(x => x.ConsegnaDiversa && !string.IsNullOrWhiteSpace(x.ConsegnaProvincia))
            .WithMessage("La provincia è la sigla di 2 lettere");

        RuleFor(x => x.Origine).MaximumLength(60);
        RuleFor(x => x.Note).MaximumLength(2000);
    }
}

public record ContattoDto(int Id, string Nome, string? Ruolo, string? Telefono, string? Email, bool Principale);

public record ContattoRequest(string Nome, string? Ruolo = null, string? Telefono = null, string? Email = null,
    bool Principale = false);

public sealed class ContattoValidator : AbstractValidator<ContattoRequest>
{
    public ContattoValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Ruolo).MaximumLength(60);
        RuleFor(x => x.Telefono).MaximumLength(30);
        RuleFor(x => x.Email).MaximumLength(256).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
    }
}

/// <param name="Autore">Nome e cognome di chi l'ha scritta.</param>
public record NotaDto(int Id, DateTimeOffset Data, string Testo, string? Autore);

public record NotaRequest(string Testo);

public sealed class NotaValidator : AbstractValidator<NotaRequest>
{
    public NotaValidator() => RuleFor(x => x.Testo).NotEmpty().MaximumLength(2000);
}

/// <param name="Motivi">Perché somiglia: "email", "telefono", "nome".</param>
public record SoggettoSimileDto(int Id, string NomeCompleto, StatoCliente? StatoCliente, bool Fornitore, string? Telefono,
    string? Email, bool Attivo, List<string> Motivi);

public record DaRicontattareDto(int Id, string NomeCompleto, DateOnly ProssimoContatto, int GiorniRitardo,
    string? Telefono, string? Email, string? UltimaNota);
