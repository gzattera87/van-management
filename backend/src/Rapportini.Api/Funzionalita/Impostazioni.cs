using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rapportini.Domain.Entita;
using Rapportini.Domain.Geo;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Geo;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

public record ImpostazioniDto(string RagioneSociale, string? PartitaIva, decimal CostoKmPredefinito, decimal AliquotaIva,
    short ArrotondamentoMinuti, bool ContaAndataRitorno, decimal OreGiornata = 8m,
    // Promemoria giornaliero: ora locale e fuso IANA; null in scrittura = invariati.
    TimeOnly? OrarioPromemoria = null, string? FusoOrario = null,
    // Chiusura delle voci della lista lavori dagli interventi; null in scrittura = invariata.
    ModalitaChiusuraLavori? ModalitaChiusuraLavori = null);

public sealed class ImpostazioniValidator : AbstractValidator<ImpostazioniDto>
{
    public ImpostazioniValidator()
    {
        RuleFor(x => x.RagioneSociale).NotEmpty().MaximumLength(120);
        RuleFor(x => x.PartitaIva).Matches(@"^\d{11}$").When(x => !string.IsNullOrWhiteSpace(x.PartitaIva))
            .WithMessage("La partita IVA ha 11 cifre");
        RuleFor(x => (decimal?)x.CostoKmPredefinito).Importo(6, 3).OverridePropertyName(nameof(ImpostazioniDto.CostoKmPredefinito));
        RuleFor(x => (decimal?)x.AliquotaIva).Importo(4, 2).OverridePropertyName(nameof(ImpostazioniDto.AliquotaIva));
        RuleFor(x => x.ArrotondamentoMinuti).Must(m => Azienda.ArrotondamentiAmmessi.Contains(m))
            .WithMessage($"Valori ammessi: {string.Join(", ", Azienda.ArrotondamentiAmmessi)} minuti");
        RuleFor(x => x.OreGiornata).GreaterThan(0m).LessThanOrEqualTo(24m).WithMessage("Tra 0 e 24 ore")
            .PrecisionScale(4, 2, true).WithMessage("Al massimo 2 decimali");
        RuleFor(x => x.FusoOrario).MaximumLength(40)
            .Must(f => TimeZoneInfo.TryFindSystemTimeZoneById(f!, out _)).When(x => x.FusoOrario is not null)
            .WithMessage("Fuso orario non riconosciuto");
        RuleFor(x => x.ModalitaChiusuraLavori).IsInEnum().WithMessage("Valori ammessi: Totale, Parziale");
    }
}

public record SedeRequest(string Via, string Cap, string Comune, string Provincia);
/// <summary>Sede con le coordinate (null = "Posizione non trovata") e gli indirizzi ancora da ricalcolare.</summary>
public record SedeDto(string? Via, string? Cap, string? Comune, string? Provincia, decimal? Latitudine,
    decimal? Longitudine, int DaRicalcolare);

public sealed class SedeValidator : AbstractValidator<SedeRequest>
{
    public SedeValidator()
    {
        RuleFor(x => x.Via).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Cap).NotEmpty().Matches(@"^\s*\d{5}\s*$").WithMessage("Il CAP ha 5 cifre");
        RuleFor(x => x.Comune).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Provincia).NotEmpty().Matches(@"^\s*[A-Za-z]{2}\s*$").WithMessage("La provincia è la sigla di 2 lettere");
    }
}

public static class ImpostazioniEndpoints
{
    public static void MapImpostazioni(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
            Dto(await db.Aziende.AsNoTracking().FirstAsync(a => a.Id == ctx.AziendaId, ct)));

        g.MapPut("/", async (ImpostazioniDto req, RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var a = await db.Aziende.FirstAsync(x => x.Id == ctx.AziendaId, ct);
            a.RagioneSociale = req.RagioneSociale.Trim();
            a.PartitaIva = string.IsNullOrWhiteSpace(req.PartitaIva) ? null : req.PartitaIva.Trim();
            a.CostoKmPredefinito = req.CostoKmPredefinito;
            a.AliquotaIva = req.AliquotaIva;
            a.ArrotondamentoMinuti = req.ArrotondamentoMinuti;
            a.ContaAndataRitorno = req.ContaAndataRitorno;
            a.OreGiornata = req.OreGiornata;
            if (req.OrarioPromemoria is { } orario) a.OrarioPromemoria = new TimeOnly(orario.Hour, orario.Minute);
            if (req.FusoOrario is { } fuso) a.FusoOrario = fuso.Trim();
            if (req.ModalitaChiusuraLavori is { } modalita) a.ModalitaChiusuraLavori = modalita;
            await db.SaveChangesAsync(ct);
            return Dto(a);
        }).Valida<ImpostazioniDto>();

