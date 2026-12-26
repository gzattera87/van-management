using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

/// <summary>/aziende/{aziendaId}/gestione/soggetti: clienti, potenziali e fornitori, contatti e diario.</summary>
public static class SoggettiEndpoints
{
    private const string Duplicato = "Esiste già un soggetto con questa partita IVA o questo codice fiscale";
    /// <summary>Somiglianza (trigrammi, 0–1) oltre la quale due nomi vanno segnalati.</summary>
    private const double SogliaNome = 0.5;
    private const int MassimoSimili = 10;

    private static readonly Ordinamenti<Soggetto> Ordinamenti = new Ordinamenti<Soggetto>(x => x.Id)
        .Campo("nome", x => x.NomeCompleto)
        .Campo("comune", x => x.Comune, x => x.NomeCompleto)
        .Campo("prossimoContatto", x => x.ProssimoContatto, x => x.NomeCompleto);

    private static SoggettoDto Dto(Soggetto x) => new(x.Id, x.Forma, x.StatoCliente, x.Fornitore, x.Denominazione, x.Nome,
        x.Cognome, x.NomeCompleto, x.PartitaIva, x.IdPaese, x.CodiceFiscale, x.CodiceSdi, x.Pec, x.Email, x.Telefono,
        x.Via, x.Cap, x.Comune, x.Provincia, x.ConsegnaDiversa, x.ConsegnaVia, x.ConsegnaCap, x.ConsegnaComune,
        x.ConsegnaProvincia, x.Origine, x.ProssimoContatto, x.Note, x.Attivo, x.ListinoId, x.CondizioneVenditaId,
        x.ModalitaVenditaId, x.CondizioneAcquistoId, x.ModalitaAcquistoId);

    public static void MapSoggetti(this RouteGroupBuilder g)
    {
        g.MapGet("/", async ([AsParameters] ParametriElenco p, [FromQuery] string? ruolo, AllestimentiDbContext db,
            CancellationToken ct) =>
        {
            var q = db.Soggetti.AsNoTracking().Where(x => !p.SoloAttivi || x.Attivo);
            switch (ruolo?.ToLowerInvariant())
            {
                case null or "": break;
                case "cliente": q = q.Where(x => x.StatoCliente == StatoCliente.Cliente); break;
                case "potenziale": q = q.Where(x => x.StatoCliente == StatoCliente.Potenziale); break;
                case "fornitore": q = q.Where(x => x.Fornitore); break;
                default: return Esiti.Campo("ruolo", "Ruolo ammesso: cliente, potenziale o fornitore");
            }
            return await q
                .Cerca(p.Q, x => x.NomeCompleto, x => x.PartitaIva, x => x.CodiceFiscale, x => x.Email, x => x.Telefono,
                    x => x.Comune)
                .PaginaAsync(p, Ordinamenti, x => new SoggettoDto(x.Id, x.Forma, x.StatoCliente, x.Fornitore,
                    x.Denominazione, x.Nome, x.Cognome, x.NomeCompleto, x.PartitaIva, x.IdPaese, x.CodiceFiscale,
                    x.CodiceSdi, x.Pec, x.Email, x.Telefono, x.Via, x.Cap, x.Comune, x.Provincia, x.ConsegnaDiversa,
                    x.ConsegnaVia, x.ConsegnaCap, x.ConsegnaComune, x.ConsegnaProvincia, x.Origine, x.ProssimoContatto,
                    x.Note, x.Attivo, x.ListinoId, x.CondizioneVenditaId, x.ModalitaVenditaId, x.CondizioneAcquistoId,
                    x.ModalitaAcquistoId), ct);
        });

        g.MapGet("/simili", SimiliAsync);
        g.MapGet("/da-ricontattare", DaRicontattareAsync);

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.Soggetti.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? Results.Ok(Dto(x))
                : Results.NotFound());

