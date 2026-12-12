using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rapportini.Domain.Calcolo;
using Rapportini.Domain.Contesto;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Calcolo;
using Rapportini.Infrastructure.Contesto;
using Rapportini.Infrastructure.Notifiche;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

// --- Contratti ---

public record RigaAttivitaRequest(int TipoAttivitaId, int Minuti, string? Descrizione);
public record UtilizzoRequest(int AttrezzaturaId, decimal Quantita);

/// <summary>
/// Intervento da salvare. <see cref="DipendenteId"/> conta solo nell'area amministrativa: per gli operatori
/// l'intervento è sempre di chi lo registra. Eventuali importi o tariffe inviati dal client non hanno un campo
/// e vengono ignorati: li calcola il server. <see cref="ColleghiIds"/>: colleghi presenti, che ricevono una proposta;
/// null = proposte invariate (in modifica). <see cref="ChiaveClient"/>: chiave generata dal dispositivo per rendere
/// idempotente la creazione (coda offline); considerata solo nella creazione dell'operatore.
/// <see cref="LavoroPianificatoId"/>: lavoro pianificato che l'intervento svolge; considerato solo in creazione.
/// </summary>
public record InterventoRequest(int? DipendenteId, DateOnly Data, int ClienteId, int IndirizzoClienteId, int? MezzoId,
    decimal? KmManuali, string? Note, List<RigaAttivitaRequest>? Attivita, List<UtilizzoRequest>? Attrezzature,
    List<int>? ColleghiIds = null, Guid? ChiaveClient = null, int? LavoroPianificatoId = null);

// Vista operatore: nessuna tariffa, costo, km addebitato né importo.
public record RigaAttivitaDto(int TipoAttivitaId, string Nome, int Minuti, string? Descrizione);
public record UtilizzoDto(int AttrezzaturaId, string Nome, string UnitaMisura, decimal Quantita);
public record InterventoDto(int Id, DateOnly Data, int ClienteId, string ClienteNome, int IndirizzoClienteId,
    string Indirizzo, string? IndirizzoEtichetta, int? MezzoId, string? MezzoNome, decimal? KmManuali, string? Note,
    int MinutiTotali, List<RigaAttivitaDto> Attivita, List<UtilizzoDto> Attrezzature, List<string> Avvisi,
    List<int> ColleghiIds);

/// <summary>Suggerimenti personali per il modulo: indirizzi recenti, attività e attrezzature più usate, ultimo mezzo.</summary>
public record IndirizzoRecenteDto(int ClienteId, int IndirizzoClienteId, DateOnly Data);
public record SuggerimentiDto(List<IndirizzoRecenteDto> IndirizziRecenti, List<int> AttivitaFrequenti,
    List<int> AttrezzatureFrequenti, int? UltimoMezzoId);

public record CopiaGiornataRequest(DateOnly DaData, DateOnly AData);
public record CopiaGiornataDto(int Creati);

public record GiornoRiepilogoDto(DateOnly Data, int Minuti, List<string> Clienti);
public record RiepilogoMeseDto(List<GiornoRiepilogoDto> Giorni, int MinutiTotali);

// Vista amministrativa: con prezzi applicati e importi.
public record RigaAttivitaAdminDto(int TipoAttivitaId, string Nome, int Minuti, string? Descrizione,
    decimal TariffaApplicata, decimal Importo);
public record UtilizzoAdminDto(int AttrezzaturaId, string Nome, string UnitaMisura, decimal Quantita,
    TipoCosto TipoCostoApplicato, decimal CostoApplicato, decimal Importo);
public record InterventoAdminDto(int Id, DateOnly Data, int DipendenteId, string DipendenteNome, int ClienteId,
    string ClienteNome, int IndirizzoClienteId, string Indirizzo, string? IndirizzoEtichetta, int? MezzoId,
    string? MezzoNome, decimal? KmManuali, string? Note, int MinutiTotali, decimal? KmTrasferta, decimal? CostoKmApplicato,
    bool DistanzaMancante, decimal ImportoManodopera, decimal ImportoAttrezzature, decimal ImportoTrasferta,
    decimal ImportoTotale, int CreatoDaId, int ModificatoDaId, DateTimeOffset ModificatoIl,
    List<RigaAttivitaAdminDto> Attivita, List<UtilizzoAdminDto> Attrezzature, List<string> Avvisi);

public record TotaliInterventiDto(int Interventi, int Minuti, decimal Manodopera, decimal Attrezzature, decimal Trasferta,
    decimal Totale, int Anomalie);
public record PaginaInterventiDto(List<InterventoAdminDto> Elementi, int Pagina, int PerPagina, TotaliInterventiDto Totali);

// --- Validazione ---

/// <summary>Regole sulla forma della richiesta; quelle che leggono i dati sono in <see cref="ValidatoreIntervento"/>.</summary>
public sealed class InterventoValidator : AbstractValidator<InterventoRequest>
{
    public InterventoValidator()
    {
        RuleFor(x => x.Data).NotEqual(default(DateOnly)).WithMessage("Indica la data");
        RuleFor(x => x.Attivita).Must(a => a is { Count: > 0 }).WithMessage("Indica almeno un'attività");
        RuleForEach(x => x.Attivita).ChildRules(r =>
        {
            r.RuleFor(x => x.Minuti).GreaterThan(0).WithMessage("La durata deve essere maggiore di zero");
            r.RuleFor(x => x.Descrizione).MaximumLength(200);
        });
        RuleForEach(x => x.Attrezzature).ChildRules(r =>
        {
            r.RuleFor(x => x.Quantita).GreaterThan(0m).WithMessage("La quantità deve essere maggiore di zero")
                .PrecisionScale(10, 2, true).WithMessage("Al massimo 2 decimali");
        });
        RuleFor(x => x.KmManuali).Importo(8, 1);
        RuleFor(x => x.Note).MaximumLength(1000);
        RuleFor(x => x.ColleghiIds).Must(c => c is null || c.Count <= 20).WithMessage("Troppi colleghi");
    }
}

