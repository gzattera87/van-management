using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Calendario;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.Pianificazione;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

public record SimulazioneRequest(DateOnly Lunedi);
public record PropostaDto(int FaseId, string Fase, int CommessaId, short CommessaAnno, int CommessaNumero, string CommessaTitolo,
    string? Veicolo, DateOnly Data, int DipendenteId, int Minuti, List<SegnalazioneProposta> Segnalazioni);
public record NonCollocataDto(int FaseId, string Fase, int CommessaId, short CommessaAnno, int CommessaNumero,
    string CommessaTitolo, int Minuti, MotivoNonCollocata Motivo);
public record SimulazioneDto(DateOnly Dal, DateOnly Al, List<PropostaDto> Proposte, List<NonCollocataDto> NonCollocate);

public record PropostaRequest(int FaseId, int DipendenteId, DateOnly Data, int Minuti);
public record ConfermaSimulazioneRequest(List<PropostaRequest>? Proposte);

public sealed class ConfermaSimulazioneValidator : AbstractValidator<ConfermaSimulazioneRequest>
{
    public const int Massimo = 500;

    public ConfermaSimulazioneValidator()
    {
        RuleFor(x => x.Proposte).Cascade(CascadeMode.Stop)
            .Must(p => p is { Count: > 0 }).WithMessage("Nessuna proposta da confermare")
            .Must(p => p!.Count <= Massimo).WithMessage($"Al massimo {Massimo} proposte alla volta")
            .Must(p => p!.All(x => x is not null && x.Data != default && x.Minuti is > 0 and <= OreEndpoints.MinutiMassimiGiorno))
            .WithMessage("Una proposta non è valida");
    }
}

/// <summary>/aziende/{aziendaId}/gestione/pianificazione/simula e /conferma: calcolo senza stato sul server.</summary>
public static class SimulazioneEndpoints
{
    public const string DatiCambiati = "I dati sono cambiati nel frattempo: rilancia la proposta";

    public static void MapSimulazione(this RouteGroupBuilder g)
    {
        g.MapPost("/simula", SimulaAsync);
        g.MapPost("/conferma", ConfermaAsync).Valida<ConfermaSimulazioneRequest>();
    }

    private static async Task<IResult> SimulaAsync(SimulazioneRequest req, AllestimentiDbContext db, ContestoRichiesta ctx,
        TimeProvider clock, CancellationToken ct)
    {
        if (req.Lunedi.DayOfWeek != DayOfWeek.Monday) return Esiti.Campo("lunedi", "Indica il lunedì della settimana");
        var oggi = await db.OggiAsync(ctx.AziendaId, clock, ct);
        var dal = req.Lunedi > oggi ? req.Lunedi : oggi;
        var al = req.Lunedi.AddDays(4);
        if (dal > al) return Esiti.Campo("lunedi", "La settimana è già passata");

        var fasi = await PianificazioneEndpoints.FasiAsync(db, oggi, ct);
        // Le sospese non si propongono; le fatte non bloccano le successive.
        var aperte = await db.FasiCommessa.AsNoTracking().Where(f => f.Stato != StatoFase.Fatta).Select(f => f.Id).ToListAsync(ct);
        var candidate = fasi.Where(f => f.StatoCommessa != StatoCommessa.Sospesa && aperte.Contains(f.FaseId)).ToList();
        var ids = candidate.Select(f => f.FaseId).ToList();
        var ultimi = await db.LavoriPianificati.AsNoTracking().Where(l => ids.Contains(l.FaseId) && l.Data >= oggi)
            .GroupBy(l => l.FaseId).Select(g => new { g.Key, Ultimo = g.Max(l => l.Data) })
            .ToDictionaryAsync(x => x.Key, x => x.Ultimo, ct);

        var occupazione = await PianificazioneEndpoints.OccupazioneAsync(db, ctx.AziendaId, dal, al, ct);
        var giornate = occupazione.Giorni.Where(g => g.Lavorativo)
            .SelectMany(g => g.Persone.Where(p => p.Capienza > p.Pianificati)
                .Select(p => new GiornataDipendente(p.DipendenteId, g.Data, p.Capienza - p.Pianificati)))
            .ToList();

        // Continuità: chi è pianificato o ha lavorato sulla commessa da un giorno lavorativo prima della settimana.
        var da = SimulatorePianificazione.LavorativoPrima(dal);
        var pianificate = await (from l in db.LavoriPianificati
                                 join f in db.FasiCommessa on l.FaseId equals f.Id
                                 where l.Data >= da && l.Data <= al
                                 select new Presenza(f.CommessaId, l.DipendenteId, l.Data)).ToListAsync(ct);
        var svolte = await db.RegistrazioniOre.AsNoTracking()
            .Where(r => r.CommessaId != null && r.Data >= da && r.Data <= al)
            .Select(r => new Presenza(r.CommessaId!.Value, r.DipendenteId, r.Data)).ToListAsync(ct);

        var risultato = SimulatorePianificazione.Simula(new InputSimulazione(oggi, al,
            [.. candidate.Select(f => new FaseDaPianificare(f.FaseId, f.CommessaId, f.Residui, f.Inizio, f.Scadenza,
                f.DipendentePreferitoId, f.DopoFaseId,
                ultimi.TryGetValue(f.FaseId, out var ultimo) ? ultimo : null, f.MinutiPrevisti > 0))],
            giornate, [.. pianificate, .. svolte], occupazione.PassoMinuti));

        var perId = candidate.ToDictionary(f => f.FaseId);
        return Results.Ok(new SimulazioneDto(dal, al,
            [.. risultato.Proposte.Select(p =>
            {
                var f = perId[p.FaseId];
                return new PropostaDto(f.FaseId, f.Fase, f.CommessaId, f.CommessaAnno, f.CommessaNumero, f.CommessaTitolo,
                    f.Veicolo, p.Data, p.DipendenteId, p.Minuti, p.Segnalazioni);
            })],
            [.. risultato.NonCollocate.Select(n =>
            {
                var f = perId[n.FaseId];
                return new NonCollocataDto(f.FaseId, f.Fase, f.CommessaId, f.CommessaAnno, f.CommessaNumero, f.CommessaTitolo,
                    n.Minuti, n.Motivo);
            })]));
    }

