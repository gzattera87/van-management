using FluentValidation;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Api.Funzionalita;

// --- Cosa ordinare ---

/// <param name="DataBisogno">Primo arrivo previsto tra le commesse che lo impegnano, meno i giorni di consegna.</param>
public record FabbisognoRigaDto(int ArticoloId, string Codice, string Descrizione, string Unita, decimal Impegnato,
    decimal? ScortaMinima, decimal Giacenza, decimal InArrivo, decimal DaOrdinare, string? CodiceFornitore,
    decimal? Prezzo, DateOnly? DataBisogno);

/// <param name="FornitoreId">Null per gli articoli senza un fornitore preferito attivo.</param>
public record FabbisognoFornitoreDto(int? FornitoreId, string? Fornitore, List<FabbisognoRigaDto> Righe);

/// <param name="Quantita">Null: quella da ordinare calcolata.</param>
public record RigaDaFabbisognoRequest(int ArticoloId, decimal? Quantita = null);

public record OrdineDaFabbisognoRequest(int FornitoreId, List<RigaDaFabbisognoRequest>? Righe);

// --- Ordini ---

/// <summary>Descrizione, unità, codice e prezzo mancanti si copiano dall'articolo.</summary>
public record RigaOrdineRequest(int? ArticoloId, int? CommessaId, string? CodiceFornitore, string? Descrizione,
    string? UnitaMisura, decimal Quantita, decimal? PrezzoUnitario, decimal ScontoPercento = 0);

public record OrdineRequest(int FornitoreId, DateOnly? Data, DateOnly? ConsegnaPrevista, string? Note,
    List<RigaOrdineRequest>? Righe, uint Xmin = 0);

public record InviaOrdineRequest(uint? Xmin = null);

public record OrdineElencoDto(int Id, short Anno, int Numero, StatoOrdine Stato, int FornitoreId, string Fornitore,
    DateOnly Data, DateOnly? ConsegnaPrevista, decimal Totale, bool InRitardo, bool RicevutoInParte);

public record RigaOrdineDto(int Id, int? ArticoloId, string? Codice, bool Gestito, int? CommessaId, string? Commessa,
    string? CodiceFornitore, string Descrizione, string? UnitaMisura, decimal Quantita, decimal PrezzoUnitario,
    decimal ScontoPercento, decimal Importo, decimal Ricevuto, decimal CostoNetto);

public record RigaArrivoDto(int RigaOrdineId, string Descrizione, decimal Quantita, decimal CostoUnitario);

public record ArrivoDto(int Id, DateOnly Data, string? RiferimentoDdt, bool Annullato, string? Autore,
    DateTimeOffset CreatoIl, List<RigaArrivoDto> Righe);

public record OrdineDto(int Id, short Anno, int Numero, StatoOrdine Stato, int FornitoreId, string Fornitore,
    DateOnly Data, DateOnly? ConsegnaPrevista, string? Note, decimal Totale, DateTimeOffset? InviatoIl, bool InRitardo,
    uint Xmin, List<RigaOrdineDto> Righe, List<ArrivoDto> Arrivi);

public record RigaOrdinePropostaDto(int ArticoloId, string Codice, string Descrizione, string Unita,
    string? CodiceFornitore, decimal Prezzo);

// --- Arrivi ---

/// <param name="CostoUnitario">Netto di sconto; null: quello della riga d'ordine.</param>
public record RigaArrivoRequest(int RigaOrdineId, decimal Quantita, decimal? CostoUnitario = null);

/// <param name="Conferma">Serve se arriva più dell'ordinato.</param>
public record ArrivoRequest(DateOnly? Data, string? RiferimentoDdt, List<RigaArrivoRequest>? Righe, bool Conferma = false);

/// <summary>Il prezzo registrato per il fornitore è diverso dal costo arrivato: si propone, non si cambia da soli.</summary>
public record PrezzoDaAggiornareDto(int ArticoloId, string Codice, string Descrizione, int FornitoreId,
    decimal PrezzoAttuale, decimal PrezzoNuovo, string? CodiceFornitore, short? GiorniConsegna, bool Preferito);

public record EsitoArrivoDto(OrdineDto Ordine, List<PrezzoDaAggiornareDto> PrezziDaAggiornare);

