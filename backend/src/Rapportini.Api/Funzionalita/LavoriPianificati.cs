using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Calcolo;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Notifiche;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

// --- Contratti: nessun DTO contiene tariffe, costi o importi ---

public record AttivitaPrevistaRequest(int TipoAttivitaId, int? Minuti, string? Descrizione);
public record LavoroPianificatoRequest(DateOnly Data, TimeOnly? OraInizio, int ClienteId, int IndirizzoClienteId,
    List<int>? DipendentiIds, List<AttivitaPrevistaRequest>? Attivita, string? Note, int? LavoroDaFareId = null);
public record DuplicaLavoroRequest(DateOnly Data);
/// <summary>Spostamento atomico: nuova data e/o sostituzione di un assegnato (i due id insieme o nessuno).</summary>
public record SpostaLavoroRequest(DateOnly Data, int? DaDipendenteId, int? ADipendenteId);

/// <summary>Stato del lavoro per un assegnato: si calcola in lettura, non si salva.</summary>
public enum StatoAssegnazione { DaFare, Svolto, NonSvolto }

public record AttivitaPrevistaDto(int TipoAttivitaId, string Nome, int? Minuti, string? Descrizione);
public record AssegnazioneDto(int DipendenteId, string Nome, string Cognome, StatoAssegnazione Stato, bool Assente, int? InterventoId);
public record LavoroPianificatoDto(int Id, DateOnly Data, TimeOnly? OraInizio, int ClienteId, string ClienteNome,
    int IndirizzoClienteId, string Indirizzo, string? IndirizzoEtichetta, string? Note, StatoLavoroPianificato Stato,
    int? MinutiPrevisti, List<AttivitaPrevistaDto> Attivita, List<AssegnazioneDto> Dipendenti,
    int? LavoroDaFareId, string? LavoroDaFareDescrizione);

// --- Validazione ---

public sealed class LavoroPianificatoValidator : AbstractValidator<LavoroPianificatoRequest>
{
    public const int MinutiMassimi = 24 * 60;