        g.MapGet("/sede", async (RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var a = await db.Aziende.AsNoTracking().FirstAsync(x => x.Id == ctx.AziendaId, ct);
            return await SedeAsync(a, db, ct);
        });

        g.MapPut("/sede", async (SedeRequest req, RapportiniDbContext db, ContestoRichiesta ctx,
            CalcoloDistanzaService calcolo, TimeProvider clock, CancellationToken ct) =>
        {
            var a = await db.Aziende.FirstAsync(x => x.Id == ctx.AziendaId, ct);
            var cambiata = a.SedeVia is null || a.SedeCap is null || a.SedeComune is null || a.SedeProvincia is null
                           || !string.Equals(a.SedeVia, req.Via.Trim(), StringComparison.OrdinalIgnoreCase)
                           || a.SedeCap != req.Cap.Trim()
                           || !string.Equals(a.SedeComune, req.Comune.Trim(), StringComparison.OrdinalIgnoreCase)
                           || !string.Equals(a.SedeProvincia, req.Provincia.Trim(), StringComparison.OrdinalIgnoreCase);
            a.SedeVia = req.Via.Trim();
            a.SedeCap = req.Cap.Trim();
            a.SedeComune = req.Comune.Trim();
            a.SedeProvincia = req.Provincia.Trim().ToUpperInvariant();

            if (cambiata || a.SedeLatitudine is null)
            {
                Coordinate? c = null;
                try { c = await calcolo.GeocodificaSedeAsync(a, ct); }
                catch (ServizioGeograficoNonDisponibileException) { /* salvata senza coordinate: "Posizione non trovata" */ }
                var coordinateCambiate = c?.Latitudine != a.SedeLatitudine || c?.Longitudine != a.SedeLongitudine;
                a.SedeLatitudine = c?.Latitudine;
                a.SedeLongitudine = c?.Longitudine;
                // Le distanze calcolate prima di questo istante vanno rifatte (ricalcolo a blocchi guidato dall'app).
                if (cambiata || coordinateCambiate) a.SedeModificataIl = CalcoloDistanzaService.AlMicrosecondo(clock.GetUtcNow());
            }
            await db.SaveChangesAsync(ct);
            return await SedeAsync(a, db, ct);
        }).Valida<SedeRequest>();

        g.MapPut("/logo", async (IFormFile? file, RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            if (file is null || file.Length == 0) return Esiti.Campo("file", "Scegli un'immagine");
            if (file.Length > LogoAzienda.DimensioneMassima) return Esiti.Campo("file", "Il logo può pesare al massimo 512 KB");

            using var memoria = new MemoryStream((int)file.Length);
            await file.CopyToAsync(memoria, ct);
            var contenuto = memoria.ToArray();
            if (LogoAzienda.TipoDaFirma(contenuto) is not { } tipo) return Esiti.Campo("file", "Formati ammessi: PNG, JPEG, WebP");

            var logo = await db.LoghiAzienda.FirstOrDefaultAsync(ct);
            if (logo is null) db.LoghiAzienda.Add(logo = new LogoAzienda { CreatoDaId = ctx.DipendenteId });
            logo.Contenuto = contenuto;
            logo.TipoContenuto = tipo;
            logo.Versione = LogoAzienda.CalcolaVersione(contenuto);
            logo.ModificatoDaId = ctx.DipendenteId;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new LogoDto(logo.Versione));
        })
            // Autenticazione Bearer, niente cookie: l'antiforgery non serve.
            .DisableAntiforgery()
            // Un file enorme è rifiutato senza leggerlo tutto; il margine lascia arrivare al messaggio sui 512 KB.
            .WithMetadata(new RequestSizeLimitAttribute(640 * 1024));

        g.MapDelete("/logo", async (RapportiniDbContext db, CancellationToken ct) =>
        {
            await db.LoghiAzienda.ExecuteDeleteAsync(ct); // il filtro per azienda vale anche qui
            return Results.NoContent();
        });
    }

    private static async Task<IResult> SedeAsync(Azienda a, RapportiniDbContext db, CancellationToken ct)
    {
        var daRicalcolare = CalcoloDistanzaService.Sede(a) is null ? 0 : await DistanzeEndpoints.DaRicalcolare(db, a).CountAsync(ct);
        return Results.Ok(new SedeDto(a.SedeVia, a.SedeCap, a.SedeComune, a.SedeProvincia,
            a.SedeLatitudine, a.SedeLongitudine, daRicalcolare));
    }

    private static ImpostazioniDto Dto(Azienda a) => new(a.RagioneSociale, a.PartitaIva, a.CostoKmPredefinito,
        a.AliquotaIva, a.ArrotondamentoMinuti, a.ContaAndataRitorno, a.OreGiornata, a.OrarioPromemoria, a.FusoOrario, a.ModalitaChiusuraLavori);
}

