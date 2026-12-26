using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Api.Auth;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record DipendenteDto(int Id, string Nome, string Cognome, string Email, RuoloDipendente Ruolo, bool RegistraOre,
    bool Attivo, bool Collegato, decimal OreGiornata, RapportoPersona Rapporto, int? SoggettoId, string? Soggetto);

/// <param name="Rapporto">Assente: Dipendente in creazione, quello attuale in modifica (un'app non aggiornata non lo cambia).</param>
/// <param name="SoggettoId">Il fornitore a cui è collegato un collaboratore; per un dipendente si ignora.</param>
public record DipendenteRequest(string Nome, string Cognome, string Email, RuoloDipendente Ruolo, bool RegistraOre,
    decimal OreGiornata = 8m, RapportoPersona? Rapporto = null, int? SoggettoId = null);

/// <summary>Solo il nome: è quanto vede l'Ufficio, senza email né costi.</summary>
public record NomeDipendenteDto(int Id, string Nome, string Cognome, RapportoPersona Rapporto);

public record CostoDto(int Id, DateOnly Dal, decimal CostoOrario);
public record CostoRequest(DateOnly? Dal, decimal? CostoOrario);

public sealed class DipendenteValidator : AbstractValidator<DipendenteRequest>
{
    public DipendenteValidator()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Cognome).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Ruolo).IsInEnum();
        RuleFor(x => x.Rapporto).IsInEnum().WithMessage("Rapporto non valido");
        RuleFor(x => x.OreGiornata).GreaterThan(0m).LessThanOrEqualTo(24m).WithMessage("Tra 0 e 24 ore")
            .PrecisionScale(4, 2, true).WithMessage("Al massimo 2 decimali");
    }
}

public sealed class CostoValidator : AbstractValidator<CostoRequest>
{
    public CostoValidator()
    {
        RuleFor(x => x.Dal).NotNull().WithMessage("La decorrenza è obbligatoria");
        RuleFor(x => x.CostoOrario).NotNull().WithMessage("Il costo orario è obbligatorio")
            .GreaterThan(0m).WithMessage("Il costo orario deve essere maggiore di zero")
            .PrecisionScale(12, 4, true).WithMessage("Al massimo 4 decimali e 8 cifre intere");
    }
}

public static class DipendentiEndpoints
{
    public const string UltimoAmministratore = "Deve restare almeno un amministratore attivo";
    private const string EmailDuplicata = "Email già usata da un altro dipendente dell'azienda";
    private const string CostoDuplicato = "Esiste già un costo con questa decorrenza";

    private static readonly Ordinamenti<Dipendente> Ordinamenti = new Ordinamenti<Dipendente>(d => d.Id)
        .Campo("cognome", d => d.Cognome, d => d.Nome)
        .Campo("nome", d => d.Nome, d => d.Cognome)
        .Campo("email", d => d.Email)
        .Campo("ruolo", d => d.Ruolo, d => d.Cognome);

    public static void MapDipendenti(this RouteGroupBuilder g)
    {
        g.MapGet("/", ([AsParameters] ParametriElenco p, RapportoPersona? rapporto, AllestimentiDbContext db,
            CancellationToken ct) =>
            db.Dipendenti.AsNoTracking()
                .Where(d => (!p.SoloAttivi || d.Attivo) && (rapporto == null || d.Rapporto == rapporto))
                .Cerca(p.Q, d => d.Cognome + " " + d.Nome, d => d.Nome + " " + d.Cognome, d => d.Email)
                .PaginaAsync(p, Ordinamenti, Dto, ct));

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await LeggiAsync(db, id, ct) is { } d ? Results.Ok(d) : Results.NotFound());

