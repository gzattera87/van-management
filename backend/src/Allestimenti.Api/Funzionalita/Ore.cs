using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Allestimenti.Domain.Contesto;
using Allestimenti.Domain.Entita;
using Allestimenti.Infrastructure.Contesto;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Api.Funzionalita;

// --- Contratti: mai costi né importi ---

/// <summary>
/// Ore da registrare. <see cref="DipendenteId"/> conta solo nell'area amministrativa: per gli altri ruoli le ore sono
/// sempre di chi le registra, qualunque valore invii il client.
/// </summary>
public record OreRequest(int? DipendenteId, DateOnly Data, int? CommessaId, int? FaseId, int? TipoLavorazioneId, int Minuti,
    string? Note, Guid? ChiaveClient, int? LavoroPianificatoId = null);

public record OreDto(int Id, int DipendenteId, string DipendenteNome, DateOnly Data, int? CommessaId, short? CommessaAnno,
    int? CommessaNumero, string? CommessaTitolo, int? FaseId, string? FaseDescrizione, int? TipoLavorazioneId,
    string? TipoLavorazioneNome, int Minuti, string? Note, Guid? ChiaveClient, List<string> Avvisi);

/// <summary>Passo delle durate dell'azienda e commesse su cui registrare: la copia locale dell'area Officina.</summary>
public record ElencoPerOreDto(int PassoMinuti, List<CommessaPerOreDto> Commesse);

public record FasePerOreDto(int Id, string Descrizione, StatoFase Stato);
public record CommessaPerOreDto(int Id, short Anno, int Numero, string Titolo, string Cliente, string? Veicolo, StatoCommessa Stato,
    List<FasePerOreDto> Fasi);

public sealed class OreValidator : AbstractValidator<OreRequest>
{
    public OreValidator()
    {
        RuleFor(x => x.Data).NotEqual(default(DateOnly)).WithMessage("Indica la data");
        RuleFor(x => x.Minuti).GreaterThan(0).WithMessage("La durata deve essere maggiore di zero")
            .LessThanOrEqualTo(OreEndpoints.MinutiMassimiGiorno).WithMessage("Al massimo 16 ore");
        RuleFor(x => x.Note).MaximumLength(500);
        RuleFor(x => x.ChiaveClient).Must(k => k != Guid.Empty).When(x => x.ChiaveClient is not null)
            .WithMessage("Chiave non valida");
        RuleFor(x => x.FaseId).Null().When(x => x.CommessaId is null).WithMessage("La fase richiede la commessa");
        RuleFor(x => x.Note).Must(n => !string.IsNullOrWhiteSpace(n)).When(x => x.CommessaId is null)
            .WithMessage("Per un'attività interna scrivi che cosa hai fatto");
    }
}

// --- Endpoint ---

public static class OreEndpoints
{
    public const int MinutiMassimiGiorno = 16 * 60;
    public const int MinutiAvviso = 10 * 60;
    public const int GiorniMassimi = 93;
    public const string AvvisoGiornataLunga = "Giornata di oltre 10 ore: controlla le durate";
    public const string AvvisoAssenza = "C'è un'assenza a giornata intera in questa data";

    public sealed record Servizi(AllestimentiDbContext Db, ContestoRichiesta Ctx, IStatoPeriodo Periodo, TimeProvider Clock);

    /// <summary>/aziende/{aziendaId}/ore: le proprie ore.</summary>
    public static void MapOre(this RouteGroupBuilder g)
    {

        // Commesse su cui registrare, con le fasi: è la copia che l'app tiene sul dispositivo per lavorare senza rete.
        g.MapGet("/commesse", async (AllestimentiDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var stati = new[] { StatoCommessa.DaIniziare, StatoCommessa.InLavorazione, StatoCommessa.Sospesa, StatoCommessa.Completata };
            var commesse = await db.Commesse.AsNoTracking().Where(c => stati.Contains(c.Stato))
                .OrderBy(c => c.Stato == StatoCommessa.InLavorazione ? 0 : 1).ThenBy(c => c.Anno).ThenBy(c => c.Numero)
                .Take(300)
                .Select(c => new CommessaPerOreDto(c.Id, c.Anno, c.Numero, c.Titolo,
                    db.Soggetti.Where(s => s.Id == c.SoggettoId).Select(s => s.NomeCompleto).First(),
                    db.Veicoli.Where(v => v.Id == c.VeicoloId).Select(v => v.Marca + " " + v.Modello + " " + (v.Targa ?? v.Telaio))
                        .FirstOrDefault(),
                    c.Stato,
                    c.Fasi.OrderBy(f => f.Ordine).ThenBy(f => f.Id).Select(f => new FasePerOreDto(f.Id, f.Descrizione, f.Stato)).ToList()))
                .ToListAsync(ct);
            var passo = await db.Aziende.Where(a => a.Id == ctx.AziendaId).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct);
            return Results.Ok(new ElencoPerOreDto(passo, commesse));
        });
        g.MapGet("/", async (DateOnly? dal, DateOnly? al, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            var oggi = await s.Db.OggiAsync(s.Ctx.AziendaId, s.Clock, ct);
            var da = dal ?? al ?? oggi;
            var a = al ?? da;
            if (Intervallo(da, a) is { } errore) return errore;
            var righe = await Elenco(s.Db).Where(x => x.DipendenteId == s.Ctx.DipendenteId && x.Data >= da && x.Data <= a)
                .ToListAsync(ct);
            return Results.Ok(await ADtoAsync(s.Db, righe, [], ct));
        });