// --- Logo: lo legge ogni dipendente dell'azienda (si carica e si rimuove dalle impostazioni) ---

public record LogoDto(string Versione);

public static class LogoEndpoints
{
    public static void MapLogo(this RouteGroupBuilder g) => g.MapGet("/logo", async (HttpContext http,
        RapportiniDbContext db, CancellationToken ct) =>
    {
        var logo = await db.LoghiAzienda.AsNoTracking().FirstOrDefaultAsync(ct);
        if (logo is null) return Results.NotFound();
        http.Response.Headers.XContentTypeOptions = "nosniff";
        return RispostaConEtag.GiaAggiornato(http, $"\"{logo.Versione}\"")
            ? Results.StatusCode(StatusCodes.Status304NotModified)
            : Results.Bytes(logo.Contenuto, logo.TipoContenuto);
    });
}

// --- Cataloghi per l'inserimento: solo elementi attivi e nessun prezzo ---

public record CatalogoAttivita(int Id, string Nome);
public record CatalogoAttrezzatura(int Id, string Nome, TipoCosto TipoCosto, string UnitaMisura);
public record CatalogoMezzo(int Id, string Nome, string? Targa);
/// <summary>Collega indicabile come presente: solo id e nome, nessun dato economico.</summary>
public record CatalogoCollega(int Id, string Nome, string Cognome);
public record CataloghiDto(List<CatalogoAttivita> Attivita, List<CatalogoAttrezzatura> Attrezzature,
    List<CatalogoMezzo> Mezzi, int PassoMinuti, List<CatalogoCollega> Colleghi);

public static class CataloghiEndpoints
{
    public static void MapCataloghi(this RouteGroupBuilder g) => g.MapGet("/cataloghi", async (HttpContext http,
        RapportiniDbContext db, ContestoRichiesta ctx, IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions> json,
        CancellationToken ct) =>
    {
        return RispostaConEtag.Json(http, json.Value, new CataloghiDto(
            await db.TipiAttivita.AsNoTracking().Where(x => x.Attivo).OrderBy(x => x.Ordine).ThenBy(x => x.Nome)
                .Select(x => new CatalogoAttivita(x.Id, x.Nome)).ToListAsync(ct),
            await db.Attrezzature.AsNoTracking().Where(x => x.Attivo).OrderBy(x => x.Ordine).ThenBy(x => x.Nome)
                .Select(x => new CatalogoAttrezzatura(x.Id, x.Nome, x.TipoCosto, x.UnitaMisura!.Sigla)).ToListAsync(ct),
            await db.Mezzi.AsNoTracking().Where(x => x.Attivo).OrderBy(x => x.Nome)
                .Select(x => new CatalogoMezzo(x.Id, x.Nome, x.Targa)).ToListAsync(ct),
            await db.Aziende.Where(a => a.Id == ctx.AziendaId).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct),
            // Colleghi per "Con me c'erano…": attivi, che registrano ore, escluso chi chiede.
            await db.Dipendenti.AsNoTracking().Where(x => x.Attivo && x.RegistraOre && x.Id != ctx.DipendenteId)
                .OrderBy(x => x.Nome).ThenBy(x => x.Cognome)
                .Select(x => new CatalogoCollega(x.Id, x.Nome, x.Cognome)).ToListAsync(ct)));
    });
}

/// <summary>JSON con ETag (hash del corpo) e 304 se il client ha già la stessa versione.</summary>
public static class RispostaConEtag
{
    public static IResult Json<T>(HttpContext http, Microsoft.AspNetCore.Http.Json.JsonOptions json, T dto)
    {
        var corpo = JsonSerializer.SerializeToUtf8Bytes(dto, json.SerializerOptions);
        return GiaAggiornato(http, $"\"{Convert.ToHexString(SHA256.HashData(corpo))[..32]}\"")
            ? Results.StatusCode(StatusCodes.Status304NotModified)
            : Results.Bytes(corpo, "application/json");
    }

    /// <summary>Imposta gli header di cache e dice se il client ha già la versione <paramref name="etag"/>.</summary>
    public static bool GiaAggiornato(HttpContext http, string etag)
    {
        http.Response.Headers.ETag = etag;
        // Dati per utente autenticato: la cache (anche del service worker) deve sempre rivalidare.
        http.Response.Headers.CacheControl = "private, no-cache";

        var ifNoneMatch = http.Request.Headers.IfNoneMatch.ToString();
        return ifNoneMatch.Split(',').Select(t => t.Trim().Replace("W/", "")).Any(t => t == etag || t == "*");
    }
}