// --- Scheda commessa ---

/// <param name="DaPrelevare">Previsto dal budget e non ancora prelevato.</param>
/// <param name="Mancante">La parte di DaPrelevare che la giacenza non copre.</param>
public record MaterialeMancanteDto(int ArticoloId, string Codice, string Descrizione, string Unita, decimal DaPrelevare,
    decimal Giacenza, decimal InArrivo, DateOnly? ConsegnaPrevista, decimal Mancante);

/// <summary>Riga ordinata per la commessa.</summary>
public record OrdinatoCommessaDto(int OrdineId, short Anno, int Numero, StatoOrdine Stato, string Fornitore,
    string Descrizione, string? Unita, decimal Quantita, decimal Ricevuto, DateOnly? ConsegnaPrevista);

public record AcquistiCommessaDto(List<MaterialeMancanteDto> Materiali, List<OrdinatoCommessaDto> Ordinati);

public sealed class OrdineValidator : AbstractValidator<OrdineRequest>
{
    public OrdineValidator()
    {
        RuleFor(x => x.Note).MaximumLength(2000);
        RuleFor(x => x.Righe).Must(r => r is null || r.Count <= 200).WithMessage("Al massimo 200 righe");
        RuleForEach(x => x.Righe).ChildRules(r =>
        {
            r.RuleFor(x => x.Quantita).GreaterThan(0).WithMessage("La quantità deve essere maggiore di zero")
                .PrecisionScale(10, 3, true).WithMessage("Al massimo 3 decimali e 7 cifre intere");
            r.RuleFor(x => x.PrezzoUnitario).Importo(12, 4);
            r.RuleFor(x => x.ScontoPercento).InclusiveBetween(0, 100).WithMessage("Lo sconto va da 0 a 100")
                .PrecisionScale(5, 2, true).WithMessage("Al massimo 2 decimali");
            r.RuleFor(x => x.CodiceFornitore).MaximumLength(40);
            r.RuleFor(x => x.Descrizione).MaximumLength(200);
            r.RuleFor(x => x.UnitaMisura).MaximumLength(15);
            r.RuleFor(x => x.Descrizione).Must(d => !string.IsNullOrWhiteSpace(d)).When(x => x.ArticoloId is null)
                .WithMessage("Scrivi la descrizione");
        });
    }
}

public sealed class OrdineDaFabbisognoValidator : AbstractValidator<OrdineDaFabbisognoRequest>
{
    public OrdineDaFabbisognoValidator()
    {
        RuleFor(x => x.Righe).NotEmpty().WithMessage("Scegli almeno un articolo")
            .Must(r => r is null || r.Count <= 200).WithMessage("Al massimo 200 righe")
            .Must(r => r is null || r.Select(x => x.ArticoloId).Distinct().Count() == r.Count)
            .WithMessage("Articoli ripetuti");
        RuleForEach(x => x.Righe).ChildRules(r => r.RuleFor(x => x.Quantita!.Value)
            .GreaterThan(0).WithMessage("La quantità deve essere maggiore di zero")
            .PrecisionScale(10, 3, true).WithMessage("Al massimo 3 decimali e 7 cifre intere")
            .When(x => x.Quantita is not null).OverridePropertyName("Quantita"));
    }
}

public sealed class ArrivoValidator : AbstractValidator<ArrivoRequest>
{
    public ArrivoValidator()
    {
        RuleFor(x => x.RiferimentoDdt).MaximumLength(60);
        RuleFor(x => x.Righe).NotEmpty().WithMessage("Indica cosa è arrivato")
            .Must(r => r is null || r.Count <= 200).WithMessage("Al massimo 200 righe")
            .Must(r => r is null || r.Select(x => x.RigaOrdineId).Distinct().Count() == r.Count)
            .WithMessage("Righe ripetute");
        RuleForEach(x => x.Righe).ChildRules(r =>
        {
            r.RuleFor(x => x.Quantita).GreaterThan(0).WithMessage("La quantità deve essere maggiore di zero")
                .PrecisionScale(10, 3, true).WithMessage("Al massimo 3 decimali e 7 cifre intere");
            r.RuleFor(x => x.CostoUnitario).Importo(12, 4);
        });
    }
}
