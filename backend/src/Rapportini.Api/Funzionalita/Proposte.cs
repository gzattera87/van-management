using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

/// <summary>Conferma di una proposta; <see cref="Attivita"/> null = stesse attività e durate dell'intervento d'origine.</summary>
public record ConfermaPropostaRequest(List<RigaAttivitaRequest>? Attivita);

/// <summary>
/// Proposta in attesa come la vede il destinatario: chi l'ha mandata, dove, attività e durate dell'intervento d'origine
/// (sempre quelle attuali). <see cref="Confermabile"/> = il mese della data è ancora modificabile per chi chiede.
/// </summary>
public record PropostaDto(int Id, DateOnly Data, int MittenteId, string Mittente, int ClienteId, string ClienteNome,
    int IndirizzoClienteId, string Indirizzo, string? IndirizzoEtichetta, int MinutiTotali, List<RigaAttivitaDto> Attivita,
    bool Confermabile);

/// <summary>/aziende/{aziendaId}/proposte: le proposte di lavoro di squadra ricevute dal dipendente corrente.</summary>
public static class ProposteEndpoints
{
    public const string GiaConfermata = "La proposta è già stata confermata";
    public const string GiaGestita = "La proposta è già stata gestita";

    public static void MapProposte(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (DateOnly? data, RapportiniDbContext db, ContestoRichiesta ctx, IStatoPeriodo periodo, CancellationToken ct) =>
        {
            var q = db.ProposteInterventi.AsNoTracking()
                .Where(p => p.DestinatarioId == ctx.DipendenteId && p.Stato == StatoProposta.InAttesa);
            if (data is { } d) q = q.Where(p => p.InterventoOrigine!.Data == d);
            var elenco = await q
                .Include(p => p.InterventoOrigine!).ThenInclude(i => i.Dipendente)
                .Include(p => p.InterventoOrigine!).ThenInclude(i => i.Cliente)
                .Include(p => p.InterventoOrigine!).ThenInclude(i => i.IndirizzoCliente)
                .Include(p => p.InterventoOrigine!).ThenInclude(i => i.Attivita.OrderBy(r => r.Ordine)).ThenInclude(r => r.TipoAttivita)
                .OrderBy(p => p.InterventoOrigine!.Data).ThenBy(p => p.Id)
                .AsSplitQuery().ToListAsync(ct);

            var dto = new List<PropostaDto>(elenco.Count);
            foreach (var p in elenco)
                dto.Add(Dto(p, await periodo.PuoModificareAsync(p.InterventoOrigine!.Data, ctx.Ruolo, ct)));
            return Results.Ok(dto);
        });

        // Crea l'intervento del destinatario con lo stesso servizio degli interventi (validazioni e calcolo): stesso
        // indirizzo e attività, nessun mezzo (niente trasferta doppia) e nessuna attrezzatura.
        g.MapPost("/{id:int}/conferma", async (int id, ConfermaPropostaRequest? req, IValidator<InterventoRequest> validator,
            [AsParameters] InterventiEndpoints.Servizi s, CancellationToken ct) =>
        {
            var p = await s.Db.ProposteInterventi.Include(x => x.InterventoOrigine!).ThenInclude(i => i.Attivita)
                .FirstOrDefaultAsync(x => x.Id == id && x.DestinatarioId == s.Ctx.DipendenteId, ct);
            if (p is null) return Results.NotFound();
            if (p.Stato != StatoProposta.InAttesa) return Esiti.Conflitto(GiaGestita);
            var o = p.InterventoOrigine!;
            if (await s.Periodo.MotivoBloccoAsync(o.Data, s.Ctx.Ruolo, ct) is { } blocco) return Esiti.Conflitto(blocco);

            var righe = req?.Attivita ?? o.Attivita.OrderBy(r => r.Ordine)
                .Select(r => new RigaAttivitaRequest(r.TipoAttivitaId, r.Minuti, r.Descrizione)).ToList();
            // Se l'intervento d'origine viene da un lavoro pianificato e il destinatario deve ancora registrarlo, si collega.
            var lavoroId = await s.Db.LavoriPianificatiDipendenti.Where(a => a.InterventoId == o.Id)
                .Select(a => (int?)a.LavoroPianificatoId).FirstOrDefaultAsync(ct);
            if (lavoroId is not null && !await s.Db.LavoriPianificatiDipendenti.AnyAsync(a => a.LavoroPianificatoId == lavoroId
                    && a.DipendenteId == s.Ctx.DipendenteId && a.InterventoId == null
                    && a.Lavoro!.Stato == StatoLavoroPianificato.Pianificato && a.Lavoro.ClienteId == o.ClienteId, ct))
                lavoroId = null;
            var richiesta = new InterventoRequest(null, o.Data, o.ClienteId, o.IndirizzoClienteId, null, null, null, righe, [],
                LavoroPianificatoId: lavoroId);
            var v = await validator.ValidateAsync(richiesta, ct);
            if (!v.IsValid) return Esiti.Validazione(v);

            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            var (esito, i) = await InterventiEndpoints.SalvaAsync(null, richiesta, s.Ctx.DipendenteId, s, ct);
            if (i is null) return esito!;
            p.Stato = StatoProposta.Confermata;
            p.InterventoCreatoId = i.Id;
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.Created((string?)null, InterventiEndpoints.Dto(i, await InterventiEndpoints.AvvisiAsync(s.Db, i, ct)));
        });

        g.MapPost("/{id:int}/ignora", async (int id, RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var p = await db.ProposteInterventi.FirstOrDefaultAsync(x => x.Id == id && x.DestinatarioId == ctx.DipendenteId, ct);
            if (p is null) return Results.NotFound();
            if (p.Stato == StatoProposta.Confermata) return Esiti.Conflitto(GiaConfermata);
            p.Stato = StatoProposta.Ignorata;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }

    private static PropostaDto Dto(PropostaIntervento p, bool confermabile)
    {
        var o = p.InterventoOrigine!;
        return new PropostaDto(p.Id, o.Data, o.DipendenteId, $"{o.Dipendente!.Nome} {o.Dipendente.Cognome}", o.ClienteId,
            o.Cliente!.Nome, o.IndirizzoClienteId, o.IndirizzoCliente!.IndirizzoCompleto, o.IndirizzoCliente.Etichetta,
            o.MinutiTotali,
            o.Attivita.Select(r => new RigaAttivitaDto(r.TipoAttivitaId, r.TipoAttivita!.Nome, r.Minuti, r.Descrizione)).ToList(),
            confermabile);
    }
}