    public LavoroPianificatoValidator()
    {
        RuleFor(x => x.Data).NotEqual(default(DateOnly)).WithMessage("Indica la data");
        RuleFor(x => x.DipendentiIds).Cascade(CascadeMode.Stop)
            .Must(d => d is { Count: > 0 }).WithMessage("Assegna almeno un dipendente")
            .Must(d => d!.Distinct().Count() == d!.Count).WithMessage("Un dipendente è indicato più volte");
        RuleForEach(x => x.Attivita).ChildRules(r =>
        {
            r.RuleFor(x => x.Minuti).GreaterThan(0).WithMessage("La durata deve essere maggiore di zero");
            r.RuleFor(x => x.Descrizione).MaximumLength(200);
        });
        RuleFor(x => x.Attivita).Must(a => a is null || a.Sum(x => (long)(x.Minuti ?? 0)) <= MinutiMassimi)
            .WithMessage("Le durate previste superano le 24 ore");
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed class DuplicaLavoroValidator : AbstractValidator<DuplicaLavoroRequest>
{
    public DuplicaLavoroValidator() => RuleFor(x => x.Data).NotEqual(default(DateOnly)).WithMessage("Indica la data");
}

public sealed class SpostaLavoroValidator : AbstractValidator<SpostaLavoroRequest>
{
    public SpostaLavoroValidator()
    {
        RuleFor(x => x.Data).NotEqual(default(DateOnly)).WithMessage("Indica la data");
        RuleFor(x => x.DaDipendenteId).Must((x, _) => x.DaDipendenteId.HasValue == x.ADipendenteId.HasValue)
            .WithMessage("Indica sia il dipendente di origine sia quello di destinazione");
    }
}

/// <summary>
/// Controlli che leggono i dati dell'azienda corrente (query filtrate: un Id di un'altra azienda risulta "non trovato").
/// Come per gli interventi, un riferimento disattivato è accettato solo se il lavoro modificato lo usava già.
/// </summary>
public sealed class ValidatoreLavoro(RapportiniDbContext db, IAziendaCorrente azienda)
{
    public async Task<IResult?> VerificaAsync(LavoroPianificatoRequest req, LavoroPianificato? esistente, CancellationToken ct)
    {
        var errori = new Dictionary<string, List<string>>();
        void Errore(string campo, string msg)
        {
            if (!errori.TryGetValue(campo, out var l)) errori[campo] = l = [];
            l.Add(msg);
        }

        var ids = req.DipendentiIds ?? [];
        var gia = esistente?.Assegnazioni.Select(a => a.DipendenteId).ToHashSet() ?? [];
        var dipendenti = await db.Dipendenti.AsNoTracking().Where(d => ids.Contains(d.Id)).ToDictionaryAsync(d => d.Id, ct);
        foreach (var id in ids)
        {
            if (!dipendenti.TryGetValue(id, out var d)) Errore("dipendentiIds", "Dipendente non trovato");
            else if (gia.Contains(id)) continue;
            else if (!d.Attivo) Errore("dipendentiIds", $"{d.Nome} {d.Cognome} è disattivato");
            else if (!d.RegistraOre) Errore("dipendentiIds", $"{d.Nome} {d.Cognome} non registra ore");
        }

        var cliente = await db.Clienti.AsNoTracking().FirstOrDefaultAsync(c => c.Id == req.ClienteId, ct);
        if (cliente is null) Errore("clienteId", "Cliente non trovato");
        else if (!cliente.Attivo && esistente?.ClienteId != cliente.Id) Errore("clienteId", "Cliente disattivato");

        var ind = await db.IndirizziClienti.AsNoTracking().FirstOrDefaultAsync(i => i.Id == req.IndirizzoClienteId, ct);
        if (ind is null) Errore("indirizzoClienteId", "Indirizzo non trovato");
        else if (ind.ClienteId != req.ClienteId) Errore("indirizzoClienteId", "L'indirizzo non appartiene al cliente");
        else if (!ind.Attivo && esistente?.IndirizzoClienteId != ind.Id) Errore("indirizzoClienteId", "Indirizzo disattivato");

        // Voce della lista lavori: dello stesso cliente e aperta, salvo il collegamento che il lavoro aveva già.
        if (req.LavoroDaFareId is { } voceId)
        {
            var voce = await db.LavoriDaFare.AsNoTracking().FirstOrDefaultAsync(v => v.Id == voceId, ct);
            if (voce is null) Errore("lavoroDaFareId", "Voce della lista lavori non trovata");
            else if (voce.ClienteId != req.ClienteId) Errore("lavoroDaFareId", "La voce è di un altro cliente");
            else if (esistente?.LavoroDaFareId != voceId && await db.LavoriDaFare.AsNoTracking().Where(v => v.Id == voceId)
                         .AnyAsync(AvanzamentoLavori.Chiusa(db, await AvanzamentoLavori.ModalitaAsync(db, azienda.Id, ct)), ct))
                Errore("lavoroDaFareId", "La voce è chiusa");
        }

        var attivita = req.Attivita ?? [];
        var passo = await db.Aziende.Where(a => a.Id == azienda.Id).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct);
        var idsAttivita = attivita.Select(a => a.TipoAttivitaId).Distinct().ToList();
        var tipi = await db.TipiAttivita.AsNoTracking().Where(x => idsAttivita.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        for (var n = 0; n < attivita.Count; n++)
        {
            var id = attivita[n].TipoAttivitaId;
            if (!tipi.TryGetValue(id, out var t)) Errore($"attivita[{n}].tipoAttivitaId", "Attività non trovata");
            else if (!t.Attivo && esistente?.Attivita.Any(r => r.TipoAttivitaId == id) != true)
                Errore($"attivita[{n}].tipoAttivitaId", "Attività disattivata");
            if (attivita[n].Minuti is { } m && m % passo != 0)
                Errore($"attivita[{n}].minuti", $"La durata deve essere un multiplo di {passo} minuti");
        }

        return errori.Count == 0
            ? null
            : Results.ValidationProblem(errori.ToDictionary(e => e.Key, e => e.Value.ToArray()));
    }
}

// --- Endpoint ---

/// <summary>/aziende/{aziendaId}/admin/lavori-pianificati.</summary>
public static class LavoriPianificatiEndpoints
{
    public const string LavoroAnnullato = "Il lavoro è annullato";
    public const string GiaSvolto = "Non puoi togliere un dipendente che ha già svolto il lavoro";
    public const string ConInterventi = "Il lavoro ha interventi collegati: annullalo invece di eliminarlo";
    public const string GiaRegistrato = "Il lavoro è già stato registrato: modificalo dal modulo";
    public const string PianificazioneCambiata = "La pianificazione è cambiata: ricarica la settimana";

    /// <summary>Dipendenze degli endpoint, raccolte per non ripeterle.</summary>
    public sealed record Servizi(RapportiniDbContext Db, ContestoRichiesta Ctx, ValidatoreLavoro Validatore,
        ServizioNotifiche Notifiche, TimeProvider Clock);

    public static void MapLavoriPianificati(this RouteGroupBuilder g)
    {
        // Per default la settimana corrente (da lunedì), nel fuso dell'azienda.
        g.MapGet("/", async (DateOnly? dal, DateOnly? al, int? dipendenteId, int? clienteId, [AsParameters] Servizi s,
            CancellationToken ct) =>
        {
            var oggi = await OggiAsync(s.Db, s.Ctx.AziendaId, s.Clock, ct);
            var (da, a, errore) = Intervallo(dal, al, oggi);
            if (errore is not null) return errore;

            var q = ConDettagli(s.Db).AsNoTracking().Where(l => l.Data >= da && l.Data <= a);
            if (clienteId is { } cli) q = q.Where(l => l.ClienteId == cli);
            if (dipendenteId is { } dip) q = q.Where(l => l.Assegnazioni.Any(x => x.DipendenteId == dip));
            var elenco = await q.ToListAsync(ct);
            return Results.Ok(await DtoAsync(s.Db, Ordinati(elenco), oggi, ct));
        });

        // Occupazione per giorno e dipendente: riguarda le persone, quindi nessun filtro per cliente.
        g.MapGet("/occupazione", async (DateOnly? dal, DateOnly? al, int? dipendenteId, [AsParameters] Servizi s,
            CancellationToken ct) =>
        {
            var (da, a, errore) = Intervallo(dal, al, await OggiAsync(s.Db, s.Ctx.AziendaId, s.Clock, ct));
            if (errore is not null) return errore;
            return Results.Ok(await OccupazioneLavori.CalcolaAsync(s.Db, da, a, dipendenteId, ct));
        });

        g.MapGet("/{id:int}", async (int id, [AsParameters] Servizi s, CancellationToken ct) =>
            await s.Db.LavoriPianificati.AnyAsync(l => l.Id == id, ct)
                ? Results.Ok(await LeggiAsync(id, s, ct))
                : Results.NotFound());

        g.MapPost("/", (LavoroPianificatoRequest req, [AsParameters] Servizi s, CancellationToken ct) => CreaAsync(req, s, ct))
            .Valida<LavoroPianificatoRequest>();

        g.MapPut("/{id:int}", async (int id, LavoroPianificatoRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            await BloccaAsync(s.Db, s.Ctx.AziendaId, id, condiviso: false, ct);
            var l = await PerModificaAsync(s.Db, id, ct);
            if (l is null) return Results.NotFound();
            if (l.Stato == StatoLavoroPianificato.Annullato) return Esiti.Conflitto(LavoroAnnullato);
            if (await s.Validatore.VerificaAsync(req, l, ct) is { } errore) return errore;

            var voluti = req.DipendentiIds!.ToHashSet();
            if (l.Assegnazioni.Any(a => a.InterventoId != null && !voluti.Contains(a.DipendenteId)))
                return Esiti.Conflitto(GiaSvolto);

            var prima = Istantanea(l, l.Cliente!.Nome);
            Applica(l, req, s.Ctx);
            l.Sequenza++;
            l.Assegnazioni.RemoveAll(a => !voluti.Contains(a.DipendenteId));
            foreach (var dip in voluti.Where(v => l.Assegnazioni.All(a => a.DipendenteId != v)))
                l.Assegnazioni.Add(new AssegnazioneLavoro { AziendaId = l.AziendaId, DipendenteId = dip });
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            var dto = await LeggiAsync(id, s, ct);
            await NotificaAsync(prima, Istantanea(l, dto.ClienteNome), s, ct);
            return Results.Ok(dto);
        }).Valida<LavoroPianificatoRequest>();

        // Stessi dati e dipendenti su un'altra data, senza interventi collegati.
        g.MapPost("/{id:int}/duplica", async (int id, DuplicaLavoroRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            var l = await PerModificaAsync(s.Db, id, ct);
            if (l is null) return Results.NotFound();
            // Il collegamento si copia, salvo che la voce non lo ammetta più per un lavoro nuovo (chiusa o di altro cliente).
            var modalita = await AvanzamentoLavori.ModalitaAsync(s.Db, s.Ctx.AziendaId, ct);
            var voceId = await s.Db.LavoriDaFare
                .Where(v => v.Id == l.LavoroDaFareId && v.ClienteId == l.ClienteId)
                .Where(AvanzamentoLavori.Non(AvanzamentoLavori.Chiusa(s.Db, modalita)))
                .Select(v => (int?)v.Id).FirstOrDefaultAsync(ct);
            var copia = new LavoroPianificatoRequest(req.Data, l.OraInizio, l.ClienteId, l.IndirizzoClienteId,
                l.Assegnazioni.OrderBy(a => a.Id).Select(a => a.DipendenteId).ToList(),
                l.Attivita.OrderBy(a => a.Ordine).Select(a => new AttivitaPrevistaRequest(a.TipoAttivitaId, a.Minuti, a.Descrizione)).ToList(),
                l.Note, voceId);
            return await CreaAsync(copia, s, ct);
        }).Valida<DuplicaLavoroRequest>();

        // Spostamento da trascinamento: tocca solo la data e un'assegnazione, senza riconvalidare il resto del lavoro.
        g.MapPost("/{id:int}/sposta", async (int id, SpostaLavoroRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            await BloccaAsync(s.Db, s.Ctx.AziendaId, id, condiviso: false, ct);
            var l = await PerModificaAsync(s.Db, id, ct);
            if (l is null) return Results.NotFound();
            if (l.Stato == StatoLavoroPianificato.Annullato) return Esiti.Conflitto(LavoroAnnullato);
            if (l.Assegnazioni.Any(a => a.InterventoId != null)) return Esiti.Conflitto(GiaRegistrato);

            // Con la stessa persona come origine e destinazione si cambia solo la data.
            AssegnazioneLavoro? origine = null;
            if (req.DaDipendenteId is { } da)
            {
                origine = l.Assegnazioni.FirstOrDefault(x => x.DipendenteId == da);
                if (origine is null) return Esiti.Conflitto(PianificazioneCambiata);
                if (req.ADipendenteId == da) origine = null;
            }
            if (origine is not null)
            {
                var a = req.ADipendenteId!.Value;
                var dest = await s.Db.Dipendenti.AsNoTracking().FirstOrDefaultAsync(d => d.Id == a, ct);
                if (dest is null) return Esiti.Campo("aDipendenteId", "Dipendente non trovato");
                if (l.Assegnazioni.Any(x => x.DipendenteId == a))
                    return Esiti.Conflitto($"{dest.Nome} {dest.Cognome} è già assegnato a questo lavoro");
                if (!dest.Attivo) return Esiti.Campo("aDipendenteId", $"{dest.Nome} {dest.Cognome} è disattivato");
                if (!dest.RegistraOre) return Esiti.Campo("aDipendenteId", $"{dest.Nome} {dest.Cognome} non registra ore");
            }

            if (origine is null && l.Data == req.Data) return Results.Ok(await LeggiAsync(id, s, ct));

            var prima = Istantanea(l, l.Cliente!.Nome);
            l.Data = req.Data;
            if (origine is not null)
            {
                l.Assegnazioni.Remove(origine);
                l.Assegnazioni.Add(new AssegnazioneLavoro { AziendaId = l.AziendaId, DipendenteId = req.ADipendenteId!.Value });
            }
            l.Sequenza++;
            l.ModificatoDaId = s.Ctx.DipendenteId;
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            await NotificaAsync(prima, Istantanea(l, l.Cliente.Nome), s, ct);
            return Results.Ok(await LeggiAsync(id, s, ct));
        }).Valida<SpostaLavoroRequest>();

        g.MapPost("/{id:int}/annulla", async (int id, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            await BloccaAsync(s.Db, s.Ctx.AziendaId, id, condiviso: false, ct);
            var l = await PerModificaAsync(s.Db, id, ct);
            if (l is null) return Results.NotFound();
            if (l.Stato == StatoLavoroPianificato.Annullato) return Results.Ok(await LeggiAsync(id, s, ct));

            var prima = Istantanea(l, l.Cliente!.Nome);
            l.Stato = StatoLavoroPianificato.Annullato;
            l.Sequenza++;
            l.ModificatoDaId = s.Ctx.DipendenteId;
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await NotificaAsync(prima, null, s, ct);
            return Results.Ok(await LeggiAsync(id, s, ct));
        });

        g.MapDelete("/{id:int}", async (int id, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            await BloccaAsync(s.Db, s.Ctx.AziendaId, id, condiviso: false, ct);
            var l = await PerModificaAsync(s.Db, id, ct);
            if (l is null) return Results.NotFound();
            if (l.Assegnazioni.Any(a => a.InterventoId != null)) return Esiti.Conflitto(ConInterventi);

            // Eliminare un lavoro ancora pianificato toglie il lavoro agli assegnati: li si avvisa come per l'annullamento.
            var prima = l.Stato == StatoLavoroPianificato.Pianificato ? Istantanea(l, l.Cliente!.Nome) : null;
            s.Db.LavoriPianificati.Remove(l);
            await s.Db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await NotificaAsync(prima, null, s, ct);
            return Results.NoContent();
        });
    }

    private static async Task<IResult> CreaAsync(LavoroPianificatoRequest req, Servizi s, CancellationToken ct)
    {
        if (await s.Validatore.VerificaAsync(req, null, ct) is { } errore) return errore;
        var l = new LavoroPianificato { AziendaId = s.Ctx.AziendaId, CreatoDaId = s.Ctx.DipendenteId };
        Applica(l, req, s.Ctx);
        foreach (var dip in req.DipendentiIds!)
            l.Assegnazioni.Add(new AssegnazioneLavoro { AziendaId = s.Ctx.AziendaId, DipendenteId = dip });
        s.Db.LavoriPianificati.Add(l);
        await s.Db.SaveChangesAsync(ct);

        var dto = await LeggiAsync(l.Id, s, ct);
        await NotificaAsync(null, Istantanea(l, dto.ClienteNome), s, ct);
        return Results.Created($"/api/v1/aziende/{s.Ctx.AziendaId}/admin/lavori-pianificati/{l.Id}", dto);
    }

    private static void Applica(LavoroPianificato l, LavoroPianificatoRequest req, ContestoRichiesta ctx)
    {
        l.Data = req.Data;
        l.OraInizio = req.OraInizio;
        l.ClienteId = req.ClienteId;
        l.IndirizzoClienteId = req.IndirizzoClienteId;
        l.Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        l.LavoroDaFareId = req.LavoroDaFareId;
        l.ModificatoDaId = ctx.DipendenteId;
        l.Attivita.Clear();
        var righe = req.Attivita ?? [];
        for (var n = 0; n < righe.Count; n++)
            l.Attivita.Add(new AttivitaPrevista
            {
                TipoAttivitaId = righe[n].TipoAttivitaId,
                Minuti = righe[n].Minuti,
                Descrizione = string.IsNullOrWhiteSpace(righe[n].Descrizione) ? null : righe[n].Descrizione!.Trim(),
                Ordine = (short)n,
            });
    }

    // --- Notifiche ---

    private static IstantaneaLavoro Istantanea(LavoroPianificato l, string cliente) => new(l.Data, l.OraInizio,
        l.IndirizzoClienteId, cliente, l.Assegnazioni.Select(a => a.DipendenteId).ToList(),
        l.Assegnazioni.Where(a => a.InterventoId == null).Select(a => a.DipendenteId).ToList());

    private static async Task NotificaAsync(IstantaneaLavoro? prima, IstantaneaLavoro? dopo, Servizi s, CancellationToken ct)
    {
        if (prima is null && dopo is null) return;
        var oggi = await OggiAsync(s.Db, s.Ctx.AziendaId, s.Clock, ct);
        await NotificheLavori.InviaAsync(s.Db, s.Notifiche, s.Ctx.AziendaId, NotificheLavori.Avvisi(prima, dopo, oggi), ct);
    }

    // --- Lettura ---

    /// <summary>La data di oggi nel fuso dell'azienda.</summary>
    internal static async Task<DateOnly> OggiAsync(RapportiniDbContext db, int aziendaId, TimeProvider clock, CancellationToken ct)
    {
        var fuso = await db.Aziende.Where(a => a.Id == aziendaId).Select(a => a.FusoOrario).FirstAsync(ct);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), EsecuzionePromemoria.Fuso(fuso)).DateTime);
    }

    /// <summary>Intervallo dell'elenco e dell'occupazione: per default la settimana corrente (da lunedì), al massimo
    /// <see cref="InterventiEndpoints.GiorniMassimiElenco"/> giorni.</summary>
    private static (DateOnly Dal, DateOnly Al, IResult? Errore) Intervallo(DateOnly? dal, DateOnly? al, DateOnly oggi)
    {
        var da = dal ?? al?.AddDays(-6) ?? oggi.AddDays(-(((int)oggi.DayOfWeek + 6) % 7));
        var a = al ?? da.AddDays(6);
        if (a < da) return (da, a, Esiti.Campo("al", "La data finale precede quella iniziale"));
        if (a.DayNumber - da.DayNumber >= InterventiEndpoints.GiorniMassimiElenco)
            return (da, a, Esiti.Campo("al", $"Al massimo {InterventiEndpoints.GiorniMassimiElenco} giorni alla volta"));
        return (da, a, null);
    }

    internal static IQueryable<LavoroPianificato> ConDettagli(RapportiniDbContext db) => db.LavoriPianificati
        .Include(l => l.Cliente).Include(l => l.IndirizzoCliente).Include(l => l.LavoroDaFare)
        .Include(l => l.Assegnazioni).ThenInclude(a => a.Dipendente)
        .Include(l => l.Attivita.OrderBy(a => a.Ordine)).ThenInclude(a => a.TipoAttivita)
        .AsSplitQuery();

    /// <summary>Per data e ora; i lavori di giornata intera precedono quelli con ora.</summary>
    internal static List<LavoroPianificato> Ordinati(IEnumerable<LavoroPianificato> lavori)
        => lavori.OrderBy(l => l.Data).ThenBy(l => l.OraInizio.HasValue).ThenBy(l => l.OraInizio).ThenBy(l => l.Id).ToList();

    /// <summary>
    /// Blocca la riga del lavoro fino alla fine della transazione: condiviso per chi registra l'intervento, esclusivo per
    /// chi modifica, annulla o elimina il lavoro. Così nessuno dei due decide su dati che l'altro sta cambiando.
    /// </summary>
    internal static Task BloccaAsync(RapportiniDbContext db, int aziendaId, int id, bool condiviso, CancellationToken ct)
        => condiviso
            ? db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "LavoriPianificati" WHERE "Id" = {id} AND "AziendaId" = {aziendaId} FOR SHARE""", ct)
            : db.Database.ExecuteSqlAsync($"""SELECT 1 FROM "LavoriPianificati" WHERE "Id" = {id} AND "AziendaId" = {aziendaId} FOR UPDATE""", ct);

    private static Task<LavoroPianificato?> PerModificaAsync(RapportiniDbContext db, int id, CancellationToken ct)
        => db.LavoriPianificati.Include(l => l.Cliente).Include(l => l.Assegnazioni).Include(l => l.Attivita).AsSplitQuery()
            .FirstOrDefaultAsync(l => l.Id == id, ct);

    private static async Task<LavoroPianificatoDto> LeggiAsync(int id, Servizi s, CancellationToken ct)
    {
        var l = await ConDettagli(s.Db).AsNoTracking().FirstAsync(x => x.Id == id, ct);
        return (await DtoAsync(s.Db, [l], await OggiAsync(s.Db, s.Ctx.AziendaId, s.Clock, ct), ct))[0];
    }

    internal static StatoAssegnazione Stato(AssegnazioneLavoro a, DateOnly data, DateOnly oggi)
        => a.InterventoId is not null ? StatoAssegnazione.Svolto
            : data < oggi ? StatoAssegnazione.NonSvolto : StatoAssegnazione.DaFare;

    internal static List<AttivitaPrevistaDto> Attivita(LavoroPianificato l)
        => l.Attivita.OrderBy(a => a.Ordine)
            .Select(a => new AttivitaPrevistaDto(a.TipoAttivitaId, a.TipoAttivita!.Nome, a.Minuti, a.Descrizione)).ToList();

    internal static async Task<List<LavoroPianificatoDto>> DtoAsync(RapportiniDbContext db, List<LavoroPianificato> lavori,
        DateOnly oggi, CancellationToken ct)
    {
        var date = lavori.Select(l => l.Data).Distinct().ToList();
        var assenti = (await db.Assenze.AsNoTracking().Where(a => a.GiornataIntera && date.Contains(a.Data))
                .Select(a => new { a.DipendenteId, a.Data }).ToListAsync(ct))
            .Select(a => (a.DipendenteId, a.Data)).ToHashSet();

        return lavori.Select(l => new LavoroPianificatoDto(l.Id, l.Data, l.OraInizio, l.ClienteId, l.Cliente!.Nome,
            l.IndirizzoClienteId, l.IndirizzoCliente!.IndirizzoCompleto, l.IndirizzoCliente.Etichetta, l.Note, l.Stato,
            l.Attivita.Any(a => a.Minuti != null) ? l.Attivita.Sum(a => a.Minuti ?? 0) : null,
            Attivita(l),
            l.Assegnazioni.OrderBy(a => a.Dipendente!.Cognome).ThenBy(a => a.Dipendente!.Nome).ThenBy(a => a.DipendenteId)
                .Select(a => new AssegnazioneDto(a.DipendenteId, a.Dipendente!.Nome, a.Dipendente.Cognome, Stato(a, l.Data, oggi),
                    assenti.Contains((a.DipendenteId, l.Data)), a.InterventoId))
                .ToList(),
            l.LavoroDaFareId, l.LavoroDaFare?.Descrizione)).ToList();
    }
}

// --- Notifiche ---

/// <summary>Ciò che di un lavoro conta per le notifiche, prima o dopo una modifica.</summary>
public sealed record IstantaneaLavoro(DateOnly Data, TimeOnly? OraInizio, int IndirizzoClienteId, string Cliente,
    List<int> Assegnati, List<int> NonSvolti);

public sealed record AvvisoLavoro(int DipendenteId, string Testo, DateOnly Data);

/// <summary>Notifiche di lavoro assegnato, spostato e annullato; si inviano dopo il salvataggio.</summary>
public static class NotificheLavori
{
    /// <summary>
    /// Differenza tra prima e dopo (<paramref name="prima"/> null = lavoro nuovo, <paramref name="dopo"/> null = annullato
    /// o eliminato). Solo per lavori da oggi in poi: la data nuova, oppure la vecchia per chi non ha più il lavoro.
    /// </summary>
    public static List<AvvisoLavoro> Avvisi(IstantaneaLavoro? prima, IstantaneaLavoro? dopo, DateOnly oggi)
    {
        var avvisi = new List<AvvisoLavoro>();
        void Aggiungi(IEnumerable<int> destinatari, DateOnly data, string testo)
        {
            if (data >= oggi) avvisi.AddRange(destinatari.Select(d => new AvvisoLavoro(d, testo, data)));
        }

        if (prima is not null)
            Aggiungi(prima.NonSvolti.Except(dopo?.Assegnati ?? []), prima.Data, TestiNotifiche.LavoroAnnullato(prima.Cliente, prima.Data));
        if (dopo is not null)
        {
            Aggiungi(dopo.Assegnati.Except(prima?.Assegnati ?? []), dopo.Data,
                TestiNotifiche.LavoroAssegnato(dopo.Cliente, dopo.Data, dopo.OraInizio));
            if (prima is not null && (prima.Data != dopo.Data || prima.OraInizio != dopo.OraInizio
                                      || prima.IndirizzoClienteId != dopo.IndirizzoClienteId))
                Aggiungi(dopo.NonSvolti.Intersect(prima.Assegnati), dopo.Data,
                    TestiNotifiche.LavoroSpostato(dopo.Cliente, dopo.Data, dopo.OraInizio));
        }
        return avvisi;
    }

    public static async Task InviaAsync(RapportiniDbContext db, ServizioNotifiche notifiche, int aziendaId,
        IReadOnlyCollection<AvvisoLavoro> avvisi, CancellationToken ct)
    {
        if (avvisi.Count == 0) return;
        var ids = avvisi.Select(a => a.DipendenteId).Distinct().ToList();
        var destinatari = await db.Dipendenti.AsNoTracking()
            .Where(d => ids.Contains(d.Id) && d.Attivo && d.UtenteId != null)
            .Select(d => new
            {
                d.Id,
                UtenteId = d.UtenteId!.Value,
                // Aziende attive dell'utente: con più di una il titolo riporta il nome dell'azienda.
                Aziende = db.Dipendenti.IgnoreQueryFilters().Count(x => x.UtenteId == d.UtenteId && x.Attivo && x.Azienda!.Attiva),
            })
            .ToDictionaryAsync(d => d.Id, ct);
        if (destinatari.Count == 0) return;
        var ragioneSociale = await db.Aziende.Where(a => a.Id == aziendaId).Select(a => a.RagioneSociale).FirstAsync(ct);

        await notifiche.InviaAsync(avvisi.Where(a => destinatari.ContainsKey(a.DipendenteId)).Select(a =>
        {
            var d = destinatari[a.DipendenteId];
            return new Notifica(d.UtenteId, TestiNotifiche.TitoloPer(ragioneSociale, d.Aziende > 1), a.Testo,
                TestiNotifiche.LinkOggi(aziendaId, a.Data));
        }).ToList(), ct);
    }
}

// --- Occupazione ---

/// <summary>Occupazione di un intervallo: un elemento per ogni data, anche senza lavori.</summary>
public record OccupazioneDto(List<GiornoOccupazioneDto> Giorni);
/// <summary>Totali della squadra (somma dei dipendenti) e dettaglio per dipendente, in ordine di Id.</summary>
public record GiornoOccupazioneDto(DateOnly Data, int MinutiPianificati, int MinutiCapienza, bool Stima,
    List<OccupazioneDipendenteDto> Dipendenti);
public record OccupazioneDipendenteDto(int DipendenteId, int MinutiPianificati, int MinutiCapienza, bool Stima,
    bool AssenteGiornata, int MinutiAssenza, decimal OreGiornata);

/// <summary>Legge lavori, assenze e dipendenti dell'intervallo e applica <see cref="CalcoloOccupazione"/>.</summary>
public static class OccupazioneLavori
{
    public static async Task<OccupazioneDto> CalcolaAsync(RapportiniDbContext db, DateOnly dal, DateOnly al,
        int? dipendenteId, CancellationToken ct)
    {
        var assegnazioni = await db.LavoriPianificatiDipendenti.AsNoTracking()
            .Where(x => x.Lavoro!.Data >= dal && x.Lavoro.Data <= al && x.Lavoro.Stato == StatoLavoroPianificato.Pianificato)
            .Where(x => dipendenteId == null || x.DipendenteId == dipendenteId)
            .Select(x => new
            {
                x.DipendenteId,
                x.Lavoro!.Data,
                x.Lavoro.OraInizio,
                Minuti = x.Lavoro.Attivita.Any(r => r.Minuti != null) ? (int?)x.Lavoro.Attivita.Sum(r => r.Minuti ?? 0) : null,
            })
            .ToListAsync(ct);
        var assenze = await db.Assenze.AsNoTracking()
            .Where(x => x.Data >= dal && x.Data <= al && (dipendenteId == null || x.DipendenteId == dipendenteId))
            .Select(x => new { x.DipendenteId, x.Data, x.GiornataIntera, x.Minuti })
            .ToListAsync(ct);
        // Chi registra le ore, più chi è assegnato a un lavoro dell'intervallo (es. disattivato dopo l'assegnazione).
        var assegnati = assegnazioni.Select(x => x.DipendenteId).Distinct().ToList();
        var dipendenti = await db.Dipendenti.AsNoTracking()
            .Where(d => (d.Attivo && d.RegistraOre) || assegnati.Contains(d.Id))
            .Where(d => dipendenteId == null || d.Id == dipendenteId)
            .OrderBy(d => d.Id)
            .Select(d => new { d.Id, d.OreGiornata })
            .ToListAsync(ct);

        var lavoriPer = assegnazioni.ToLookup(x => (x.DipendenteId, x.Data),
            x => new LavoroDaOccupare(x.OraInizio, x.Minuti));
        var assenzePer = assenze.ToLookup(x => (x.DipendenteId, x.Data), x => new AssenzaDaOccupare(x.GiornataIntera, x.Minuti));

        var giorni = new List<GiornoOccupazioneDto>();
        for (var data = dal; data <= al; data = data.AddDays(1))
        {
            var perDipendente = dipendenti.Select(d =>
            {
                var o = CalcoloOccupazione.Calcola(d.OreGiornata, assenzePer[(d.Id, data)], lavoriPer[(d.Id, data)]);
                return new OccupazioneDipendenteDto(d.Id, o.MinutiPianificati, o.MinutiCapienza, o.Stima,
                    o.AssenteGiornata, o.MinutiAssenza, d.OreGiornata);
            }).ToList();
            giorni.Add(new GiornoOccupazioneDto(data, perDipendente.Sum(x => x.MinutiPianificati),
                perDipendente.Sum(x => x.MinutiCapienza), perDipendente.Any(x => x.Stima), perDipendente));
        }
        return new OccupazioneDto(giorni);
    }
}