        g.MapPost("/", async (DipendenteRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CacheAccessi cache, CancellationToken ct) =>
        {
            var email = req.Email.Trim().ToLowerInvariant();
            if (await db.Dipendenti.AnyAsync(d => d.Email == email, ct)) return Esiti.Conflitto(EmailDuplicata);

            var d = new Dipendente { Email = email, ModificatoDaId = ctx.DipendenteId };
            if (await ApplicaRapportoAsync(d, req, db, ct) is { } errore) return errore;
            Applica(d, req);
            await CollegaAsync(d, db, ct);
            db.Dipendenti.Add(d);
            await db.SaveChangesAsync(ct);
            cache.InvalidaAzienda(ctx.AziendaId);
            return Results.Created($"/api/v1/aziende/{ctx.AziendaId}/admin/dipendenti/{d.Id}", await LeggiAsync(db, d.Id, ct));
        }).Valida<DipendenteRequest>();

        g.MapPut("/{id:int}", async (int id, DipendenteRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CacheAccessi cache, TimeProvider clock, CancellationToken ct) =>
        {
            var d = await db.Dipendenti.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (d is null) return Results.NotFound();

            var email = req.Email.Trim().ToLowerInvariant();
            var cambioEmail = email != d.Email;
            if (cambioEmail && await db.Dipendenti.AnyAsync(x => x.Email == email && x.Id != id, ct))
                return Esiti.Conflitto(EmailDuplicata);
            if (d is { Attivo: true, Ruolo: RuoloDipendente.Amministratore } && req.Ruolo != RuoloDipendente.Amministratore
                && !await AltroAmministratoreAsync(db, id, ct))
                return Esiti.Conflitto(UltimoAmministratore);
            if (await ApplicaRapportoAsync(d, req, db, ct) is { } errore) return errore;

            Applica(d, req);
            if (cambioEmail)
            {
                // Il collegamento all'account riparte dalla nuova email.
                d.Email = email;
                d.UtenteId = null;
                await CollegaAsync(d, db, ct);
                await RevocaInvitiAsync(db, id, clock, ct);
            }
            d.ModificatoDaId = ctx.DipendenteId;
            await db.SaveChangesAsync(ct);
            cache.InvalidaAzienda(ctx.AziendaId);
            return Results.Ok(await LeggiAsync(db, d.Id, ct));
        }).Valida<DipendenteRequest>();

        // Un dipendente non si cancella mai: la DELETE lo disattiva e lo storico resta.
        g.MapDelete("/{id:int}", (int id, AllestimentiDbContext db, ContestoRichiesta ctx, CacheAccessi cache,
            TimeProvider clock, CancellationToken ct) => ImpostaAttivoAsync(id, false, db, ctx, cache, clock, ct));
        g.MapPost("/{id:int}/riattiva", (int id, AllestimentiDbContext db, ContestoRichiesta ctx, CacheAccessi cache,
            TimeProvider clock, CancellationToken ct) => ImpostaAttivoAsync(id, true, db, ctx, cache, clock, ct));