        g.MapGet("/{id:int}", async (int id, [AsParameters] Servizi s, CancellationToken ct) =>
            await s.Db.RegistrazioniOre.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.DipendenteId == s.Ctx.DipendenteId, ct)
                is { } x ? Results.Ok((await ADtoAsync(s.Db, [x], [], ct))[0]) : Results.NotFound());

        // Il dipendente è sempre quello di chi registra.
        g.MapPost("/", (OreRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
            s.Ctx.RegistraOre
                ? CreaAsync(req, s.Ctx.DipendenteId, s, ct)
                : Task.FromResult<IResult>(Results.Problem(statusCode: 403, title: "Non registri le ore"))).Valida<OreRequest>();

        g.MapPut("/{id:int}", async (int id, OreRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
            await s.Db.RegistrazioniOre.FirstOrDefaultAsync(x => x.Id == id && x.DipendenteId == s.Ctx.DipendenteId, ct)
                is { } x ? await AggiornaAsync(x, req, x.DipendenteId, s, ct) : Results.NotFound()).Valida<OreRequest>();

        g.MapDelete("/{id:int}", async (int id, [AsParameters] Servizi s, CancellationToken ct) =>
            await s.Db.RegistrazioniOre.FirstOrDefaultAsync(x => x.Id == id && x.DipendenteId == s.Ctx.DipendenteId, ct)
                is { } x ? await EliminaAsync(x, s, ct) : Results.NotFound());
    }

    /// <summary>/aziende/{aziendaId}/admin/ore: le ore di tutti, anche per conto di altri.</summary>
    public static void MapOreAdmin(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (DateOnly dal, DateOnly al, int? dipendenteId, int? commessaId, AllestimentiDbContext db,
            CancellationToken ct) =>
        {
            if (Intervallo(dal, al) is { } errore) return errore;
            var q = Elenco(db).Where(x => x.Data >= dal && x.Data <= al);
            if (dipendenteId is { } d) q = q.Where(x => x.DipendenteId == d);
            if (commessaId is { } c) q = q.Where(x => x.CommessaId == c);
            return Results.Ok(await ADtoAsync(db, await q.ToListAsync(ct), [], ct));
        });

        g.MapGet("/{id:int}", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
            await db.RegistrazioniOre.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct)
                is { } x ? Results.Ok((await ADtoAsync(db, [x], [], ct))[0]) : Results.NotFound());

        g.MapPost("/", (OreRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
            req.DipendenteId is { } d
                ? CreaAsync(req, d, s, ct)
                : Task.FromResult(Esiti.Campo("dipendenteId", "Indica il dipendente"))).Valida<OreRequest>();

        g.MapPut("/{id:int}", async (int id, OreRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
            await s.Db.RegistrazioniOre.FirstOrDefaultAsync(x => x.Id == id, ct)
                is { } x ? await AggiornaAsync(x, req, req.DipendenteId ?? x.DipendenteId, s, ct) : Results.NotFound())
            .Valida<OreRequest>();

        g.MapDelete("/{id:int}", async (int id, [AsParameters] Servizi s, CancellationToken ct) =>
            await s.Db.RegistrazioniOre.FirstOrDefaultAsync(x => x.Id == id, ct)
                is { } x ? await EliminaAsync(x, s, ct) : Results.NotFound());
    }

    // --- Salvataggio ---

    private static async Task<IResult> CreaAsync(OreRequest req, int dipendenteId, Servizi s, CancellationToken ct)
    {
        // Invio ripetuto: la risposta è andata persa e l'app riprova. Vale anche se nel frattempo il mese è cambiato.
        if (req.ChiaveClient is { } chiave
            && await s.Db.RegistrazioniOre.AsNoTracking().FirstOrDefaultAsync(x => x.ChiaveClient == chiave, ct) is { } gia)
            return gia.DipendenteId == dipendenteId
                ? Results.Ok((await ADtoAsync(s.Db, [gia], [], ct))[0])
                : Esiti.Conflitto("La chiave del dispositivo è già stata usata");

        var x = new RegistrazioneOre { ChiaveClient = req.ChiaveClient };
        var esito = await ApplicaAsync(x, req, dipendenteId, true, s, ct);
        if (esito.Errore is not null) return esito.Errore;
        s.Db.RegistrazioniOre.Add(x);
        x.Firma(s.Ctx, true);
        if (await s.Db.SalvaOConflittoAsync("Registrazione già inviata", ct) is { } conflitto) return conflitto;
        return Results.Created((string?)null, (await ADtoAsync(s.Db, [x], esito.Avvisi, ct))[0]);
    }

    private static async Task<IResult> AggiornaAsync(RegistrazioneOre x, OreRequest req, int dipendenteId, Servizi s,
        CancellationToken ct)
    {
        // Vale lo stato del mese d'origine e, se la data cambia, anche quello del mese di destinazione.
        if (await s.Periodo.MotivoBloccoAsync(x.Data, s.Ctx.Ruolo, ct) is { } blocco) return Esiti.Conflitto(blocco);
        if (await s.Db.ConsuntivoChiusoAsync(x.CommessaId, ct)) return Esiti.Conflitto(ConsuntivoEndpoints.Chiuso);
        var esito = await ApplicaAsync(x, req, dipendenteId, false, s, ct);
        if (esito.Errore is not null) return esito.Errore;
        x.Firma(s.Ctx, false);
        if (await s.Db.SalvaOConflittoAsync("Registrazione già inviata", ct) is { } conflitto) return conflitto;
        return Results.Ok((await ADtoAsync(s.Db, [x], esito.Avvisi, ct))[0]);
    }

    private static async Task<IResult> EliminaAsync(RegistrazioneOre x, Servizi s, CancellationToken ct)
    {
        if (await s.Periodo.MotivoBloccoAsync(x.Data, s.Ctx.Ruolo, ct) is { } blocco) return Esiti.Conflitto(blocco);
        if (await s.Db.ConsuntivoChiusoAsync(x.CommessaId, ct)) return Esiti.Conflitto(ConsuntivoEndpoints.Chiuso);
        s.Db.RegistrazioniOre.Remove(x);
        await s.Db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private sealed record Esito(IResult? Errore, List<string> Avvisi);

    /// <summary>
    /// Controlli e valori della registrazione: dipendente dell'azienda (le query sono filtrate, uno di un'altra azienda
    /// risulta "non trovato"), data non futura, passo delle durate, commessa e fase, stato del mese, limiti della giornata.
    /// Poi gli effetti: la prima ora porta la commessa in lavorazione e la fase in corso.
    /// </summary>
    private static async Task<Esito> ApplicaAsync(RegistrazioneOre x, OreRequest req, int dipendenteId, bool nuova, Servizi s,
        CancellationToken ct)
    {
        static Esito No(IResult errore) => new(errore, []);
        var db = s.Db;

        var d = await db.Dipendenti.AsNoTracking().FirstOrDefaultAsync(p => p.Id == dipendenteId, ct);
        if (d is null) return No(Esiti.Campo("dipendenteId", "Dipendente non trovato"));
        if (nuova || x.DipendenteId != d.Id)
        {
            if (!d.Attivo) return No(Esiti.Campo("dipendenteId", "Dipendente disattivato"));
            if (!d.RegistraOre) return No(Esiti.Campo("dipendenteId", "Il dipendente non registra ore"));
        }

        var oggi = await db.OggiAsync(s.Ctx.AziendaId, s.Clock, ct);
        if (req.Data > oggi) return No(Esiti.Campo("data", "Non puoi registrare ore future"));

        var passo = await db.Aziende.Where(a => a.Id == s.Ctx.AziendaId).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct);
        if (req.Minuti % passo != 0) return No(Esiti.Campo("minuti", $"La durata deve essere un multiplo di {passo} minuti"));

        Commessa? commessa = null;
        FaseCommessa? fase = null;
        if (req.CommessaId is { } commessaId)
        {
            commessa = await db.Commesse.FirstOrDefaultAsync(c => c.Id == commessaId, ct);
            if (commessa is null) return No(Esiti.Campo("commessaId", "Commessa non trovata"));
            if (commessa.Stato == StatoCommessa.Annullata) return No(Esiti.Conflitto("La commessa è annullata"));
            if (await db.ConsuntivoChiusoAsync(commessaId, ct)) return No(Esiti.Conflitto(ConsuntivoEndpoints.Chiuso));
            if (commessa.Stato == StatoCommessa.Consegnata && s.Ctx.Ruolo != RuoloDipendente.Amministratore)
                return No(Esiti.Conflitto("La commessa è consegnata: solo l'amministratore può registrare ore"));
            if (req.FaseId is { } faseId)
            {
                fase = await db.FasiCommessa.FirstOrDefaultAsync(f => f.Id == faseId && f.CommessaId == commessaId, ct);
                if (fase is null) return No(Esiti.Campo("faseId", "La fase non appartiene alla commessa"));
            }
        }

        // La lavorazione viene dalla fase; altrimenti si sceglie.
        var tipoId = fase?.TipoLavorazioneId ?? req.TipoLavorazioneId;
        if (tipoId is { } t)
        {
            var tipo = await db.TipiLavorazione.AsNoTracking().Where(l => l.Id == t).Select(l => new { l.Attivo }).FirstOrDefaultAsync(ct);
            if (tipo is null) return No(Esiti.Campo("tipoLavorazioneId", "Lavorazione non trovata"));
            if (!tipo.Attivo && tipoId != x.TipoLavorazioneId)
                return No(Esiti.Campo("tipoLavorazioneId", "Lavorazione disattivata"));
        }

        if (await s.Periodo.MotivoBloccoAsync(req.Data, s.Ctx.Ruolo, ct) is { } blocco) return No(Esiti.Conflitto(blocco));

        var altri = await db.RegistrazioniOre.AsNoTracking()
            .Where(r => r.DipendenteId == dipendenteId && r.Data == req.Data && r.Id != x.Id).SumAsync(r => r.Minuti, ct);
        var totale = altri + req.Minuti;
        if (totale > MinutiMassimiGiorno) return No(Esiti.Campo("minuti", "Oltre 16 ore in un giorno non sono ammesse"));
        var avvisi = new List<string>();
        if (totale > MinutiAvviso) avvisi.Add(AvvisoGiornataLunga);
        if (await db.Assenze.AsNoTracking().AnyAsync(a => a.DipendenteId == dipendenteId && a.Data == req.Data && a.GiornataIntera, ct))
            avvisi.Add(AvvisoAssenza);

        x.DipendenteId = dipendenteId;
        x.Data = req.Data;
        x.CommessaId = commessa?.Id;
        x.FaseId = fase?.Id;
        x.TipoLavorazioneId = tipoId;
        x.Minuti = req.Minuti;
        x.Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        // Il collegamento vale solo se il lavoro è di quella persona e di quella fase. Uno non più valido (spostato o
        // tolto mentre il telefono era senza rete) non blocca le ore: si registrano senza collegamento. In modifica
        // senza indicazioni resta quello che c'era, se è ancora coerente.
        var lavoroId = req.LavoroPianificatoId ?? x.LavoroPianificatoId;
        x.LavoroPianificatoId = lavoroId is { } l && fase is not null && await db.LavoriPianificati.AnyAsync(
            p => p.Id == l && p.DipendenteId == dipendenteId && p.FaseId == fase.Id, ct)
            ? l : null;

        if (commessa is not null)
        {
            if (commessa.Stato == StatoCommessa.DaIniziare && commessa.VeicoloId is not null)
            {
                commessa.Stato = StatoCommessa.InLavorazione;
                commessa.ArrivatoIl ??= oggi;
                commessa.Firma(s.Ctx, false);
            }
            if (fase is { Stato: StatoFase.DaFare }) fase.Stato = StatoFase.InCorso;
        }
        return new(null, avvisi);
    }

    // --- Lettura ---

    internal static IResult? Intervallo(DateOnly da, DateOnly a)
    {
        if (a < da) return Esiti.Campo("al", "La data finale precede quella iniziale");
        if (a.DayNumber - da.DayNumber >= GiorniMassimi) return Esiti.Campo("al", $"Al massimo {GiorniMassimi} giorni alla volta");
        return null;
    }

    private static IQueryable<RegistrazioneOre> Elenco(AllestimentiDbContext db)
        => db.RegistrazioniOre.AsNoTracking().OrderBy(x => x.Data).ThenBy(x => x.DipendenteId).ThenBy(x => x.Id);

    /// <summary>Aggiunge i nomi (dipendente, commessa, fase, lavorazione) alle registrazioni: nessun costo.</summary>
    internal static async Task<List<OreDto>> ADtoAsync(AllestimentiDbContext db, IReadOnlyList<RegistrazioneOre> righe,
        List<string> avvisi, CancellationToken ct)
    {
        if (righe.Count == 0) return [];
        var dip = righe.Select(r => r.DipendenteId).Distinct().ToList();
        var com = righe.Select(r => r.CommessaId).OfType<int>().Distinct().ToList();
        var fasi = righe.Select(r => r.FaseId).OfType<int>().Distinct().ToList();
        var tipi = righe.Select(r => r.TipoLavorazioneId).OfType<int>().Distinct().ToList();
        var nomi = await db.Dipendenti.AsNoTracking().Where(d => dip.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, d => d.Nome + " " + d.Cognome, ct);
        var commesse = await db.Commesse.AsNoTracking().Where(c => com.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => new { c.Anno, c.Numero, c.Titolo }, ct);
        var descrizioniFasi = await db.FasiCommessa.AsNoTracking().Where(f => fasi.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, f => f.Descrizione, ct);
        var nomiTipi = await db.TipiLavorazione.AsNoTracking().Where(t => tipi.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Nome, ct);

        return [.. righe.Select(r =>
        {
            var c = r.CommessaId is { } ci ? commesse.GetValueOrDefault(ci) : null;
            return new OreDto(r.Id, r.DipendenteId, nomi.GetValueOrDefault(r.DipendenteId, ""), r.Data, r.CommessaId,
                c?.Anno, c?.Numero, c?.Titolo, r.FaseId, r.FaseId is { } f ? descrizioniFasi.GetValueOrDefault(f) : null,
                r.TipoLavorazioneId, r.TipoLavorazioneId is { } t ? nomiTipi.GetValueOrDefault(t) : null, r.Minuti, r.Note,
                r.ChiaveClient, avvisi);
        })];
    }
}

