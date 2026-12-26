using System.Globalization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Calendario;
using Allestimenti.Domain.Entita;
using Allestimenti.Domain.Pianificazione;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Notifiche;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

// --- Contratti: mai costi né importi ---

/// <param name="Xmin">Solo in modifica: la versione che il client ha letto.</param>
public record LavoroPianificatoRequest(int FaseId, int DipendenteId, DateOnly Data, int Minuti, TimeOnly? OraInizio = null,
    string? Note = null, uint Xmin = 0);

public record SpostaLavoroRequest(DateOnly Data, int DipendenteId, uint Xmin);

/// <param name="Registrati">Minuti delle ore registrate a partire da questo lavoro.</param>
public record LavoroPianificatoDto(int Id, int FaseId, string Fase, int CommessaId, short CommessaAnno, int CommessaNumero,
    string CommessaTitolo, string? Veicolo, int DipendenteId, string DipendenteNome, DateOnly Data, TimeOnly? OraInizio,
    int Minuti, string? Note, int Registrati, uint Xmin);

public record FaseDaPianificareDto(int FaseId, string Fase, int CommessaId, short CommessaAnno, int CommessaNumero,
    string CommessaTitolo, string? Veicolo, StatoCommessa StatoCommessa, int MinutiPrevisti, int Registrati, int Pianificati,
    int Residui, DateOnly? Scadenza, bool Scaduta, DateOnly? Inizio, int? DipendentePreferitoId, int? DopoFaseId);

/// <param name="Assenza">Minuti di assenza; il tipo non esce da qui.</param>
public record OccupazionePersonaDto(int DipendenteId, int Capienza, int Pianificati, int Assenza);
public record OccupazioneGiornoDto(DateOnly Data, bool Lavorativo, List<OccupazionePersonaDto> Persone);
public record PersonaPianificabileDto(int Id, string Nome, bool Collaboratore);
public record OccupazioneDto(int PassoMinuti, List<PersonaPianificabileDto> Persone, List<OccupazioneGiornoDto> Giorni);

public record VeicoloPresenteDto(int CommessaId, short Anno, int Numero, string Titolo, string? Veicolo, DateOnly Dal,
    DateOnly Al);
public record PostiGiornoDto(DateOnly Data, int Occupati, bool Superato);
public record CommessaSenzaDateDto(int CommessaId, short Anno, int Numero, string Titolo, bool MancaArrivo, bool MancaConsegna);
/// <param name="Posti">Null se l'azienda non indica quanti veicoli ospita: il controllo non compare.</param>
public record PostiDto(int? Posti, List<PostiGiornoDto> Giorni, List<VeicoloPresenteDto> Veicoli,
    List<CommessaSenzaDateDto> DaCompletare);

