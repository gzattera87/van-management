using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record ImpostazioniDto(string RagioneSociale, string? PartitaIva, string? CodiceFiscale,
    string? SedeVia, string? SedeCap, string? SedeComune, string? SedeProvincia,
    string? Telefono, string? Email, string? Pec, string? Iban, string? NotePiePagina,
    short ArrotondamentoMinuti = 15, decimal OreGiornata = 8m,
    // Null in scrittura = invariato.
    string? FusoOrario = null,
    // Fattura elettronica. Il regime null in scrittura = invariato.
    string? RegimeFiscale = null, string? ReaUfficio = null, string? ReaNumero = null, decimal? CapitaleSociale = null,
    bool? SocioUnico = null, bool InLiquidazione = false, string? PrefissoFattura = null, short? GiorniPagamento = null,
    // Pianificazione: posti null = nessun controllo; orario null in scrittura = invariato.
    short? PostiOfficina = null, TimeOnly? OrarioPromemoria = null);

public sealed class ImpostazioniValidator : AbstractValidator<ImpostazioniDto>
{
    public ImpostazioniValidator()
    {
        RuleFor(x => x.RagioneSociale).NotEmpty().MaximumLength(120);
        RuleFor(x => x.PartitaIva).Matches(@"^\s*\d{11}\s*$").When(x => !string.IsNullOrWhiteSpace(x.PartitaIva))
            .WithMessage("La partita IVA ha 11 cifre");
        // Persone giuridiche: 11 cifre; persone fisiche: 16 caratteri.
        RuleFor(x => x.CodiceFiscale).Matches(@"^\s*(\d{11}|[A-Za-z0-9]{16})\s*$")
            .When(x => !string.IsNullOrWhiteSpace(x.CodiceFiscale)).WithMessage("Il codice fiscale ha 16 caratteri o 11 cifre");
        RuleFor(x => x.SedeVia).MaximumLength(150);
        RuleFor(x => x.SedeCap).Matches(@"^\s*\d{5}\s*$").When(x => !string.IsNullOrWhiteSpace(x.SedeCap))
            .WithMessage("Il CAP ha 5 cifre");
        RuleFor(x => x.SedeComune).MaximumLength(80);
        RuleFor(x => x.SedeProvincia).Matches(@"^\s*[A-Za-z]{2}\s*$").When(x => !string.IsNullOrWhiteSpace(x.SedeProvincia))
            .WithMessage("La provincia è la sigla di 2 lettere");
        RuleFor(x => x.Telefono).MaximumLength(30);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Pec).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Pec));
        RuleFor(x => x.Iban).Must(i => IbanValido(NormalizzaIban(i)!)).When(x => !string.IsNullOrWhiteSpace(x.Iban))
            .WithMessage("IBAN non valido");
        RuleFor(x => x.NotePiePagina).MaximumLength(500);
        RuleFor(x => x.ArrotondamentoMinuti).Must(m => Azienda.ArrotondamentiAmmessi.Contains(m))
            .WithMessage($"Valori ammessi: {string.Join(", ", Azienda.ArrotondamentiAmmessi)} minuti");
        RuleFor(x => x.OreGiornata).GreaterThan(0m).LessThanOrEqualTo(24m).WithMessage("Tra 0 e 24 ore")
            .PrecisionScale(4, 2, true).WithMessage("Al massimo 2 decimali");
        RuleFor(x => x.RegimeFiscale).Matches(@"^RF(0[1-9]|1[0-9]|20)$").When(x => x.RegimeFiscale is not null)
            .WithMessage("Regime fiscale non valido (da RF01 a RF20)");
        RuleFor(x => x.ReaUfficio).Matches(@"^\s*[A-Za-z]{2}\s*$").When(x => !string.IsNullOrWhiteSpace(x.ReaUfficio))
            .WithMessage("L'ufficio REA è la sigla di 2 lettere della provincia");
        RuleFor(x => x.ReaNumero).MaximumLength(20);
        RuleFor(x => x.CapitaleSociale).Importo(12, 2);
        RuleFor(x => x.PrefissoFattura).MaximumLength(6).WithMessage("Il prefisso ha al massimo 6 caratteri")
            .Matches(@"^[A-Za-z0-9 _.\-]*$").WithMessage("Il prefisso ammette lettere, cifre, spazio, punto e trattino");
        RuleFor(x => x.GiorniPagamento).InclusiveBetween((short)0, (short)365).When(x => x.GiorniPagamento is not null)
            .WithMessage("Tra 0 e 365 giorni");
        RuleFor(x => x.PostiOfficina).InclusiveBetween((short)1, (short)200).When(x => x.PostiOfficina is not null)
            .WithMessage("Tra 1 e 200 veicoli");
        // Il servizio che invia i promemoria passa tra le 8 e le 19.
        RuleFor(x => x.OrarioPromemoria).InclusiveBetween(new TimeOnly(8, 0), new TimeOnly(19, 0))
            .When(x => x.OrarioPromemoria is not null).WithMessage("Tra le 8 e le 19");
        RuleFor(x => x.FusoOrario).MaximumLength(40)
            .Must(f => TimeZoneInfo.TryFindSystemTimeZoneById(f!, out _)).When(x => x.FusoOrario is not null)
            .WithMessage("Fuso orario non riconosciuto");
    }

    public static string? NormalizzaIban(string? iban)
        => string.IsNullOrWhiteSpace(iban) ? null : iban.Replace(" ", "").ToUpperInvariant();

    /// <summary>Forma e cifre di controllo (ISO 13616, resto 97); l'IBAN italiano ha 27 caratteri.</summary>
    public static bool IbanValido(string iban)
    {
        if (iban.Length is < 15 or > 34 || !iban.All(char.IsAsciiLetterOrDigit)) return false;
        if (!char.IsAsciiLetter(iban[0]) || !char.IsAsciiLetter(iban[1])
            || !char.IsAsciiDigit(iban[2]) || !char.IsAsciiDigit(iban[3])) return false;
        if (iban.StartsWith("IT", StringComparison.Ordinal) && iban.Length != 27) return false;
        var resto = 0;
        foreach (var c in string.Concat(iban.AsSpan(4), iban.AsSpan(0, 4)))
        {
            var valore = char.IsAsciiDigit(c) ? c - '0' : c - 'A' + 10;
            resto = (resto * (valore > 9 ? 100 : 10) + valore) % 97;
        }
        return resto == 1;
    }
}