    /// <summary>
    /// Crea un lavoro per proposta, tutto o niente. Le proposte tornano dal client, quindi si ricontrollano: fasi ancora
    /// pianificabili e con residuo sufficiente, persone valide. La capienza no: si può andare oltre, come a mano.
    /// </summary>
    private static async Task<IResult> ConfermaAsync(ConfermaSimulazioneRequest req, AllestimentiDbContext db,
        ContestoRichiesta ctx, NotificheLavori notifiche, TimeProvider clock, CancellationToken ct)
    {
        var proposte = req.Proposte!;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Due conferme insieme si accodano: la seconda vede il residuo già consumato.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtext('pianificazione'), {ctx.AziendaId})", ct);

        var oggi = await db.OggiAsync(ctx.AziendaId, clock, ct);
        var passo = await db.Aziende.Where(a => a.Id == ctx.AziendaId).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct);
        var ids = proposte.Select(p => p.FaseId).Distinct().ToList();

        var esistenti = await (from f in db.FasiCommessa
                               join c in db.Commesse on f.CommessaId equals c.Id
                               where ids.Contains(f.Id)
                               select f.Id).CountAsync(ct);
        if (esistenti != ids.Count) return Esiti.Campo("proposte", "Una fase non esiste");
        foreach (var dipendente in proposte.Select(p => p.DipendenteId).Distinct())
            if (await PianificazioneEndpoints.VerificaDipendenteAsync(db, dipendente, ct) is { } errore) return errore;
        if (proposte.Any(p => p.Minuti % passo != 0))
            return Esiti.Campo("proposte", $"Le durate devono essere multiple di {passo} minuti");

        var fasi = (await PianificazioneEndpoints.FasiAsync(db, oggi, ct)).Where(f => ids.Contains(f.FaseId))
            .ToDictionary(f => f.FaseId);
        foreach (var gruppo in proposte.GroupBy(p => p.FaseId))
        {
            // Manca se la commessa è stata consegnata o annullata; una fase fatta ha residuo zero.
            if (!fasi.TryGetValue(gruppo.Key, out var f) || f.StatoCommessa == StatoCommessa.Sospesa || f.Residui <= 0
                || gruppo.Sum(p => p.Minuti) > (f.Residui + passo - 1) / passo * passo
                || gruppo.Any(p => p.Data < oggi || f.Inizio is null || p.Data < f.Inizio))
                return Esiti.Conflitto(DatiCambiati);
        }

        var nuovi = proposte.Select(p =>
        {
            var l = new LavoroPianificato { FaseId = p.FaseId, DipendenteId = p.DipendenteId, Data = p.Data, Minuti = p.Minuti };
            l.Firma(ctx, true);
            return l;
        }).ToList();
        db.LavoriPianificati.AddRange(nuovi);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await notifiche.InviaAsync([.. nuovi.Select(l => ((Istantanea?)null, (Istantanea?)Istantanea.Di(l)))], ct);
        return Results.Ok(new { creati = nuovi.Count });
    }
}