public sealed class LavoroPianificatoValidator : AbstractValidator<LavoroPianificatoRequest>
{
    public LavoroPianificatoValidator()
    {
        RuleFor(x => x.FaseId).GreaterThan(0).WithMessage("Scegli la fase");
        RuleFor(x => x.DipendenteId).GreaterThan(0).WithMessage("Scegli il dipendente");
        RuleFor(x => x.Data).NotEqual(default(DateOnly)).WithMessage("Indica la data");
        RuleFor(x => x.Minuti).GreaterThan(0).WithMessage("La durata deve essere maggiore di zero")
            .LessThanOrEqualTo(OreEndpoints.MinutiMassimiGiorno).WithMessage("Al massimo 16 ore");
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public sealed class SpostaLavoroValidator : AbstractValidator<SpostaLavoroRequest>
{
    public SpostaLavoroValidator()
    {
        RuleFor(x => x.DipendenteId).GreaterThan(0).WithMessage("Scegli il dipendente");
        RuleFor(x => x.Data).NotEqual(default(DateOnly)).WithMessage("Indica la data");
    }
}

// --- Endpoint ---

/// <summary>/aziende/{aziendaId}/gestione/pianificazione.</summary>
public static class PianificazioneEndpoints
{
    public const string FaseChiusa = "La fase è fatta, o la commessa è consegnata o annullata";
    public const string Cambiato = "Il lavoro è stato modificato nel frattempo: ricarica";

    public sealed record Servizi(AllestimentiDbContext Db, ContestoRichiesta Ctx, NotificheLavori Notifiche, TimeProvider Clock);

    public static void MapPianificazione(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (DateOnly dal, DateOnly al, AllestimentiDbContext db, CancellationToken ct) =>
            OreEndpoints.Intervallo(dal, al) is { } errore
                ? errore
                : Results.Ok(await LavoriAsync(db, db.LavoriPianificati.Where(l => l.Data >= dal && l.Data <= al), ct)));

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await LeggiAsync(db, id, ct) is { } x ? Results.Ok(x) : Results.NotFound());

        g.MapPost("/", CreaAsync).Valida<LavoroPianificatoRequest>();
        g.MapPut("/{id:int}", AggiornaAsync).Valida<LavoroPianificatoRequest>();
        g.MapPost("/{id:int}/sposta", SpostaAsync).Valida<SpostaLavoroRequest>();
        g.MapDelete("/{id:int}", EliminaAsync);

        g.MapGet("/da-pianificare", async (AllestimentiDbContext db, ContestoRichiesta ctx, TimeProvider clock,
            CancellationToken ct) =>
        {
            var oggi = await db.OggiAsync(ctx.AziendaId, clock, ct);
            return Results.Ok((await FasiAsync(db, oggi, ct)).Where(f => f.Residui > 0)
                .OrderBy(f => f.Scadenza ?? DateOnly.MaxValue).ThenBy(f => f.CommessaAnno).ThenBy(f => f.CommessaNumero)
                .ThenBy(f => f.FaseId).ToList());
        });

        g.MapGet("/occupazione", async (DateOnly dal, DateOnly al, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
            OreEndpoints.Intervallo(dal, al) is { } errore
                ? errore
                : Results.Ok(await OccupazioneAsync(db, ctx.AziendaId, dal, al, ct)));

        g.MapGet("/posti", async (DateOnly dal, DateOnly al, AllestimentiDbContext db, ContestoRichiesta ctx,
            CancellationToken ct) =>
            OreEndpoints.Intervallo(dal, al) is { } errore
                ? errore
                : Results.Ok(await PostiAsync(db, ctx.AziendaId, dal, al, ct)));
    }

    // --- Salvataggio ---

    private static async Task<IResult> CreaAsync(LavoroPianificatoRequest req, [AsParameters] Servizi s, CancellationToken ct)
    {
        if (await VerificaAsync(s.Db, s.Ctx.AziendaId, req.FaseId, req.DipendenteId, req.Minuti, ct) is { } errore) return errore;
        var x = new LavoroPianificato();
        Applica(x, req);
        x.Firma(s.Ctx, true);
        s.Db.LavoriPianificati.Add(x);
        await s.Db.SaveChangesAsync(ct);
        await s.Notifiche.InviaAsync(null, x, ct);
        return Results.Created((string?)null, await LeggiAsync(s.Db, x.Id, ct));
    }

    private static async Task<IResult> AggiornaAsync(int id, LavoroPianificatoRequest req, [AsParameters] Servizi s,
        CancellationToken ct)
    {
        if (await s.Db.LavoriPianificati.FirstOrDefaultAsync(l => l.Id == id, ct) is not { } x) return Results.NotFound();
        if (Versione(s.Db, x) != req.Xmin) return Esiti.Conflitto(Cambiato);
        if (await VerificaAsync(s.Db, s.Ctx.AziendaId, req.FaseId, req.DipendenteId, req.Minuti, ct) is { } errore) return errore;
        var prima = Istantanea.Di(x);
        Applica(x, req);
        return await SalvaModificaAsync(x, prima, s, ct);
    }

    // Trascinamento: cambiano solo data e persona.
    private static async Task<IResult> SpostaAsync(int id, SpostaLavoroRequest req, [AsParameters] Servizi s, CancellationToken ct)
    {
        if (await s.Db.LavoriPianificati.FirstOrDefaultAsync(l => l.Id == id, ct) is not { } x) return Results.NotFound();
        if (Versione(s.Db, x) != req.Xmin) return Esiti.Conflitto(Cambiato);
        // La durata non cambia: il passo si controlla solo quando la si scrive.
        if (await VerificaAsync(s.Db, s.Ctx.AziendaId, x.FaseId, req.DipendenteId, null, ct) is { } errore) return errore;
        if (x.Data == req.Data && x.DipendenteId == req.DipendenteId) return Results.Ok(await LeggiAsync(s.Db, id, ct));
        var prima = Istantanea.Di(x);
        x.Data = req.Data;
        x.DipendenteId = req.DipendenteId;
        return await SalvaModificaAsync(x, prima, s, ct);
    }

    private static async Task<IResult> SalvaModificaAsync(LavoroPianificato x, Istantanea prima, Servizi s, CancellationToken ct)
    {
        x.Sequenza++;
        x.Firma(s.Ctx, false);
        if (await s.Db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        await s.Notifiche.InviaAsync(prima, x, ct);
        return Results.Ok(await LeggiAsync(s.Db, x.Id, ct));
    }

    private static async Task<IResult> EliminaAsync(int id, [AsParameters] Servizi s, CancellationToken ct)
    {
        if (await s.Db.LavoriPianificati.FirstOrDefaultAsync(l => l.Id == id, ct) is not { } x) return Results.NotFound();
        var prima = Istantanea.Di(x);
        s.Db.LavoriPianificati.Remove(x);
        if (await s.Db.SalvaOConflittoAsync(Cambiato, ct) is { } conflitto) return conflitto;
        await s.Notifiche.InviaAsync(prima, null, ct);
        return Results.NoContent();
    }

    private static uint Versione(AllestimentiDbContext db, LavoroPianificato x)
        => db.Entry(x).Property<uint>(AllestimentiDbContext.Xmin).CurrentValue;

    private static void Applica(LavoroPianificato x, LavoroPianificatoRequest req)
    {
        x.FaseId = req.FaseId;
        x.DipendenteId = req.DipendenteId;
        x.Data = req.Data;
        x.Minuti = req.Minuti;
        x.OraInizio = req.OraInizio;
        x.Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
    }

    /// <summary>
    /// Fase dell'azienda (le commesse sono filtrate) ancora aperta, dipendente attivo che registra le ore, durata
    /// multipla del passo. Andare oltre la capienza è ammesso.
    /// </summary>
    private static async Task<IResult?> VerificaAsync(AllestimentiDbContext db, int aziendaId, int faseId, int dipendenteId,
        int? minuti, CancellationToken ct)
    {
        var fase = await (from f in db.FasiCommessa
                          join c in db.Commesse on f.CommessaId equals c.Id
                          where f.Id == faseId
                          select new { f.Stato, Commessa = c.Stato }).AsNoTracking().FirstOrDefaultAsync(ct);
        if (fase is null) return Esiti.Campo("faseId", "Fase non trovata");
        if (fase.Stato == StatoFase.Fatta || fase.Commessa is StatoCommessa.Consegnata or StatoCommessa.Annullata)
            return Esiti.Conflitto(FaseChiusa);
        if (await VerificaDipendenteAsync(db, dipendenteId, ct) is { } errore) return errore;
        if (minuti is { } m)
        {
            var passo = await db.Aziende.Where(a => a.Id == aziendaId).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct);
            if (m % passo != 0) return Esiti.Campo("minuti", $"La durata deve essere un multiplo di {passo} minuti");
        }
        return null;
    }

    internal static async Task<IResult?> VerificaDipendenteAsync(AllestimentiDbContext db, int dipendenteId, CancellationToken ct)
    {
        var d = await db.Dipendenti.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dipendenteId, ct);
        if (d is null) return Esiti.Campo("dipendenteId", "Dipendente non trovato");
        if (!d.Attivo) return Esiti.Campo("dipendenteId", "Dipendente disattivato");
        return d.RegistraOre ? null : Esiti.Campo("dipendenteId", "Il dipendente non registra ore");
    }