/// <param name="UltimaCopia">Data dell'ultimo backup riuscito; null se non ce n'è o l'archivio non risponde.</param>
/// <param name="Vecchia">Nessuna copia nelle ultime 48 ore.</param>
public record BackupDto(DateTimeOffset? UltimaCopia, bool Vecchia);

public static class StatoBackup
{
    public const string Prefisso = "backup/giornalieri/";
    public static readonly TimeSpan EtaMassima = TimeSpan.FromHours(48);

    public static async Task<BackupDto> LeggiAsync(IArchivioFile archivio, DateTimeOffset adesso, CancellationToken ct)
    {
        // Un file vuoto è una copia fallita.
        var ultima = (await archivio.ElencaAsync(Prefisso, ct)).Where(f => f.Dimensione > 0)
            .Select(f => (DateTimeOffset?)f.ModificatoIl).Max();
        return new BackupDto(ultima, ultima is null || adesso - ultima > EtaMassima);
    }
}

public static class ImpostazioniEndpoints
{
    public static void MapImpostazioni(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
            Dto(await db.Aziende.AsNoTracking().FirstAsync(a => a.Id == ctx.AziendaId, ct)));

        g.MapPut("/", async (ImpostazioniDto req, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var a = await db.Aziende.FirstAsync(x => x.Id == ctx.AziendaId, ct);
            a.RagioneSociale = req.RagioneSociale.Trim();
            a.PartitaIva = Pulito(req.PartitaIva);
            a.CodiceFiscale = Pulito(req.CodiceFiscale)?.ToUpperInvariant();
            a.SedeVia = Pulito(req.SedeVia);
            a.SedeCap = Pulito(req.SedeCap);
            a.SedeComune = Pulito(req.SedeComune);
            a.SedeProvincia = Pulito(req.SedeProvincia)?.ToUpperInvariant();
            a.Telefono = Pulito(req.Telefono);
            a.Email = Pulito(req.Email);
            a.Pec = Pulito(req.Pec);
            a.Iban = ImpostazioniValidator.NormalizzaIban(req.Iban);
            a.NotePiePagina = Pulito(req.NotePiePagina);
            a.ArrotondamentoMinuti = req.ArrotondamentoMinuti;
            a.OreGiornata = req.OreGiornata;
            if (req.FusoOrario is { } fuso) a.FusoOrario = fuso.Trim();
            if (req.RegimeFiscale is { } regime) a.RegimeFiscale = regime;
            a.ReaUfficio = Pulito(req.ReaUfficio)?.ToUpperInvariant();
            a.ReaNumero = Pulito(req.ReaNumero);
            a.CapitaleSociale = req.CapitaleSociale;
            a.SocioUnico = req.SocioUnico;
            a.InLiquidazione = req.InLiquidazione;
            a.PrefissoFattura = Pulito(req.PrefissoFattura);
            if (req.GiorniPagamento is { } giorni) a.GiorniPagamento = giorni;
            a.PostiOfficina = req.PostiOfficina;
            if (req.OrarioPromemoria is { } orario) a.OrarioPromemoria = orario;
            await db.SaveChangesAsync(ct);
            return Dto(a);
        }).Valida<ImpostazioniDto>();