        MapCosti(g);
    }

    /// <summary>/aziende/{aziendaId}/gestione/dipendenti/nomi.</summary>
    public static void MapNomiDipendenti(this RouteGroupBuilder g)
        => g.MapGet("/nomi", async (AllestimentiDbContext db, CancellationToken ct) =>
            await db.Dipendenti.AsNoTracking().Where(d => d.Attivo).OrderBy(d => d.Cognome).ThenBy(d => d.Nome)
                .Select(d => new NomeDipendenteDto(d.Id, d.Nome, d.Cognome, d.Rapporto)).ToListAsync(ct));

    private static void MapCosti(RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}/costi", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            !await db.Dipendenti.AnyAsync(d => d.Id == id, ct)
                ? Results.NotFound()
                : Results.Ok(await db.CostiDipendenti.AsNoTracking().Where(c => c.DipendenteId == id)
                    .OrderByDescending(c => c.Dal).Select(c => new CostoDto(c.Id, c.Dal, c.CostoOrario)).ToListAsync(ct)));

        g.MapPost("/{id:int}/costi", async (int id, CostoRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
        {
            if (!await db.Dipendenti.AnyAsync(d => d.Id == id, ct)) return Results.NotFound();
            var dal = req.Dal!.Value;
            if (await db.CostiDipendenti.AnyAsync(c => c.DipendenteId == id && c.Dal == dal, ct))
                return Esiti.Conflitto(CostoDuplicato);

            var costo = new CostoDipendente
            {
                DipendenteId = id, Dal = dal, CostoOrario = req.CostoOrario!.Value,
                CreatoDaId = ctx.DipendenteId, ModificatoDaId = ctx.DipendenteId,
            };
            db.CostiDipendenti.Add(costo);
            await db.SaveChangesAsync(ct);
            return Results.Created((string?)null, new CostoDto(costo.Id, costo.Dal, costo.CostoOrario));
        }).Valida<CostoRequest>();

        g.MapDelete("/{id:int}/costi/{costoId:int}", async (int id, int costoId, AllestimentiDbContext db,
            CancellationToken ct) =>
            await db.CostiDipendenti.Where(c => c.Id == costoId && c.DipendenteId == id).ExecuteDeleteAsync(ct) > 0
                ? Results.NoContent()
                : Results.NotFound());
    }

    private static readonly System.Linq.Expressions.Expression<Func<Dipendente, DipendenteDto>> Dto = d =>
        new DipendenteDto(d.Id, d.Nome, d.Cognome, d.Email, d.Ruolo, d.RegistraOre,
            d.Attivo, d.UtenteId != null, d.OreGiornata, d.Rapporto, d.SoggettoId,
            d.Soggetto == null ? null : d.Soggetto.NomeCompleto);

    private static Task<DipendenteDto?> LeggiAsync(AllestimentiDbContext db, int id, CancellationToken ct)
        => db.Dipendenti.AsNoTracking().Where(d => d.Id == id).Select(Dto).FirstOrDefaultAsync(ct);

    internal static void Applica(Dipendente d, DipendenteRequest req)
    {
        d.Nome = req.Nome.Trim();
        d.Cognome = req.Cognome.Trim();
        d.Ruolo = req.Ruolo;
        d.RegistraOre = req.RegistraOre;
        d.OreGiornata = req.OreGiornata;
    }

    /// <summary>
    /// Rapporto e fornitore collegato, che l'importazione non ha. Stipendi e prospetto leggono il rapporto attuale:
    /// cambiarlo è solo una correzione, finché non altera dati già consolidati.
    /// </summary>
    private static async Task<IResult?> ApplicaRapportoAsync(Dipendente d, DipendenteRequest req, AllestimentiDbContext db,
        CancellationToken ct)
    {
        var rapporto = req.Rapporto ?? d.Rapporto;
        int? soggettoId = null;
        if (rapporto == RapportoPersona.Collaboratore)
        {
            if (req.Ruolo != RuoloDipendente.Operatore)
                return Esiti.Campo("ruolo", "Un collaboratore ha sempre il ruolo Operatore");
            // Senza il rapporto la richiesta viene da un'app che non conosce neanche il fornitore: resta quello che c'è.
            soggettoId = req.SoggettoId ?? (req.Rapporto is null ? d.SoggettoId : null);
            if (soggettoId is null) return Esiti.Campo("soggettoId", "Indica il fornitore che fattura per il collaboratore");
            // Un fornitore disattivato resta sulle persone che lo hanno già.
            if (soggettoId != d.SoggettoId
                && !await db.Soggetti.AnyAsync(s => s.Id == soggettoId && s.Fornitore && s.Attivo, ct))
                return Esiti.Campo("soggettoId", "Fornitore non valido");
        }
        if (d.Id != 0 && rapporto != d.Rapporto && await MotivoRapportoBloccatoAsync(db, d.Id, rapporto, ct) is { } motivo)
            return Esiti.Conflitto(motivo);
        d.Rapporto = rapporto;
        d.SoggettoId = soggettoId;
        return null;
    }

    private static async Task<string?> MotivoRapportoBloccatoAsync(AllestimentiDbContext db, int id, RapportoPersona nuovo,
        CancellationToken ct)
    {
        const string Inizio = "Il rapporto non si può cambiare: ";
        if (await db.CompensiMensili.AnyAsync(c => c.DipendenteId == id, ct)) return Inizio + "la persona ha compensi mensili";
        var chiusi = db.PeriodiMensili.Where(p => p.Stato == StatoPeriodo.Chiuso);
        if (await db.RegistrazioniOre.AnyAsync(r => r.DipendenteId == id
                && chiusi.Any(p => p.Anno == r.Data.Year && p.Mese == r.Data.Month), ct))
            return Inizio + "la persona ha ore in un mese chiuso";
        if (await db.Assenze.AnyAsync(a => a.DipendenteId == id
                && chiusi.Any(p => p.Anno == a.Data.Year && p.Mese == a.Data.Month), ct))
            return Inizio + "la persona ha assenze in un mese chiuso";
        if (nuovo == RapportoPersona.Collaboratore
            && await db.Assenze.AnyAsync(a => a.DipendenteId == id && a.Tipo != TipoAssenza.Altro, ct))
            return Inizio + "ci sono ferie, permessi, malattia o infortunio. Elimina prima quelle assenze o cambiale in Altro";
        if (nuovo == RapportoPersona.Dipendente && await db.CostiCommessa.AnyAsync(c => c.CollaboratoreId == id, ct))
            return Inizio + "la persona ha compensi a corpo su una commessa";
        return null;
    }

    private static async Task<IResult> ImpostaAttivoAsync(int id, bool attivo, AllestimentiDbContext db,
        ContestoRichiesta ctx, CacheAccessi cache, TimeProvider clock, CancellationToken ct)
    {
        var d = await db.Dipendenti.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (d is null) return Results.NotFound();
        if (!attivo && d is { Attivo: true, Ruolo: RuoloDipendente.Amministratore } && !await AltroAmministratoreAsync(db, id, ct))
            return Esiti.Conflitto(UltimoAmministratore);

        d.Attivo = attivo;
        d.ModificatoDaId = ctx.DipendenteId;
        if (!attivo) await RevocaInvitiAsync(db, id, clock, ct);
        await db.SaveChangesAsync(ct);
        cache.InvalidaAzienda(ctx.AziendaId);
        return Results.NoContent();
    }

    /// <summary>Revoca l'invito aperto del dipendente con la stessa SaveChanges della modifica che la richiede.</summary>
    private static async Task RevocaInvitiAsync(AllestimentiDbContext db, int dipendenteId, TimeProvider clock,
        CancellationToken ct)
    {
        var aperti = await db.InvitiDipendenti
            .Where(i => i.DipendenteId == dipendenteId && i.UsatoIl == null && i.RevocatoIl == null).ToListAsync(ct);
        foreach (var invito in aperti) invito.RevocatoIl = clock.GetUtcNow();
    }

    private static Task<bool> AltroAmministratoreAsync(AllestimentiDbContext db, int escluso, CancellationToken ct)
        => db.Dipendenti.AnyAsync(x => x.Id != escluso && x.Attivo && x.Ruolo == RuoloDipendente.Amministratore, ct);

    /// <summary>
    /// Se esiste già un account con l'email del dipendente lo collega subito, invece di attendere il suo prossimo login;
    /// salvo che quell'account sia già collegato a un altro dipendente della stessa azienda.
    /// </summary>
    internal static async Task CollegaAsync(Dipendente d, AllestimentiDbContext db, CancellationToken ct)
    {
        var utenteId = await db.Utenti.Where(u => u.Email.ToLower() == d.Email)
            .OrderBy(u => u.Id).Select(u => (int?)u.Id).FirstOrDefaultAsync(ct);
        if (utenteId is null) return;
        if (await db.Dipendenti.AnyAsync(x => x.UtenteId == utenteId && x.Id != d.Id, ct)) return;
        d.UtenteId = utenteId;
    }
}