    // --- Lettura ---

    private static async Task<LavoroPianificatoDto?> LeggiAsync(AllestimentiDbContext db, int id, CancellationToken ct)
        => (await LavoriAsync(db, db.LavoriPianificati.Where(l => l.Id == id), ct)).FirstOrDefault();

    internal static async Task<List<LavoroPianificatoDto>> LavoriAsync(AllestimentiDbContext db,
        IQueryable<LavoroPianificato> q, CancellationToken ct)
    {
        var righe = await (from l in q.AsNoTracking()
                           join f in db.FasiCommessa on l.FaseId equals f.Id
                           join c in db.Commesse on f.CommessaId equals c.Id
                           join d in db.Dipendenti on l.DipendenteId equals d.Id
                           orderby l.Data, l.OraInizio, l.Id
                           select new
                           {
                               L = l,
                               Xmin = EF.Property<uint>(l, AllestimentiDbContext.Xmin),
                               Fase = f.Descrizione,
                               CommessaId = c.Id, c.Anno, c.Numero, c.Titolo,
                               Veicolo = db.Veicoli.Where(v => v.Id == c.VeicoloId)
                                   .Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio)).FirstOrDefault(),
                               Nome = d.Nome + " " + d.Cognome,
                               Registrati = db.RegistrazioniOre.Where(r => r.LavoroPianificatoId == l.Id).Sum(r => (int?)r.Minuti) ?? 0,
                           }).ToListAsync(ct);
        return [.. righe.Select(r => new LavoroPianificatoDto(r.L.Id, r.L.FaseId, r.Fase, r.CommessaId, r.Anno, r.Numero,
            r.Titolo, r.Veicolo, r.L.DipendenteId, r.Nome, r.L.Data, r.L.OraInizio, r.L.Minuti, r.L.Note, r.Registrati, r.Xmin))];
    }

    /// <summary>
    /// Le fasi delle commesse né consegnate né annullate, con l'avanzamento: previste meno registrate e meno pianificate
    /// da oggi in poi senza ore collegate.
    /// </summary>
    internal static async Task<List<FaseDaPianificareDto>> FasiAsync(AllestimentiDbContext db, DateOnly oggi, CancellationToken ct)
    {
        var righe = await (from f in db.FasiCommessa
                           join c in db.Commesse on f.CommessaId equals c.Id
                           where c.Stato != StatoCommessa.Consegnata && c.Stato != StatoCommessa.Annullata
                           select new
                           {
                               F = f, C = c,
                               Veicolo = db.Veicoli.Where(v => v.Id == c.VeicoloId)
                                   .Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio)).FirstOrDefault(),
                               Registrati = db.RegistrazioniOre.Where(r => r.FaseId == f.Id).Sum(r => (int?)r.Minuti) ?? 0,
                               Pianificati = db.LavoriPianificati
                                   .Where(l => l.FaseId == f.Id && l.Data >= oggi
                                               && !db.RegistrazioniOre.Any(r => r.LavoroPianificatoId == l.Id))
                                   .Sum(l => (int?)l.Minuti) ?? 0,
                           }).AsNoTracking().ToListAsync(ct);
        return [.. righe.Select(r =>
        {
            var scadenza = Avanzamento.Scadenza(r.F.EntroIl, r.C.ConsegnaPrevista);
            var residui = Avanzamento.Residui(r.F.MinutiPrevisti, r.F.Stato, r.Registrati, r.Pianificati);
            return new FaseDaPianificareDto(r.F.Id, r.F.Descrizione, r.C.Id, r.C.Anno, r.C.Numero, r.C.Titolo, r.Veicolo,
                r.C.Stato, r.F.MinutiPrevisti, r.Registrati, r.Pianificati, residui, scadenza, scadenza < oggi,
                Avanzamento.Inizio(r.F.NonPrimaDel, r.C.ArrivatoIl, r.C.ArrivoPrevisto), r.F.DipendentePreferitoId,
                r.F.DopoFaseId);
        })];
    }

    /// <summary>I lavori che valgono davvero: quelli di una commessa annullata non si fanno.</summary>
    internal static IQueryable<LavoroPianificato> Previsti(AllestimentiDbContext db)
        => db.LavoriPianificati.AsNoTracking().Where(l => db.FasiCommessa.Any(f => f.Id == l.FaseId
            && db.Commesse.Any(c => c.Id == f.CommessaId && c.Stato != StatoCommessa.Annullata)));

    /// <summary>
    /// Per giorno e persona: capienza (ore giornaliere meno le assenze, zero nei giorni non lavorativi) e minuti
    /// pianificati. Persone: chi registra le ore ed è attivo, più chi ha comunque lavori nell'intervallo.
    /// </summary>
    internal static async Task<OccupazioneDto> OccupazioneAsync(AllestimentiDbContext db, int aziendaId, DateOnly dal,
        DateOnly al, CancellationToken ct)
    {
        var lavori = await Previsti(db)
            .Where(l => l.Data >= dal && l.Data <= al)
            .GroupBy(l => new { l.DipendenteId, l.Data })
            .Select(g => new { g.Key.DipendenteId, g.Key.Data, Minuti = g.Sum(l => l.Minuti) })
            .ToListAsync(ct);
        var conLavori = lavori.Select(l => l.DipendenteId).Distinct().ToList();
        var persone = await db.Dipendenti.AsNoTracking()
            .Where(d => d.Attivo && d.RegistraOre || conLavori.Contains(d.Id))
            .OrderBy(d => d.Nome).ThenBy(d => d.Cognome).ThenBy(d => d.Id)
            .Select(d => new { d.Id, Nome = d.Nome + " " + d.Cognome, d.OreGiornata, d.Rapporto, Disponibile = d.Attivo && d.RegistraOre })
            .ToListAsync(ct);
        var assenze = (await db.Assenze.AsNoTracking().Where(a => a.Data >= dal && a.Data <= al).ToListAsync(ct))
            .ToLookup(a => (a.DipendenteId, a.Data));
        var pianificati = lavori.ToDictionary(l => (l.DipendenteId, l.Data), l => l.Minuti);
        var passo = await db.Aziende.Where(a => a.Id == aziendaId).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct);

        var giorni = new List<OccupazioneGiornoDto>();
        for (var data = dal; data <= al; data = data.AddDays(1))
        {
            var lavorativo = FestivitaItaliane.ELavorativo(data);
            giorni.Add(new(data, lavorativo,
            [
                .. persone.Select(p =>
                {
                    var giornata = Assenza.MinutiGiornata(p.OreGiornata);
                    var assente = Math.Min(giornata, assenze[(p.Id, data)].Sum(a => a.MinutiEffettivi(p.OreGiornata)));
                    var capienza = lavorativo && p.Disponibile ? giornata - assente : 0;
                    return new OccupazionePersonaDto(p.Id, capienza, pianificati.GetValueOrDefault((p.Id, data)), assente);
                }),
            ]));
        }
        return new OccupazioneDto(passo, [.. persone.Select(p => new PersonaPianificabileDto(p.Id, p.Nome,
            p.Rapporto == RapportoPersona.Collaboratore))], giorni);
    }

    /// <summary>
    /// Una commessa occupa un posto da quando il veicolo arriva (reale, altrimenti previsto) a quando viene consegnato
    /// (reale, altrimenti previsto). Senza una delle due date non si conta e si segnala.
    /// </summary>
    private static async Task<PostiDto> PostiAsync(AllestimentiDbContext db, int aziendaId, DateOnly dal, DateOnly al,
        CancellationToken ct)
    {
        var posti = await db.Aziende.Where(a => a.Id == aziendaId).Select(a => (int?)a.PostiOfficina).FirstAsync(ct);
        if (posti is null) return new PostiDto(null, [], [], []);

        var commesse = await db.Commesse.AsNoTracking().Where(c => c.Stato != StatoCommessa.Annullata)
            .Select(c => new
            {
                c.Id, c.Anno, c.Numero, c.Titolo, c.VeicoloId,
                Arrivo = c.ArrivatoIl ?? c.ArrivoPrevisto,
                Consegna = c.ConsegnatoIl ?? c.ConsegnaPrevista,
                Veicolo = db.Veicoli.Where(v => v.Id == c.VeicoloId)
                    .Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio)).FirstOrDefault(),
            })
            .OrderBy(c => c.Anno).ThenBy(c => c.Numero).ToListAsync(ct);
        var presenti = commesse.Where(c => c.Arrivo <= al && c.Consegna >= dal).ToList();

        var giorni = new List<PostiGiornoDto>();
        for (var data = dal; data <= al; data = data.AddDays(1))
        {
            // Due commesse sullo stesso veicolo occupano un posto solo.
            var occupati = presenti.Where(c => c.Arrivo <= data && c.Consegna >= data)
                .Select(c => c.VeicoloId ?? -c.Id).Distinct().Count();
            giorni.Add(new(data, occupati, occupati > posti));
        }
        return new PostiDto(posti, giorni,
            [.. presenti.Select(c => new VeicoloPresenteDto(c.Id, c.Anno, c.Numero, c.Titolo, c.Veicolo, c.Arrivo!.Value,
                c.Consegna!.Value))],
            [.. commesse.Where(c => c.Arrivo is null || c.Consegna is null)
                .Select(c => new CommessaSenzaDateDto(c.Id, c.Anno, c.Numero, c.Titolo, c.Arrivo is null, c.Consegna is null))]);
    }
}