        g.MapGet("/backup", async (IArchivioFile archivio, TimeProvider clock, ILoggerFactory log, CancellationToken ct) =>
        {
            try
            {
                return await StatoBackup.LeggiAsync(archivio, clock.GetUtcNow(), ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // Archivio non configurato o irraggiungibile: per l'Amministratore è come non avere la copia.
                log.CreateLogger(nameof(StatoBackup)).LogError(e, "Lettura dell'ultimo backup non riuscita");
                return new BackupDto(null, true);
            }
        });

        g.MapPut("/logo", async (IFormFile? file, AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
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

        g.MapDelete("/logo", async (AllestimentiDbContext db, CancellationToken ct) =>
        {
            await db.LoghiAzienda.ExecuteDeleteAsync(ct); // il filtro per azienda vale anche qui
            return Results.NoContent();
        });
    }

    private static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static ImpostazioniDto Dto(Azienda a) => new(a.RagioneSociale, a.PartitaIva, a.CodiceFiscale, a.SedeVia,
        a.SedeCap, a.SedeComune, a.SedeProvincia, a.Telefono, a.Email, a.Pec, a.Iban, a.NotePiePagina,
        a.ArrotondamentoMinuti, a.OreGiornata, a.FusoOrario, a.RegimeFiscale, a.ReaUfficio, a.ReaNumero, a.CapitaleSociale,
        a.SocioUnico, a.InLiquidazione, a.PrefissoFattura, a.GiorniPagamento, a.PostiOfficina, a.OrarioPromemoria);
}

// --- Logo: lo legge ogni dipendente dell'azienda (si carica e si rimuove dalle impostazioni) ---

public record LogoDto(string Versione);

public static class LogoEndpoints
{
    public static void MapLogo(this RouteGroupBuilder g) => g.MapGet("/logo", async (HttpContext http,
        AllestimentiDbContext db, CancellationToken ct) =>
    {
        var logo = await db.LoghiAzienda.AsNoTracking().FirstOrDefaultAsync(ct);
        if (logo is null) return Results.NotFound();
        http.Response.Headers.XContentTypeOptions = "nosniff";
        return RispostaConEtag.GiaAggiornato(http, $"\"{logo.Versione}\"")
            ? Results.StatusCode(StatusCodes.Status304NotModified)
            : Results.Bytes(logo.Contenuto, logo.TipoContenuto);
    });
}

/// <summary>Cache HTTP con ETag e 304.</summary>
public static class RispostaConEtag
{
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
