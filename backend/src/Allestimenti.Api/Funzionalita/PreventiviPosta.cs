using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Archivio;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.Posta;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;
using Allestimenti.Infrastructure.Posta;

namespace Allestimenti.Api.Funzionalita;

/// <summary>Quello che la finestra di invio propone, prima di confermare.</summary>
/// <param name="Allegato">Nome del file PDF.</param>
public record PropostaEmailDto(string Destinatario, string Oggetto, string Testo, string Allegato, bool PostaConfigurata);

public record InvioEmailRequest(string Destinatario, string Oggetto, string Testo);

public record InvioPreventivoDto(int Id, DateTimeOffset InviatoIl, string Destinatario, string Oggetto, string? InviatoDa);

public sealed class InvioEmailValidator : AbstractValidator<InvioEmailRequest>
{
    public InvioEmailValidator()
    {
        RuleFor(x => x.Destinatario).Must(IndirizzoEmail.Valido).WithMessage("Indica un indirizzo email valido");
        RuleFor(x => x.Oggetto).NotEmpty().WithMessage("Indica l'oggetto").MaximumLength(300)
            .Must(o => o is null || !o.Any(char.IsControl)).WithMessage("L'oggetto sta su una riga");
        RuleFor(x => x.Testo).NotEmpty().WithMessage("Scrivi il testo").MaximumLength(5000);
    }
}

public static partial class PreventiviEndpoints
{
    private const string BozzaNonSpedibile = "Una bozza non si spedisce: prima va inviata";

    private static void MapPosta(RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}/email", PropostaEmailAsync);
        g.MapPost("/{id:int}/email", SpedisciEmailAsync).Valida<InvioEmailRequest>();
    }

    private static async Task<IResult> PropostaEmailAsync(int id, AllestimentiDbContext db, CancellationToken ct)
    {
        if (await db.Preventivi.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct) is not { } x)
            return Results.NotFound();
        if (x.Stato == StatoPreventivo.Bozza) return Esiti.Conflitto(BozzaNonSpedibile);

        var email = await db.Soggetti.Where(s => s.Id == x.SoggettoId).Select(s => s.Email).FirstAsync(ct);
        var etichetta = EtichettaNumero(x);
        var oggetto = string.Concat(x.Oggetto.Select(c => char.IsControl(c) ? ' ' : c));
        return Results.Ok(new PropostaEmailDto(
            IndirizzoEmail.Valido(email) ? email!.Trim() : "",
            $"Preventivo {etichetta} – {oggetto}",
            $"Buongiorno,\n\nin allegato il preventivo {etichetta} per: {oggetto}.\n\nCordiali saluti",
            NomeFile(x),
            await db.ImpostazioniPosta.AnyAsync(ct)));
    }

    private static async Task<IResult> SpedisciEmailAsync(int id, InvioEmailRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, IArchivioFile archivio, CifraturaPosta cifratura, IInvioPosta posta, CancellationToken ct)
    {
        if (await db.Preventivi.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct) is not { } x)
            return Results.NotFound();
        if (x.Stato == StatoPreventivo.Bozza) return Esiti.Conflitto(BozzaNonSpedibile);
        var impostazioni = await db.ImpostazioniPosta.AsNoTracking().FirstOrDefaultAsync(ct);
        if (impostazioni is null) return Esiti.Conflitto(PostaEndpoints.NonConfigurata);
        if (x.ChiavePdf is not { } chiave || await archivio.LeggiAsync(chiave, ct) is not { } file)
            return Results.Problem(statusCode: 404, title: "Di questo preventivo non c'è il PDF conservato");

        using var memoria = new MemoryStream();
        await using (file) await file.CopyToAsync(memoria, ct);

        var destinatario = req.Destinatario.Trim();
        var oggetto = req.Oggetto.Trim();
        // Da qui in poi la richiesta annullata non interrompe: un'email partita deve restare registrata.
        // L'attesa è comunque limitata dal servizio di invio.
        if (await PostaEndpoints.SpedisciAsync(impostazioni, destinatario, oggetto, req.Testo, impostazioni.Ccn,
                new AllegatoPosta(NomeFile(x), memoria.ToArray(), "application/pdf"), cifratura, posta,
                CancellationToken.None) is { } errore)
            return errore;

        var invio = new InvioPreventivo { PreventivoId = id, Destinatario = destinatario, Oggetto = oggetto };
        invio.Firma(ctx, true);
        db.InviiPreventivo.Add(invio);
        await db.SaveChangesAsync(CancellationToken.None);
        return Results.Ok((await InviiAsync(db, id, CancellationToken.None)).First(i => i.Id == invio.Id));
    }

    /// <summary>Gli invii dal più recente; l'appartenenza del preventivo all'azienda la controlla chi chiama.</summary>
    private static Task<List<InvioPreventivoDto>> InviiAsync(AllestimentiDbContext db, int preventivoId,
        CancellationToken ct)
        => db.InviiPreventivo.AsNoTracking().Where(i => i.PreventivoId == preventivoId)
            .OrderByDescending(i => i.CreatoIl).ThenByDescending(i => i.Id)
            .Select(i => new InvioPreventivoDto(i.Id, i.CreatoIl, i.Destinatario, i.Oggetto,
                db.Dipendenti.Where(d => d.Id == i.CreatoDaId).Select(d => d.Nome + " " + d.Cognome).FirstOrDefault()))
            .ToListAsync(ct);
}