public sealed class CopiaGiornataValidator : AbstractValidator<CopiaGiornataRequest>
{
    public CopiaGiornataValidator()
    {
        RuleFor(x => x.DaData).NotEqual(default(DateOnly)).WithMessage("Indica la giornata da copiare");
        RuleFor(x => x.AData).NotEqual(default(DateOnly)).WithMessage("Indica la data di destinazione")
            .NotEqual(x => x.DaData).WithMessage("Scegli una data diversa da quella da copiare");
    }
}

/// <summary>
/// Controlli che leggono i dati dell'azienda corrente (query filtrate: un Id di un'altra azienda risulta "non trovato"):
/// riferimenti esistenti e attivi, indirizzo del cliente, passo delle durate, data non futura, limite di 16 ore al giorno.
/// Un riferimento disattivato è accettato solo se l'intervento modificato lo usava già.
/// </summary>
public sealed class ValidatoreIntervento(RapportiniDbContext db, IAziendaCorrente azienda, TimeProvider clock)
{
    private static readonly TimeZoneInfo FusoItalia = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");

    public DateOnly Oggi => OggiIn(clock);

    /// <summary>La data di oggi in Italia.</summary>
    public static DateOnly OggiIn(TimeProvider clock)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), FusoItalia).DateTime);

    public async Task<IResult?> VerificaAsync(InterventoRequest req, int dipendenteId, Intervento? esistente, CancellationToken ct)
    {
        var errori = new Dictionary<string, List<string>>();
        void Errore(string campo, string msg)
        {
            if (!errori.TryGetValue(campo, out var l)) errori[campo] = l = [];
            l.Add(msg);
        }

        var attivita = req.Attivita ?? [];
        var attrezzature = req.Attrezzature ?? [];

        var d = await db.Dipendenti.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dipendenteId, ct);
        if (d is null) Errore("dipendenteId", "Dipendente non trovato");
        else if (!d.RegistraOre && esistente?.DipendenteId != d.Id) Errore("dipendenteId", "Il dipendente non registra ore");
        else if (!d.Attivo && esistente?.DipendenteId != d.Id) Errore("dipendenteId", "Dipendente disattivato");

        if (req.Data > Oggi) Errore("data", "Non puoi registrare lavori futuri");

        var passo = await db.Aziende.Where(a => a.Id == azienda.Id).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct);
        for (var n = 0; n < attivita.Count; n++)
            if (attivita[n].Minuti > 0 && attivita[n].Minuti % passo != 0)
                Errore($"attivita[{n}].minuti", $"La durata deve essere un multiplo di {passo} minuti");

        var cliente = await db.Clienti.AsNoTracking().FirstOrDefaultAsync(c => c.Id == req.ClienteId, ct);
        if (cliente is null) Errore("clienteId", "Cliente non trovato");
        else if (!cliente.Attivo && esistente?.ClienteId != cliente.Id) Errore("clienteId", "Cliente disattivato");

        var ind = await db.IndirizziClienti.AsNoTracking().FirstOrDefaultAsync(i => i.Id == req.IndirizzoClienteId, ct);
        if (ind is null) Errore("indirizzoClienteId", "Indirizzo non trovato");
        else if (ind.ClienteId != req.ClienteId) Errore("indirizzoClienteId", "L'indirizzo non appartiene al cliente");
        else if (!ind.Attivo && esistente?.IndirizzoClienteId != ind.Id) Errore("indirizzoClienteId", "Indirizzo disattivato");

        if (req.MezzoId is { } mezzoId)
        {
            var m = await db.Mezzi.AsNoTracking().FirstOrDefaultAsync(x => x.Id == mezzoId, ct);
            if (m is null) Errore("mezzoId", "Mezzo non trovato");
            else if (!m.Attivo && esistente?.MezzoId != m.Id) Errore("mezzoId", "Mezzo disattivato");
        }

        var idsAttivita = attivita.Select(a => a.TipoAttivitaId).Distinct().ToList();
        var tipi = await db.TipiAttivita.AsNoTracking().Where(x => idsAttivita.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        for (var n = 0; n < attivita.Count; n++)
        {
            var id = attivita[n].TipoAttivitaId;
            if (!tipi.TryGetValue(id, out var t)) Errore($"attivita[{n}].tipoAttivitaId", "Attività non trovata");
            else if (!t.Attivo && esistente?.Attivita.Any(r => r.TipoAttivitaId == id) != true)
                Errore($"attivita[{n}].tipoAttivitaId", "Attività disattivata");
        }

        var idsAttrezzature = attrezzature.Select(a => a.AttrezzaturaId).Distinct().ToList();
        var attr = await db.Attrezzature.AsNoTracking().Where(x => idsAttrezzature.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        for (var n = 0; n < attrezzature.Count; n++)
        {
            var id = attrezzature[n].AttrezzaturaId;
            if (!attr.TryGetValue(id, out var a)) Errore($"attrezzature[{n}].attrezzaturaId", "Attrezzatura non trovata");
            else if (!a.Attivo && esistente?.Attrezzature.Any(u => u.AttrezzaturaId == id) != true)
                Errore($"attrezzature[{n}].attrezzaturaId", "Attrezzatura disattivata");
        }

        // Colleghi presenti: si controllano solo quelli nuovi (chi ha già una proposta resta anche se poi disattivato).
        if (req.ColleghiIds is { Count: > 0 } colleghi)
        {
            var origineId = esistente?.Id ?? 0;
            var gia = await db.ProposteInterventi.Where(p => p.InterventoOrigineId == origineId).Select(p => p.DestinatarioId)
                .ToListAsync(ct);
            var nuovi = colleghi.Distinct().Except(gia).ToList();
            var trovati = await db.Dipendenti.AsNoTracking().Where(x => nuovi.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
            foreach (var id in nuovi)
            {
                if (id == dipendenteId) Errore("colleghiIds", "Non indicare te stesso tra i colleghi");
                else if (!trovati.TryGetValue(id, out var c)) Errore("colleghiIds", "Collega non trovato");
                else if (!c.Attivo) Errore("colleghiIds", $"{c.Nome} {c.Cognome} è disattivato");
                else if (!c.RegistraOre) Errore("colleghiIds", $"{c.Nome} {c.Cognome} non registra ore");
            }
        }

        if (d is not null)
        {
            var esistenteId = esistente?.Id ?? 0;
            var altri = await db.Interventi.Where(i => i.DipendenteId == dipendenteId && i.Data == req.Data && i.Id != esistenteId)
                .SumAsync(i => i.MinutiTotali, ct);
            if (altri + attivita.Sum(a => Math.Max(a.Minuti, 0)) > InterventiEndpoints.MinutiMassimiGiorno)
                Errore("attivita", "Più di 16 ore nella stessa giornata: controlla le durate");
        }

        return errori.Count == 0
            ? null
            : Results.ValidationProblem(errori.ToDictionary(e => e.Key, e => e.Value.ToArray()));
    }
}

// --- Endpoint ---

public static class InterventiEndpoints
{
    public const string AvvisoOltre10Ore = "oltre-10-ore";
    /// <summary>Il dipendente ha un'assenza a giornata intera nella data dell'intervento: si salva, ma lo si avvisa.</summary>
    public const string AvvisoAssenza = "assenza-giornata-intera";
    public const int MinutiMassimiGiorno = 16 * 60;
    public const int MinutiAvviso = 10 * 60;
    public const int GiorniMassimiElenco = 62;
    public const int PerPaginaPredefinito = 50;
    public const int PerPaginaMassimo = 200;
    public const int NumeroSuggerimenti = 6;
    public const int GiorniFrequenti = 60;
    public const string ChiaveGiaUsata = "Chiave dell'intervento già usata";
    public const string LavoroNonAssegnato = "Lavoro non assegnato a questo dipendente";
    public const string LavoroGiaRegistrato = "Lavoro già registrato";
    public const string LavoroAltroCliente = "Il cliente è diverso da quello del lavoro pianificato";

    /// <summary>/aziende/{aziendaId}/interventi: i propri interventi, senza importi.</summary>
    public static void MapInterventiOperatore(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (DateOnly? dal, DateOnly? al, RapportiniDbContext db, ContestoRichiesta ctx,
            ValidatoreIntervento validatore, CancellationToken ct) =>
        {
            var da = dal ?? al ?? validatore.Oggi;
            var a = al ?? da;
            if (a < da) return Esiti.Campo("al", "La data finale precede quella iniziale");
            if (a.DayNumber - da.DayNumber >= GiorniMassimiElenco)
                return Esiti.Campo("al", $"Al massimo {GiorniMassimiElenco} giorni alla volta");

            var elenco = await ConDettagli(db).Where(i => i.DipendenteId == ctx.DipendenteId && i.Data >= da && i.Data <= a)
                .OrderBy(i => i.Data).ThenBy(i => i.Id).ToListAsync(ct);
            // L'elenco contiene giornate intere: il totale del giorno si calcola qui.
            var perGiorno = elenco.GroupBy(i => i.Data).ToDictionary(x => x.Key, x => x.Sum(i => i.MinutiTotali));
            var assente = (await GiornateAssenzaAsync(db, da, a, ctx.DipendenteId, ct)).Select(x => x.Data).ToHashSet();
            return Results.Ok(elenco.Select(i => Dto(i, Avvisi(perGiorno[i.Data], assente.Contains(i.Data)))).ToList());
        });

        g.MapGet("/riepilogo-mese", async (int anno, int mese, RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            if (mese is < 1 or > 12 || anno is < 2000 or > 2100) return Esiti.Campo("mese", "Mese non valido");
            var da = new DateOnly(anno, mese, 1);
            var a = da.AddMonths(1).AddDays(-1);
            var righe = await db.Interventi.AsNoTracking()
                .Where(i => i.DipendenteId == ctx.DipendenteId && i.Data >= da && i.Data <= a)
                .OrderBy(i => i.Data).ThenBy(i => i.Id)
                .Select(i => new { i.Data, i.MinutiTotali, Cliente = i.Cliente!.Nome })
                .ToListAsync(ct);
            var giorni = righe.GroupBy(r => r.Data)
                .Select(x => new GiornoRiepilogoDto(x.Key, x.Sum(r => r.MinutiTotali), x.Select(r => r.Cliente).Distinct().ToList()))
                .ToList();
            return Results.Ok(new RiepilogoMeseDto(giorni, giorni.Sum(x => x.Minuti)));
        });

        g.MapGet("/suggerimenti", async (RapportiniDbContext db, ContestoRichiesta ctx, ValidatoreIntervento validatore,
            CancellationToken ct) => Results.Ok(await SuggerimentiAsync(db, ctx.DipendenteId, validatore.Oggi, ct)));

        // L'intervento più recente del dipendente in quell'indirizzo, per "Come l'ultima volta"; 204 se non c'è.
        g.MapGet("/ultima-visita", async (int indirizzoClienteId, RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var id = await db.Interventi.Where(i => i.DipendenteId == ctx.DipendenteId && i.IndirizzoClienteId == indirizzoClienteId)
                .OrderByDescending(i => i.Data).ThenByDescending(i => i.Id).Select(i => (int?)i.Id).FirstOrDefaultAsync(ct);
            if (id is null) return Results.NoContent();
            return Results.Ok(Dto(await ConDettagli(db).FirstAsync(x => x.Id == id, ct), []));
        });

        // Copia tutti i propri interventi di una giornata su un'altra: tutto o niente.
        g.MapPost("/copia-giornata", async (CopiaGiornataRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            if (await s.Periodo.MotivoBloccoAsync(req.AData, s.Ctx.Ruolo, ct) is { } blocco) return Esiti.Conflitto(blocco);
            if (req.AData > s.Validatore.Oggi) return Esiti.Campo("aData", "Non puoi registrare lavori futuri");
            var origine = await s.Db.Interventi.AsNoTracking().Include(i => i.Attivita).Include(i => i.Attrezzature)
                .Where(i => i.DipendenteId == s.Ctx.DipendenteId && i.Data == req.DaData)
                .OrderBy(i => i.Id).AsSplitQuery().ToListAsync(ct);
            if (origine.Count == 0) return Esiti.Campo("daData", "Nessun intervento da copiare in questa giornata");

            await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
            foreach (var o in origine)
            {
                // Note e proposte ai colleghi non si copiano; importi ricalcolati con il listino in vigore.
                var copia = new InterventoRequest(null, req.AData, o.ClienteId, o.IndirizzoClienteId, o.MezzoId, o.KmManuali, null,
                    o.Attivita.OrderBy(r => r.Ordine).Select(r => new RigaAttivitaRequest(r.TipoAttivitaId, r.Minuti, r.Descrizione)).ToList(),
                    o.Attrezzature.OrderBy(u => u.Id).Select(u => new UtilizzoRequest(u.AttrezzaturaId, u.Quantita)).ToList());
                var (esito, salvato) = await SalvaAsync(null, copia, s.Ctx.DipendenteId, s, ct);
                if (salvato is null)
                {
                    await tx.RollbackAsync(ct);
                    return esito!;
                }
            }
            await tx.CommitAsync(ct);
            return Results.Created((string?)null, new CopiaGiornataDto(origine.Count));
        }).Valida<CopiaGiornataRequest>();

        g.MapGet("/{id:int}", async (int id, RapportiniDbContext db, ContestoRichiesta ctx, CancellationToken ct) =>
        {
            var i = await ConDettagli(db).FirstOrDefaultAsync(x => x.Id == id && x.DipendenteId == ctx.DipendenteId, ct);
            return i is null ? Results.NotFound() : Results.Ok(Dto(i, await AvvisiAsync(db, i, ct)));
        });

        // Il DipendenteId è sempre quello di chi registra, qualunque valore invii il client.
        // Con chiaveClient la creazione è idempotente: un invio ripetuto restituisce 200 con l'intervento già salvato.
        g.MapPost("/", async (InterventoRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            // Prima di validare: un reinvio deve riuscire anche se nel frattempo, ad esempio, il mese è andato in verifica.
            if (req.ChiaveClient is { } chiave && await GiaInviatoAsync(chiave, s, ct) is { } gia) return gia;
            try
            {
                var (esito, i) = await SalvaAsync(null, req, s.Ctx.DipendenteId, s, ct, req.ChiaveClient);
                return i is null ? esito! : Results.Created((string?)null, Dto(i, await AvvisiAsync(s.Db, i, ct)));
            }
            catch (DbUpdateException e) when (req.ChiaveClient is not null && e.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: RapportiniDbContext.IndiceChiaveClient })
            {
                // Due invii concorrenti con la stessa chiave: vince il primo, si rilegge quello.
                s.Db.ChangeTracker.Clear();
                return await GiaInviatoAsync(req.ChiaveClient.Value, s, ct) ?? Esiti.Conflitto(ChiaveGiaUsata);
            }
        }).Valida<InterventoRequest>();

        g.MapPut("/{id:int}", async (int id, InterventoRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            var esistente = await PerModificaAsync(s.Db, id, s.Ctx.DipendenteId, ct);
            if (esistente is null) return Results.NotFound();
            var (esito, i) = await SalvaAsync(esistente, req, s.Ctx.DipendenteId, s, ct);
            return i is null ? esito! : Results.Ok(Dto(i, await AvvisiAsync(s.Db, i, ct)));
        }).Valida<InterventoRequest>();

        g.MapDelete("/{id:int}", (int id, [AsParameters] Servizi s, CancellationToken ct) => EliminaAsync(id, s.Ctx.DipendenteId, s, ct));
    }

    /// <summary>/aziende/{aziendaId}/admin/interventi: tutti gli interventi dell'azienda, con gli importi.</summary>
    public static void MapInterventiAdmin(this RouteGroupBuilder g)
    {
        g.MapGet("/", async (int anno, int mese, int? dipendenteId, int? clienteId, bool? anomalie, int? pagina, int? perPagina,
            RapportiniDbContext db, CancellationToken ct) =>
        {
            if (mese is < 1 or > 12 || anno is < 2000 or > 2100) return Esiti.Campo("mese", "Mese non valido");
            var da = new DateOnly(anno, mese, 1);
            var a = da.AddMonths(1).AddDays(-1);
            var q = db.Interventi.AsNoTracking().Where(i => i.Data >= da && i.Data <= a);
            if (dipendenteId is { } dip) q = q.Where(i => i.DipendenteId == dip);
            if (clienteId is { } cli) q = q.Where(i => i.ClienteId == cli);
            if (anomalie == true) q = q.Where(i => i.DistanzaMancante);

            var totali = await q.GroupBy(_ => 1).Select(x => new TotaliInterventiDto(x.Count(), x.Sum(i => i.MinutiTotali),
                    x.Sum(i => i.ImportoManodopera), x.Sum(i => i.ImportoAttrezzature), x.Sum(i => i.ImportoTrasferta),
                    x.Sum(i => i.ImportoTotale), x.Count(i => i.DistanzaMancante)))
                .FirstOrDefaultAsync(ct) ?? new TotaliInterventiDto(0, 0, 0, 0, 0, 0, 0);

            var n = Math.Clamp(perPagina ?? PerPaginaPredefinito, 1, PerPaginaMassimo);
            var p = Math.Max(pagina ?? 1, 1);
            var ids = await q.OrderBy(i => i.Data).ThenBy(i => i.Id).Skip((p - 1) * n).Take(n).Select(i => i.Id).ToListAsync(ct);
            var elenco = await ConDettagli(db).Where(i => ids.Contains(i.Id)).OrderBy(i => i.Data).ThenBy(i => i.Id).ToListAsync(ct);

            // Totale giornaliero per dipendente (tutti i suoi interventi del giorno, non solo quelli filtrati).
            var giornate = await db.Interventi.AsNoTracking().Where(i => i.Data >= da && i.Data <= a)
                .GroupBy(i => new { i.DipendenteId, i.Data })
                .Select(x => new { x.Key.DipendenteId, x.Key.Data, Minuti = x.Sum(i => i.MinutiTotali) })
                .ToDictionaryAsync(x => (x.DipendenteId, x.Data), x => x.Minuti, ct);
            var assenze = await GiornateAssenzaAsync(db, da, a, null, ct);

            return Results.Ok(new PaginaInterventiDto(
                elenco.Select(i => DtoAdmin(i, Avvisi(giornate.GetValueOrDefault((i.DipendenteId, i.Data)),
                    assenze.Contains((i.DipendenteId, i.Data))))).ToList(),
                p, n, totali));
        });

        // Giornata di un dipendente: interventi di quella data, con importi e avvisi come nell'elenco personale.
        g.MapGet("/giornata", async (int? dipendenteId, DateOnly? data, RapportiniDbContext db, CancellationToken ct) =>
        {
            if (dipendenteId is not { } dip) return Esiti.Campo("dipendenteId", "Indica il dipendente");
            if (data is not { } giorno) return Esiti.Campo("data", "Indica la data");
            if (!await db.Dipendenti.AnyAsync(d => d.Id == dip, ct)) return Esiti.Campo("dipendenteId", "Dipendente non trovato");

            var elenco = await ConDettagli(db).Where(i => i.DipendenteId == dip && i.Data == giorno).OrderBy(i => i.Id).ToListAsync(ct);
            var assente = (await GiornateAssenzaAsync(db, giorno, giorno, dip, ct)).Count > 0;
            var minuti = elenco.Sum(i => i.MinutiTotali);
            return Results.Ok(elenco.Select(i => DtoAdmin(i, Avvisi(minuti, assente))).ToList());
        });

        g.MapGet("/{id:int}", async (int id, RapportiniDbContext db, CancellationToken ct) =>
        {
            var i = await ConDettagli(db).FirstOrDefaultAsync(x => x.Id == id, ct);
            return i is null ? Results.NotFound() : Results.Ok(DtoAdmin(i, await AvvisiAsync(db, i, ct)));
        });

        g.MapPost("/", async (InterventoRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            if (req.DipendenteId is not { } dipendenteId) return Esiti.Campo("dipendenteId", "Indica il dipendente");
            var (esito, i) = await SalvaAsync(null, req, dipendenteId, s, ct);
            return i is null ? esito! : Results.Created((string?)null, DtoAdmin(i, await AvvisiAsync(s.Db, i, ct)));
        }).Valida<InterventoRequest>();

        g.MapPut("/{id:int}", async (int id, InterventoRequest req, [AsParameters] Servizi s, CancellationToken ct) =>
        {
            var esistente = await PerModificaAsync(s.Db, id, null, ct);
            if (esistente is null) return Results.NotFound();
            var (esito, i) = await SalvaAsync(esistente, req, req.DipendenteId ?? esistente.DipendenteId, s, ct);
            return i is null ? esito! : Results.Ok(DtoAdmin(i, await AvvisiAsync(s.Db, i, ct)));
        }).Valida<InterventoRequest>();

        g.MapDelete("/{id:int}", (int id, [AsParameters] Servizi s, CancellationToken ct) => EliminaAsync(id, null, s, ct));
    }

    /// <summary>Dipendenze del salvataggio, raccolte per non ripeterle in ogni endpoint.</summary>
    public sealed record Servizi(RapportiniDbContext Db, ContestoRichiesta Ctx, ValidatoreIntervento Validatore,
        IStatoPeriodo Periodo, ListinoProvider Listino, CalcolatoreImporti Calcolatore, ServizioNotifiche Notifiche,
        TimeProvider Clock);

    // --- Suggerimenti ---

    /// <summary>
    /// Ultimi indirizzi distinti (attivi) del dipendente, attività e attrezzature (attive) più usate negli ultimi
    /// <see cref="GiorniFrequenti"/> giorni e ultimo mezzo (attivo) usato. Solo nell'azienda corrente (query filtrate).
    /// </summary>
    public static async Task<SuggerimentiDto> SuggerimentiAsync(RapportiniDbContext db, int dipendenteId, DateOnly oggi,
        CancellationToken ct)
    {
        var miei = db.Interventi.AsNoTracking().Where(i => i.DipendenteId == dipendenteId);

        var recenti = await miei.Where(i => i.Cliente!.Attivo && i.IndirizzoCliente!.Attivo)
            .GroupBy(i => new { i.ClienteId, i.IndirizzoClienteId })
            .Select(x => new { x.Key.ClienteId, x.Key.IndirizzoClienteId, Data = x.Max(i => i.Data), Id = x.Max(i => i.Id) })
            .OrderByDescending(x => x.Data).ThenByDescending(x => x.Id).Take(NumeroSuggerimenti)
            .ToListAsync(ct);

        var dal = oggi.AddDays(-GiorniFrequenti);
        var periodo = miei.Where(i => i.Data >= dal && i.Data <= oggi);
        var attivita = await (from r in db.RigheAttivita
                              join i in periodo on r.InterventoId equals i.Id
                              where r.TipoAttivita!.Attivo
                              group r by r.TipoAttivitaId into x
                              orderby x.Count() descending, x.Key
                              select x.Key).Take(NumeroSuggerimenti).ToListAsync(ct);
        var attrezzature = await (from u in db.UtilizziAttrezzature
                                  join i in periodo on u.InterventoId equals i.Id
                                  where u.Attrezzatura!.Attivo
                                  group u by u.AttrezzaturaId into x
                                  orderby x.Count() descending, x.Key
                                  select x.Key).Take(NumeroSuggerimenti).ToListAsync(ct);

        var mezzo = await miei.Where(i => i.MezzoId != null && i.Mezzo!.Attivo)
            .OrderByDescending(i => i.Data).ThenByDescending(i => i.Id).Select(i => i.MezzoId).FirstOrDefaultAsync(ct);

        return new SuggerimentiDto(recenti.Select(x => new IndirizzoRecenteDto(x.ClienteId, x.IndirizzoClienteId, x.Data)).ToList(),
            attivita, attrezzature, mezzo);
    }

    // --- Salvataggio ---

    /// <summary>Valida, calcola gli importi con il listino in vigore e salva. Restituisce l'intervento riletto o l'esito d'errore.</summary>
    internal static async Task<(IResult? Esito, Intervento? Salvato)> SalvaAsync(Intervento? esistente, InterventoRequest req,
        int dipendenteId, Servizi s, CancellationToken ct, Guid? chiaveClient = null)
    {
        // Vale lo stato del mese d'origine e, se la data cambia, anche quello del mese di destinazione.
        if (esistente is not null && await s.Periodo.MotivoBloccoAsync(esistente.Data, s.Ctx.Ruolo, ct) is { } bloccoOrigine)
            return (Esiti.Conflitto(bloccoOrigine), null);
        if (await s.Validatore.VerificaAsync(req, dipendenteId, esistente, ct) is { } errore) return (errore, null);
        if (await s.Periodo.MotivoBloccoAsync(req.Data, s.Ctx.Ruolo, ct) is { } blocco) return (Esiti.Conflitto(blocco), null);

        // Il collegamento al lavoro pianificato nasce solo alla creazione e si scioglie se in modifica l'intervento passa a
        // un altro dipendente o cliente.
        var collega = esistente is null && req.LavoroPianificatoId is not null;
        var scollega = esistente is not null && (esistente.DipendenteId != dipendenteId || esistente.ClienteId != req.ClienteId);
        // Intervento e collegamento insieme (o nella transazione già aperta da chi chiama).
        await using var tx = (collega || scollega) && s.Db.Database.CurrentTransaction is null
            ? await s.Db.Database.BeginTransactionAsync(ct) : null;
        int? assegnazioneId = null;
        if (collega)
        {
            var lavoroId = req.LavoroPianificatoId!.Value;
            await LavoriPianificatiEndpoints.BloccaAsync(s.Db, s.Ctx.AziendaId, lavoroId, condiviso: true, ct);
            var a = await s.Db.LavoriPianificatiDipendenti.AsNoTracking()
                .Where(x => x.LavoroPianificatoId == lavoroId && x.DipendenteId == dipendenteId
                            && x.Lavoro!.Stato == StatoLavoroPianificato.Pianificato)
                .Select(x => new { x.Id, x.InterventoId, x.Lavoro!.ClienteId }).FirstOrDefaultAsync(ct);
            if (a is null) return (Esiti.Campo("lavoroPianificatoId", LavoroNonAssegnato), null);
            if (a.InterventoId is not null)
            {
                // Reinvio arrivato mentre il primo invio era ancora in corso: si risponde con l'intervento già salvato.
                var gia = chiaveClient is { } chiave ? await GiaInviatoAsync(chiave, s, ct) : null;
                return (gia ?? Esiti.Conflitto(LavoroGiaRegistrato), null);
            }
            if (a.ClienteId != req.ClienteId) return (Esiti.Campo("lavoroPianificatoId", LavoroAltroCliente), null);
            assegnazioneId = a.Id;
        }

        var righe = req.Attivita!;
        // La stessa attrezzatura indicata più volte diventa un solo utilizzo con le quantità sommate.
        var utilizzi = (req.Attrezzature ?? []).GroupBy(u => u.AttrezzaturaId)
            .Select(x => new UtilizzoDaCalcolare(x.Key, x.Sum(u => u.Quantita))).ToList();
        var dati = new InterventoDaCalcolare(dipendenteId, req.ClienteId, req.IndirizzoClienteId, req.MezzoId, req.KmManuali,
            righe.Select(r => new RigaDaCalcolare(r.TipoAttivitaId, r.Minuti)).ToList(), utilizzi);
        var calcolo = s.Calcolatore.Calcola(dati, await s.Listino.CaricaAsync([dati], ct));

        var i = esistente ?? new Intervento { CreatoDaId = s.Ctx.DipendenteId, ChiaveClient = chiaveClient };
        i.DipendenteId = dipendenteId;
        i.Data = req.Data;
        i.ClienteId = req.ClienteId;
        i.IndirizzoClienteId = req.IndirizzoClienteId;
        i.MezzoId = req.MezzoId;
        i.KmManuali = req.KmManuali;
        i.Note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        i.MinutiTotali = calcolo.MinutiTotali;
        i.KmTrasferta = calcolo.KmTrasferta;
        i.CostoKmApplicato = calcolo.CostoKmApplicato;
        i.DistanzaMancante = calcolo.DistanzaMancante;
        i.ImportoManodopera = calcolo.ImportoManodopera;
        i.ImportoAttrezzature = calcolo.ImportoAttrezzature;
        i.ImportoTrasferta = calcolo.ImportoTrasferta;
        i.ImportoTotale = calcolo.ImportoTotale;
        i.ModificatoDaId = s.Ctx.DipendenteId;

        // Le righe di attività si sostituiscono; gli utilizzi si aggiornano per attrezzatura (indice unico).
        i.Attivita.Clear();
        for (var n = 0; n < righe.Count; n++)
            i.Attivita.Add(new RigaAttivita
            {
                TipoAttivitaId = righe[n].TipoAttivitaId,
                Minuti = righe[n].Minuti,
                Descrizione = string.IsNullOrWhiteSpace(righe[n].Descrizione) ? null : righe[n].Descrizione!.Trim(),
                TariffaApplicata = calcolo.Attivita[n].TariffaApplicata,
                Importo = calcolo.Attivita[n].Importo,
                Ordine = (short)n,
            });
        i.Attrezzature.RemoveAll(u => utilizzi.All(x => x.AttrezzaturaId != u.AttrezzaturaId));
        for (var n = 0; n < utilizzi.Count; n++)
        {
            var u = i.Attrezzature.FirstOrDefault(x => x.AttrezzaturaId == utilizzi[n].AttrezzaturaId);
            if (u is null) i.Attrezzature.Add(u = new UtilizzoAttrezzatura { AttrezzaturaId = utilizzi[n].AttrezzaturaId });
            u.Quantita = utilizzi[n].Quantita;
            u.TipoCostoApplicato = calcolo.Attrezzature[n].TipoCosto;
            u.CostoApplicato = calcolo.Attrezzature[n].CostoApplicato;
            u.Importo = calcolo.Attrezzature[n].Importo;
        }

        // Colleghi presenti: proposta ai nuovi; ai colleghi tolti si annullano le proposte non ancora confermate.
        var nuoviDestinatari = new List<int>();
        if (req.ColleghiIds is { } colleghiIds)
        {
            var voluti = colleghiIds.ToHashSet();
            var attuali = esistente is null ? [] : await s.Db.ProposteInterventi.Where(p => p.InterventoOrigineId == i.Id).ToListAsync(ct);
            s.Db.ProposteInterventi.RemoveRange(attuali.Where(p => !voluti.Contains(p.DestinatarioId) && p.Stato != StatoProposta.Confermata));
            foreach (var id in voluti.Where(id => attuali.All(p => p.DestinatarioId != id)))
            {
                i.Proposte.Add(new PropostaIntervento { DestinatarioId = id });
                nuoviDestinatari.Add(id);
            }
        }

        if (esistente is null) s.Db.Interventi.Add(i);
        await s.Db.SaveChangesAsync(ct);
        var adesso = s.Clock.GetUtcNow();
        if (assegnazioneId is not null)
        {
            // UPDATE condizionato: di due registrazioni concorrenti dello stesso lavoro ne passa una sola.
            var collegate = await s.Db.LavoriPianificatiDipendenti.Where(x => x.Id == assegnazioneId && x.InterventoId == null)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.InterventoId, i.Id).SetProperty(x => x.ModificatoIl, adesso), ct);
            if (collegate == 0) return (Esiti.Conflitto(LavoroGiaRegistrato), null);
        }
        if (scollega)
            await s.Db.LavoriPianificatiDipendenti.Where(x => x.InterventoId == i.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.InterventoId, (int?)null).SetProperty(x => x.ModificatoIl, adesso), ct);
        if (tx is not null) await tx.CommitAsync(ct);
        var salvato = await ConDettagli(s.Db).FirstAsync(x => x.Id == i.Id, ct);
        // Notifica ai colleghi appena indicati: un invio non riuscito non annulla il salvataggio.
        await NotificheProposte.InviaAsync(s.Db, s.Notifiche, salvato, nuoviDestinatari, ct);
        return (null, salvato);
    }

    /// <summary>
    /// Intervento già creato con questa chiave: 200 se è del dipendente corrente, 409 (senza rivelarlo) se è di un
    /// collega; null se la chiave non è ancora usata nell'azienda corrente.
    /// </summary>
    private static async Task<IResult?> GiaInviatoAsync(Guid chiave, Servizi s, CancellationToken ct)
    {
        var gia = await s.Db.Interventi.AsNoTracking().Where(i => i.ChiaveClient == chiave)
            .Select(i => new { i.Id, i.DipendenteId }).FirstOrDefaultAsync(ct);
        if (gia is null) return null;
        if (gia.DipendenteId != s.Ctx.DipendenteId) return Esiti.Conflitto(ChiaveGiaUsata);
        var i = await ConDettagli(s.Db).FirstAsync(x => x.Id == gia.Id, ct);
        return Results.Ok(Dto(i, await AvvisiAsync(s.Db, i, ct)));
    }

    private static Task<Intervento?> PerModificaAsync(RapportiniDbContext db, int id, int? soloDipendenteId, CancellationToken ct)
        => db.Interventi.Include(i => i.Attivita).Include(i => i.Attrezzature)
            .FirstOrDefaultAsync(i => i.Id == id && (soloDipendenteId == null || i.DipendenteId == soloDipendenteId), ct);

    private static async Task<IResult> EliminaAsync(int id, int? soloDipendenteId, Servizi s, CancellationToken ct)
    {
        var i = await s.Db.Interventi.FirstOrDefaultAsync(x => x.Id == id && (soloDipendenteId == null || x.DipendenteId == soloDipendenteId), ct);
        if (i is null) return Results.NotFound();
        if (await s.Periodo.MotivoBloccoAsync(i.Data, s.Ctx.Ruolo, ct) is { } blocco) return Esiti.Conflitto(blocco);
        s.Db.Interventi.Remove(i);
        await s.Db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    // --- Lettura e mappature ---

    internal static IQueryable<Intervento> ConDettagli(RapportiniDbContext db) => db.Interventi.AsNoTracking()
        .Include(i => i.Dipendente).Include(i => i.Cliente).Include(i => i.IndirizzoCliente).Include(i => i.Mezzo)
        .Include(i => i.Proposte)
        .Include(i => i.Attivita.OrderBy(r => r.Ordine)).ThenInclude(r => r.TipoAttivita)
        .Include(i => i.Attrezzature.OrderBy(u => u.Id)).ThenInclude(u => u.Attrezzatura!.UnitaMisura)
        .AsSplitQuery();

    private static List<string> Avvisi(int minutiGiorno, bool assente)
    {
        var avvisi = new List<string>();
        if (minutiGiorno > MinutiAvviso) avvisi.Add(AvvisoOltre10Ore);
        if (assente) avvisi.Add(AvvisoAssenza);
        return avvisi;
    }

    internal static async Task<List<string>> AvvisiAsync(RapportiniDbContext db, Intervento i, CancellationToken ct)
        => Avvisi(await db.Interventi.Where(x => x.DipendenteId == i.DipendenteId && x.Data == i.Data).SumAsync(x => x.MinutiTotali, ct),
            await db.Assenze.AnyAsync(x => x.DipendenteId == i.DipendenteId && x.Data == i.Data && x.GiornataIntera, ct));

    /// <summary>Giornate (dipendente, data) coperte da un'assenza a giornata intera nell'intervallo.</summary>
    private static async Task<HashSet<(int DipendenteId, DateOnly Data)>> GiornateAssenzaAsync(RapportiniDbContext db, DateOnly da,
        DateOnly a, int? dipendenteId, CancellationToken ct)
    {
        var q = db.Assenze.AsNoTracking().Where(x => x.GiornataIntera && x.Data >= da && x.Data <= a);
        if (dipendenteId is { } dip) q = q.Where(x => x.DipendenteId == dip);
        return (await q.Select(x => new { x.DipendenteId, x.Data }).ToListAsync(ct)).Select(x => (x.DipendenteId, x.Data)).ToHashSet();
    }

    internal static InterventoDto Dto(Intervento i, List<string> avvisi) => new(i.Id, i.Data, i.ClienteId, i.Cliente!.Nome,
        i.IndirizzoClienteId, i.IndirizzoCliente!.IndirizzoCompleto, i.IndirizzoCliente.Etichetta, i.MezzoId, i.Mezzo?.Nome,
        i.KmManuali, i.Note, i.MinutiTotali,
        i.Attivita.Select(r => new RigaAttivitaDto(r.TipoAttivitaId, r.TipoAttivita!.Nome, r.Minuti, r.Descrizione)).ToList(),
        i.Attrezzature.Select(u => new UtilizzoDto(u.AttrezzaturaId, u.Attrezzatura!.Nome, u.Attrezzatura.UnitaMisura!.Sigla, u.Quantita)).ToList(),
        avvisi, i.Proposte.OrderBy(p => p.Id).Select(p => p.DestinatarioId).ToList());

    private static InterventoAdminDto DtoAdmin(Intervento i, List<string> avvisi) => new(i.Id, i.Data, i.DipendenteId,
        $"{i.Dipendente!.Nome} {i.Dipendente.Cognome}", i.ClienteId, i.Cliente!.Nome, i.IndirizzoClienteId,
        i.IndirizzoCliente!.IndirizzoCompleto, i.IndirizzoCliente.Etichetta, i.MezzoId, i.Mezzo?.Nome, i.KmManuali, i.Note,
        i.MinutiTotali, i.KmTrasferta, i.CostoKmApplicato, i.DistanzaMancante, i.ImportoManodopera, i.ImportoAttrezzature,
        i.ImportoTrasferta, i.ImportoTotale, i.CreatoDaId, i.ModificatoDaId, i.ModificatoIl,
        i.Attivita.Select(r => new RigaAttivitaAdminDto(r.TipoAttivitaId, r.TipoAttivita!.Nome, r.Minuti, r.Descrizione,
            r.TariffaApplicata, r.Importo)).ToList(),
        i.Attrezzature.Select(u => new UtilizzoAdminDto(u.AttrezzaturaId, u.Attrezzatura!.Nome, u.Attrezzatura.UnitaMisura!.Sigla,
            u.Quantita, u.TipoCostoApplicato, u.CostoApplicato, u.Importo)).ToList(),
        avvisi);
}