// --- Ore di una commessa, per l'Ufficio: nomi, fasi, durate; mai costi ---

public record OreFaseDto(int? FaseId, string Descrizione, int MinutiPrevisti, int Minuti);
public record OrePersonaDto(int DipendenteId, string Nome, int Minuti);
public record OreRigaCommessaDto(int Id, DateOnly Data, string Dipendente, string? Fase, int Minuti, string? Note);
public record OreCommessaDto(int Minuti, List<OreFaseDto> Fasi, List<OrePersonaDto> Persone, List<OreRigaCommessaDto> Righe);

public static class OreCommessaEndpoints
{
    /// <summary>/aziende/{aziendaId}/gestione/commesse/{id}/ore.</summary>
    public static void MapOreCommessa(this RouteGroupBuilder g)
    {
        g.MapGet("/{id:int}/ore", async (int id, AllestimentiDbContext db, CancellationToken ct) =>
        {
            if (!await db.Commesse.AnyAsync(c => c.Id == id, ct)) return Results.NotFound();
            var righe = await db.RegistrazioniOre.AsNoTracking().Where(r => r.CommessaId == id)
                .OrderByDescending(r => r.Data).ThenByDescending(r => r.Id).ToListAsync(ct);
            var fasi = await db.FasiCommessa.AsNoTracking().Where(f => f.CommessaId == id).OrderBy(f => f.Ordine)
                .ThenBy(f => f.Id).ToListAsync(ct);
            var nomi = await CommesseEndpoints.NomiDipendentiAsync(db, righe.Select(r => (int?)r.DipendenteId), ct);

            var perFase = fasi.Select(f => new OreFaseDto(f.Id, f.Descrizione, f.MinutiPrevisti,
                righe.Where(r => r.FaseId == f.Id).Sum(r => r.Minuti))).ToList();
            var senzaFase = righe.Where(r => r.FaseId is null).Sum(r => r.Minuti);
            if (senzaFase > 0) perFase.Add(new OreFaseDto(null, "Senza fase", 0, senzaFase));
            var persone = righe.GroupBy(r => r.DipendenteId)
                .Select(p => new OrePersonaDto(p.Key, nomi.GetValueOrDefault(p.Key, ""), p.Sum(r => r.Minuti)))
                .OrderByDescending(p => p.Minuti).ThenBy(p => p.Nome).ToList();
            var descrizioni = fasi.ToDictionary(f => f.Id, f => f.Descrizione);
            return Results.Ok(new OreCommessaDto(righe.Sum(r => r.Minuti), perFase, persone,
                [.. righe.Select(r => new OreRigaCommessaDto(r.Id, r.Data, nomi.GetValueOrDefault(r.DipendenteId, ""),
                    r.FaseId is { } f ? descrizioni.GetValueOrDefault(f) : null, r.Minuti, r.Note))]));
        });
    }
}