        g.MapPost("/", (SoggettoRequest req, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
            SalvaAsync(new Soggetto(), req, db, ctx, ct)).Valida<SoggettoRequest>();

        g.MapPut("/{id:int}", async (int id, SoggettoRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
            await db.Soggetti.FirstOrDefaultAsync(x => x.Id == id, ct) is { } x
                ? await SalvaAsync(x, req, db, ctx, ct)
                : Results.NotFound()).Valida<SoggettoRequest>();

        // Con documenti o veicoli → disattivazione; altrimenti si cancella davvero, con contatti e diario (dati personali).
        g.MapDelete("/{id:int}", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx, IVerificaUtilizzo verifica,
            CancellationToken ct) =>
        {
            if (await db.Soggetti.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
            if (await verifica.InUsoAsync(TipoAnagrafica.Soggetto, id, ct))
            {
                x.Attivo = false;
                x.ProssimoContatto = null;
                x.Firma(ctx, false);
                await db.SaveChangesAsync(ct);
                return Results.Ok(new { disattivato = true });
            }
            db.Soggetti.Remove(x);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        // Contatti, diario e documenti restano: cambia solo lo stato.
        g.MapPost("/{id:int}/diventa-cliente", async (int id, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
        {
            if (await db.Soggetti.FirstOrDefaultAsync(x => x.Id == id, ct) is not { } x) return Results.NotFound();
            x.StatoCliente = StatoCliente.Cliente;
            x.Firma(ctx, false);
            await db.SaveChangesAsync(ct);
            return Results.Ok(Dto(x));
        });

        g.MapContattiENote();
    }

    private static async Task<IResult> SalvaAsync(Soggetto x, SoggettoRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CancellationToken ct)
    {
        var nuovo = x.Id == 0;
        var paese = req.Paese;
        var partitaIva = req.PartitaIvaPulita;
        var codiceFiscale = req.CodiceFiscalePulito;

        if (partitaIva is not null
            && await db.Soggetti.AsNoTracking().FirstOrDefaultAsync(
                s => s.Id != x.Id && s.IdPaese == paese && s.PartitaIva == partitaIva, ct) is { } conIva)
            return GiaEsistente("Esiste già un soggetto con questa partita IVA", conIva);
        if (codiceFiscale is not null
            && await db.Soggetti.AsNoTracking().FirstOrDefaultAsync(
                s => s.Id != x.Id && s.CodiceFiscale == codiceFiscale, ct) is { } conCodice)
            return GiaEsistente("Esiste già un soggetto con questo codice fiscale", conCodice);

        if (await db.VerificaListinoAsync(req.ListinoId, x.ListinoId, ct) is { } errore) return errore;

        // Le vendite valgono per clienti e potenziali, gli acquisti per i fornitori: il resto non si conserva.
        var cliente = req.StatoCliente is not null;
        int? condizioneVendita = cliente ? req.CondizioneVenditaId : null, modalitaVendita = cliente ? req.ModalitaVenditaId : null,
            condizioneAcquisto = req.Fornitore ? req.CondizioneAcquistoId : null,
            modalitaAcquisto = req.Fornitore ? req.ModalitaAcquistoId : null;
        var erroreScelta =
            (await PagamentoProposto.CondizioneAsync(db, condizioneVendita, x.CondizioneVenditaId, "condizioneVenditaId", ct)).Errore
            ?? (await PagamentoProposto.ModalitaAsync(db, modalitaVendita, x.ModalitaVenditaId, "modalitaVenditaId", ct)).Errore
            ?? (await PagamentoProposto.CondizioneAsync(db, condizioneAcquisto, x.CondizioneAcquistoId, "condizioneAcquistoId", ct)).Errore
            ?? (await PagamentoProposto.ModalitaAsync(db, modalitaAcquisto, x.ModalitaAcquistoId, "modalitaAcquistoId", ct)).Errore;
        if (erroreScelta is not null) return erroreScelta;

        if (x.Fornitore && !req.Fornitore
            && await db.Dipendenti.Where(d => d.SoggettoId == x.Id).OrderBy(d => d.Cognome).ThenBy(d => d.Nome)
                .Select(d => d.Nome + " " + d.Cognome).ToListAsync(ct) is { Count: > 0 } collaboratori)
            return Esiti.Conflitto($"Deve restare fornitore: è collegato a {string.Join(", ", collaboratori)}");

        Applica(x, req);
        // Fuori da Applica: l'importazione non ha il listino e non deve toglierlo.
        x.ListinoId = req.ListinoId;
        x.CondizioneVenditaId = condizioneVendita;
        x.ModalitaVenditaId = modalitaVendita;
        x.CondizioneAcquistoId = condizioneAcquisto;
        x.ModalitaAcquistoId = modalitaAcquisto;
        x.Firma(ctx, nuovo);
        if (nuovo) db.Soggetti.Add(x);
        if (await db.SalvaOConflittoAsync(Duplicato, ct) is { } conflitto) return conflitto;
        // Le colonne calcolate (nome completo) si rileggono dal database.
        await db.Entry(x).ReloadAsync(ct);
        return nuovo ? Results.Created((string?)null, Dto(x)) : Results.Ok(Dto(x));
    }

    /// <summary>409 che dice quale soggetto ha già quel dato, così l'app può aprirlo.</summary>
    private static IResult GiaEsistente(string motivo, Soggetto altro) => Results.Problem(statusCode: 409,
        type: "conflitto", title: $"{motivo}: {altro.NomeCompleto}{(altro.Attivo ? "" : " (disattivato)")}",
        extensions: new Dictionary<string, object?> { ["soggettoId"] = altro.Id });

    /// <summary>Copia sul soggetto una richiesta già validata (usata anche dall'importazione).</summary>
    internal static void Applica(Soggetto x, SoggettoRequest req)
    {
        static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        var privato = req.Forma == FormaSoggetto.Privato;

        x.Forma = req.Forma;
        x.StatoCliente = req.StatoCliente;
        x.Fornitore = req.Fornitore;
        x.Denominazione = privato ? null : Pulito(req.Denominazione);
        x.Nome = privato ? Pulito(req.Nome) : null;
        x.Cognome = privato ? Pulito(req.Cognome) : null;
        x.PartitaIva = req.PartitaIvaPulita;
        x.IdPaese = req.Paese;
        x.CodiceFiscale = req.CodiceFiscalePulito;
        x.CodiceSdi = Pulito(req.CodiceSdi)?.ToUpperInvariant();
        x.Pec = Pulito(req.Pec);
        x.Email = Pulito(req.Email);
        x.Telefono = Pulito(req.Telefono);
        x.Via = Pulito(req.Via);
        x.Cap = Pulito(req.Cap);
        x.Comune = Pulito(req.Comune);
        x.Provincia = Pulito(req.Provincia)?.ToUpperInvariant();
        x.ConsegnaDiversa = req.ConsegnaDiversa;
        x.ConsegnaVia = req.ConsegnaDiversa ? Pulito(req.ConsegnaVia) : null;
        x.ConsegnaCap = req.ConsegnaDiversa ? Pulito(req.ConsegnaCap) : null;
        x.ConsegnaComune = req.ConsegnaDiversa ? Pulito(req.ConsegnaComune) : null;
        x.ConsegnaProvincia = req.ConsegnaDiversa ? Pulito(req.ConsegnaProvincia)?.ToUpperInvariant() : null;
        x.Origine = Pulito(req.Origine);
        x.ProssimoContatto = req.ProssimoContatto;
        x.Note = Pulito(req.Note);
        x.Attivo = req.Attivo ?? x.Attivo;
    }

    /// <summary>Stessa email, stesso telefono o nome simile: si segnala, non si blocca.</summary>
    private static async Task<List<SoggettoSimileDto>> SimiliAsync([FromQuery] string? nome, [FromQuery] string? email,
        [FromQuery] string? telefono, [FromQuery] int? escludi, AllestimentiDbContext db, CancellationToken ct)
    {
        var n = nome?.Trim() ?? "";
        var e = email?.Trim().ToLower() ?? "";
        var cifre = string.Concat((telefono ?? "").Where(char.IsAsciiDigit));
        if (cifre.Length > 10) cifre = cifre[^10..];
        // Meno di 6 cifre non identificano un numero.
        if (cifre.Length < 6) cifre = "";
        if (n.Length < 3 && e == "" && cifre == "") return [];
        var salta = escludi ?? 0;

        var trovati = await db.Soggetti.AsNoTracking()
            .Where(x => x.Id != salta)
            .Select(x => new
            {
                x.Id, x.NomeCompleto, x.StatoCliente, x.Fornitore, x.Telefono, x.Email, x.Attivo,
                StessaEmail = e != "" && x.Email != null && x.Email.ToLower() == e,
                StessoTelefono = cifre != "" && x.TelefonoCifre == cifre,
                NomeSimile = n.Length >= 3 && EF.Functions.TrigramsSimilarity(
                    AllestimentiDbContext.SenzaAccenti(x.NomeCompleto), AllestimentiDbContext.SenzaAccenti(n)) >= SogliaNome,
            })
            .Where(x => x.StessaEmail || x.StessoTelefono || x.NomeSimile)
            .OrderByDescending(x => x.StessaEmail || x.StessoTelefono).ThenBy(x => x.NomeCompleto).ThenBy(x => x.Id)
            .Take(MassimoSimili)
            .ToListAsync(ct);

        return [.. trovati.Select(x =>
        {
            var motivi = new List<string>();
            if (x.StessoTelefono) motivi.Add("telefono");
            if (x.StessaEmail) motivi.Add("email");
            if (x.NomeSimile) motivi.Add("nome");
            return new SoggettoSimileDto(x.Id, x.NomeCompleto, x.StatoCliente, x.Fornitore, x.Telefono, x.Email, x.Attivo,
                motivi);
        })];
    }

    /// <summary>Soggetti attivi da ricontattare entro oggi (ora dell'azienda), dai più in ritardo.</summary>
    private static async Task<List<DaRicontattareDto>> DaRicontattareAsync(AllestimentiDbContext db, TimeProvider clock,
        IAziendaCorrente azienda, CancellationToken ct)
    {
        var oggi = await db.OggiAsync(azienda.Id, clock, ct);
        var righe = await db.Soggetti.AsNoTracking()
            .Where(x => x.Attivo && x.ProssimoContatto != null && x.ProssimoContatto <= oggi)
            .OrderBy(x => x.ProssimoContatto).ThenBy(x => x.NomeCompleto).ThenBy(x => x.Id)
            .Select(x => new
            {
                x.Id, x.NomeCompleto, Data = x.ProssimoContatto!.Value, x.Telefono, x.Email,
                Nota = db.NoteSoggetto.Where(n => n.SoggettoId == x.Id)
                    .OrderByDescending(n => n.Data).ThenByDescending(n => n.Id).Select(n => n.Testo).FirstOrDefault(),
            })
            .ToListAsync(ct);
        return [.. righe.Select(x => new DaRicontattareDto(x.Id, x.NomeCompleto, x.Data, oggi.DayNumber - x.Data.DayNumber,
            x.Telefono, x.Email, x.Nota))];
    }
}