// --- Notifiche dei lavori ---

/// <summary>Come era un lavoro prima della modifica: decide chi avvisare.</summary>
public sealed record Istantanea(int DipendenteId, int FaseId, DateOnly Data, TimeOnly? OraInizio)
{
    public static Istantanea Di(LavoroPianificato l) => new(l.DipendenteId, l.FaseId, l.Data, l.OraInizio);
}

/// <summary>Assegnazione, spostamento e rimozione dei lavori di oggi o futuri, dopo il salvataggio.</summary>
public sealed class NotificheLavori(AllestimentiDbContext db, ContestoRichiesta ctx, ServizioNotifiche notifiche,
    TimeProvider clock, ILogger<NotificheLavori> log)
{
    private sealed record Avviso(int DipendenteId, string Azione, int FaseId, DateOnly Data);

    public Task InviaAsync(Istantanea? prima, LavoroPianificato? dopo, CancellationToken ct)
        => InviaAsync([(prima, dopo is null ? null : Istantanea.Di(dopo))], ct);

    public async Task InviaAsync(IReadOnlyList<(Istantanea? Prima, Istantanea? Dopo)> modifiche, CancellationToken ct)
        => await ConsegnaAsync(await PreparaAsync(modifiche, ct), ct);

    /// <summary>Invia i messaggi preparati. Un errore si registra nel log: il lavoro resta salvato.</summary>
    public async Task ConsegnaAsync(IReadOnlyList<Notifica> messaggi, CancellationToken ct)
    {
        try
        {
            await notifiche.InviaAsync(messaggi, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Notifiche dei lavori pianificati non inviate");
        }
    }

    /// <summary>I messaggi per chi è interessato dalle modifiche.</summary>
    public async Task<IReadOnlyList<Notifica>> PreparaAsync(IReadOnlyList<(Istantanea? Prima, Istantanea? Dopo)> modifiche,
        CancellationToken ct)
    {
        try
        {
            var oggi = await db.OggiAsync(ctx.AziendaId, clock, ct);
            var avvisi = new List<Avviso>();
            foreach (var (prima, dopo) in modifiche)
            {
                if (prima == dopo) continue;
                if (prima is not null && dopo is not null && prima.DipendenteId == dopo.DipendenteId)
                {
                    if (prima.Data >= oggi || dopo.Data >= oggi)
                        avvisi.Add(new(dopo.DipendenteId, "Lavoro spostato", dopo.FaseId, dopo.Data));
                    continue;
                }
                if (prima is not null && prima.Data >= oggi)
                    avvisi.Add(new(prima.DipendenteId, "Lavoro tolto", prima.FaseId, prima.Data));
                if (dopo is not null && dopo.Data >= oggi)
                    avvisi.Add(new(dopo.DipendenteId, "Nuovo lavoro", dopo.FaseId, dopo.Data));
            }
            if (avvisi.Count == 0) return [];

            var dipendenti = avvisi.Select(a => a.DipendenteId).Distinct().ToList();
            var utenti = await db.Dipendenti.AsNoTracking()
                .Where(d => dipendenti.Contains(d.Id) && d.Attivo && d.UtenteId != null)
                .ToDictionaryAsync(d => d.Id, d => d.UtenteId!.Value, ct);
            var fasi = avvisi.Select(a => a.FaseId).Distinct().ToList();
            var titoli = await (from f in db.FasiCommessa
                                join c in db.Commesse on f.CommessaId equals c.Id
                                where fasi.Contains(f.Id)
                                select new { f.Id, f.Descrizione, c.Titolo }).ToDictionaryAsync(x => x.Id, ct);
            var azienda = await db.Aziende.Where(a => a.Id == ctx.AziendaId).Select(a => a.RagioneSociale).FirstAsync(ct);

            var italiano = CultureInfo.GetCultureInfo("it-IT");
            return [.. avvisi.Where(a => utenti.ContainsKey(a.DipendenteId) && titoli.ContainsKey(a.FaseId))
                .Select(a => new Notifica(utenti[a.DipendenteId], azienda,
                    $"{a.Azione}: {titoli[a.FaseId].Descrizione} · {titoli[a.FaseId].Titolo} · {a.Data.ToString("ddd dd/MM", italiano)}",
                    TestiNotifiche.LinkAgenda(ctx.AziendaId, a.Data)))];
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Notifiche dei lavori pianificati non preparate");
            return [];
        }
    }
}
