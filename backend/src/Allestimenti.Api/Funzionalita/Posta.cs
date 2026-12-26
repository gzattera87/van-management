using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.Posta;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;
using Allestimenti.Infrastructure.Posta;

namespace Allestimenti.Api.Funzionalita;

/// <param name="Password">Null o vuota = resta quella salvata.</param>
public record ImpostazioniPostaRequest(ProviderPosta Provider, string Server, int Porta, string Utente, string Mittente,
    string? NomeMittente = null, string? Ccn = null, string? Password = null)
{
    public override string ToString() => $"{Utente}@{Server}:{Porta}";
}

public record ImpostazioniPostaDto(ProviderPosta Provider, string Server, int Porta, string Utente, string Mittente,
    string? NomeMittente, string? Ccn, bool PasswordImpostata);

public static class IndirizzoEmail
{
    /// <summary>Un solo indirizzo, senza nome, con chiocciola e dominio.</summary>
    public static bool Valido(string? testo)
    {
        if (testo?.Trim() is not { Length: > 0 and <= 254 } t || t.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            return false;
        var chiocciola = t.LastIndexOf('@');
        return chiocciola > 0 && chiocciola < t.Length - 1 && MailboxAddress.TryParse(t, out var m) && m.Address == t;
    }
}

public sealed class ImpostazioniPostaValidator : AbstractValidator<ImpostazioniPostaRequest>
{
    public ImpostazioniPostaValidator()
    {
        RuleFor(x => x.Provider).IsInEnum().WithMessage("Scegli il provider");
        RuleFor(x => x.Server).NotEmpty().WithMessage("Indica il server").MaximumLength(120)
            .Matches(@"^\s*[A-Za-z0-9.\-]+\s*$").WithMessage("Il server è un nome come smtp.gmail.com");
        RuleFor(x => x.Porta).Must(p => ImpostazioniPosta.PorteAmmesse.Contains(p)).WithMessage("La porta è 587 o 465");
        RuleFor(x => x.Utente).NotEmpty().WithMessage("Indica l'utente").MaximumLength(254);
        RuleFor(x => x.Mittente).Must(IndirizzoEmail.Valido).WithMessage("Indirizzo email non valido");
        RuleFor(x => x.NomeMittente).MaximumLength(120)
            .Must(n => n is null || !n.Any(char.IsControl)).WithMessage("Caratteri non ammessi");
        RuleFor(x => x.Ccn).Must(IndirizzoEmail.Valido).When(x => !string.IsNullOrWhiteSpace(x.Ccn))
            .WithMessage("Indica un solo indirizzo email valido");
        RuleFor(x => x.Password).MaximumLength(200);
    }
}

public static class PostaEndpoints
{
    public const string NonConfigurata = "La posta non è configurata: l'Amministratore la imposta in Impostazioni › Posta";

    public static void MapImpostazioniPosta(this RouteGroupBuilder g)
    {
        g.MapGet("/posta", async (AllestimentiDbContext db, CancellationToken ct) =>
            await db.ImpostazioniPosta.AsNoTracking().FirstOrDefaultAsync(ct) is { } p
                ? Results.Ok(Dto(p)) : Results.NoContent());

        g.MapPut("/posta", SalvaAsync).Valida<ImpostazioniPostaRequest>();
        g.MapPost("/posta/prova", ProvaAsync);
    }

    private static async Task<IResult> SalvaAsync(ImpostazioniPostaRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, CifraturaPosta cifratura, CancellationToken ct)
    {
        var p = await db.ImpostazioniPosta.FirstOrDefaultAsync(ct);
        var nuova = p is null;
        var server = req.Server.Trim();
        var utente = req.Utente.Trim();
        var password = string.IsNullOrEmpty(req.Password) ? null : req.Password;

        // La password salvata non deve poter andare a un altro server.
        if (password is null && (p is null || !string.Equals(p.Server, server, StringComparison.OrdinalIgnoreCase)
                || p.Porta != req.Porta || p.Utente != utente))
            return Esiti.Campo("password", p is null ? "Indica la password"
                : "Se cambi server, porta o utente reinserisci la password");

        if (p is null) db.ImpostazioniPosta.Add(p = new ImpostazioniPosta());
        p.Provider = req.Provider;
        p.Server = server;
        p.Porta = req.Porta;
        p.Utente = utente;
        p.Mittente = req.Mittente.Trim();
        p.NomeMittente = Pulito(req.NomeMittente);
        p.Ccn = Pulito(req.Ccn);
        if (password is not null)
        {
            try { p.PasswordCifrata = cifratura.Cifra(password); }
            catch (ErroreChiavePosta e) { return Esiti.Conflitto(e.Message); }
        }
        p.Firma(ctx, nuova);
        return await db.SalvaOConflittoAsync("La posta è stata configurata nel frattempo: ricarica e riprova", ct)
            ?? Results.Ok(Dto(p));
    }

    private static async Task<IResult> ProvaAsync(AllestimentiDbContext db, ContestoRichiesta ctx,
        CifraturaPosta cifratura, IInvioPosta posta, CancellationToken ct)
    {
        var p = await db.ImpostazioniPosta.AsNoTracking().FirstOrDefaultAsync(ct);
        if (p is null) return Esiti.Conflitto(NonConfigurata);
        return await SpedisciAsync(p, ctx.Email, "Email di prova", "La posta in uscita è configurata correttamente.",
            null, null, cifratura, posta, ct) ?? Results.NoContent();
    }

    /// <summary>Spedisce con la configurazione salvata; null se il server ha accettato, altrimenti l'errore.</summary>
    public static async Task<IResult?> SpedisciAsync(ImpostazioniPosta p, string destinatario, string oggetto,
        string testo, string? ccn, AllegatoPosta? allegato, CifraturaPosta cifratura, IInvioPosta posta,
        CancellationToken ct)
    {
        try
        {
            var server = new ServerPosta(p.Server, p.Porta, p.Utente, cifratura.Decifra(p.PasswordCifrata));
            await posta.InviaAsync(server,
                new MessaggioPosta(p.Mittente, p.NomeMittente, destinatario, ccn, oggetto, testo, allegato), ct);
            return null;
        }
        catch (ErroreChiavePosta e) { return Esiti.Conflitto(e.Message); }
        catch (ErroreInvioPosta e) { return Results.Problem(statusCode: 502, title: e.Message, type: "posta"); }
    }

    private static string? Pulito(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static ImpostazioniPostaDto Dto(ImpostazioniPosta p)
        => new(p.Provider, p.Server, p.Porta, p.Utente, p.Mittente, p.NomeMittente, p.Ccn, p.PasswordCifrata.Length > 0);
}
