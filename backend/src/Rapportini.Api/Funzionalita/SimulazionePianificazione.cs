using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Calcolo;
using Rapportini.Domain.Entita;
using Rapportini.Domain.Geo;
using Rapportini.Domain.Pianificazione;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

// --- Contratti: nessun DTO contiene tariffe, costi o importi ---

public record SimulazioneRequest(DateOnly Lunedi, TimeOnly? OraInizio);
public record PropostaSimulazioneDto(int LavoroDaFareId, string Descrizione, int ClienteId, string ClienteNome, string Indirizzo,
    DateOnly Data, TimeOnly OraInizio, int DipendenteId, int Minuti, short Ordine, List<SegnalazioneProposta> Segnalazioni);
public record NonCollocataDto(int LavoroDaFareId, string Descrizione, int MinutiNonCollocati, MotivoNonCollocata Motivo);
/// <param name="Occupazione">Occupazione dei giorni simulati con le proposte già incluse.</param>
public record SimulazioneDto(DateOnly Dal, DateOnly Al, List<PropostaSimulazioneDto> Proposte, List<NonCollocataDto> NonCollocate,
    OccupazioneDto Occupazione);

public record PropostaRequest(int LavoroDaFareId, DateOnly Data, TimeOnly OraInizio, int DipendenteId, int Minuti);
public record ConfermaSimulazioneRequest(List<PropostaRequest>? Proposte);

// --- Validazione ---

public sealed class ConfermaSimulazioneValidator : AbstractValidator<ConfermaSimulazioneRequest>
{
    public const int ProposteMassime = 500;

    public ConfermaSimulazioneValidator()
    {
        RuleFor(x => x.Proposte).Cascade(CascadeMode.Stop)
            .Must(p => p is { Count: > 0 }).WithMessage("Nessuna proposta da confermare")
            .Must(p => p!.Count <= ProposteMassime).WithMessage($"Al massimo {ProposteMassime} proposte alla volta")
            .Must(p => p!.All(x => x is not null)).WithMessage("L'elenco contiene una proposta vuota");
    }
}

// --- Endpoint ---

/// <summary>/aziende/{aziendaId}/admin/lavori-pianificati/simulazione: calcolo e conferma, senza stato sul server.</summary>
public static class SimulazionePianificazioneEndpoints
{
    public const string ListaCambiata = "La lista lavori è cambiata: rilancia la simulazione";
    private static readonly TimeOnly OraInizioPredefinita = new(8, 0);

    public static void MapSimulazionePianificazione(this RouteGroupBuilder g)
    {
        g.MapPost("/simulazione", SimulaAsync);
        g.MapPost("/simulazione/conferma", ConfermaAsync).Valida<ConfermaSimulazioneRequest>();
    }

    private static async Task<IResult> SimulaAsync(SimulazioneRequest req,
        [AsParameters] LavoriPianificatiEndpoints.Servizi s, CancellationToken ct)
    {
        if (req.Lunedi.DayOfWeek != DayOfWeek.Monday) return Esiti.Campo("lunedi", "Indica il lunedì della settimana");
        var oggi = await LavoriPianificatiEndpoints.OggiAsync(s.Db, s.Ctx.AziendaId, s.Clock, ct);
        var dal = req.Lunedi > oggi ? req.Lunedi : oggi;
        var al = req.Lunedi.AddDays(4);
        if (dal > al) return Esiti.Campo("lunedi", "La settimana è già passata");

        var azienda = await s.Db.Aziende.AsNoTracking().FirstAsync(a => a.Id == s.Ctx.AziendaId, ct);

        var modalita = azienda.ModalitaChiusuraLavori;
        var aperte = await s.Db.LavoriDaFare.AsNoTracking()
            .Include(v => v.Cliente).Include(v => v.IndirizzoCliente).Include(v => v.TipoAttivita)
            .Where(AvanzamentoLavori.Non(AvanzamentoLavori.Chiusa(s.Db, modalita))).OrderBy(v => v.Id).ToListAsync(ct);
        var avanzamenti = await AvanzamentoLavori.CalcolaAsync(s.Db, aperte.Select(v => v.Id).ToList(), ct);
        var conResiduo = aperte
            .Select(v => (Voce: v, Residuo: avanzamenti.GetValueOrDefault(v.Id, AvanzamentoVoce.Nessuno).Residui(v.StimaMinuti)))
            .Where(x => x.Residuo > 0)
            .ToList();
        var voci = conResiduo.Where(x => Attiva(x.Voce))
            .Select(x => new VoceDaPianificare(x.Voce.Id, x.Residuo, x.Voce.NonPrimaDel, x.Voce.EntroIl,
                x.Voce.DipendentePreferitoId,
                Posizione(x.Voce.IndirizzoCliente!.Latitudine, x.Voce.IndirizzoCliente.Longitudine)))
            .ToList();

        // La capienza è quella dell'occupazione: una sola definizione di ore disponibili.
        var occupazione = await OccupazioneLavori.CalcolaAsync(s.Db, dal, al, null, ct);
        var disponibili = (await s.Db.Dipendenti.Where(d => d.Attivo && d.RegistraOre).Select(d => d.Id).ToListAsync(ct))
            .ToHashSet();
        var conOra = await s.Db.LavoriPianificatiDipendenti.AsNoTracking()
            .Where(x => x.Lavoro!.Data >= dal && x.Lavoro.Data <= al && x.Lavoro.Stato == StatoLavoroPianificato.Pianificato
                        && x.Lavoro.OraInizio != null)
            .Select(x => new
            {
                x.DipendenteId,
                x.Lavoro!.Data,
                Inizio = x.Lavoro.OraInizio!.Value,
                Minuti = x.Lavoro.Attivita.Any(r => r.Minuti != null) ? (int?)x.Lavoro.Attivita.Sum(r => r.Minuti ?? 0) : null,
            })
            .ToListAsync(ct);
        var fine = conOra.GroupBy(x => (x.DipendenteId, x.Data)).ToDictionary(g => g.Key,
            g => g.Max(x => Fine(x.Inizio, x.Minuti ?? CalcoloOccupazione.MinutiLavoroConOraSenzaDurata)));

        var giornate = occupazione.Giorni.SelectMany(giorno => giorno.Dipendenti
                .Where(d => disponibili.Contains(d.DipendenteId))
                .Select(d => new GiornataDipendente(d.DipendenteId, giorno.Data,
                    Math.Max(0, d.MinutiCapienza - d.MinutiPianificati),
                    fine.TryGetValue((d.DipendenteId, giorno.Data), out var f) ? f : null)))
            .ToList();

        var risultato = SimulatorePianificazione.Simula(new InputSimulazione(oggi, al, voci, giornate,
            Posizione(azienda.SedeLatitudine, azienda.SedeLongitudine), azienda.ArrotondamentoMinuti,
            req.OraInizio ?? OraInizioPredefinita));

        var perId = aperte.ToDictionary(v => v.Id);
        var proposte = risultato.Proposte.Select(p =>
        {
            var v = perId[p.VoceId];
            return new PropostaSimulazioneDto(v.Id, v.Descrizione, v.ClienteId, v.Cliente!.Nome, v.IndirizzoCliente!.IndirizzoCompleto,
                p.Data, p.OraInizio, p.DipendenteId, p.Minuti, p.Ordine, p.Segnalazioni);
        }).ToList();
        // Come a mano, non si pianifica su anagrafiche disattivate: la voce si segnala invece di sparire.
        var nonCollocate = risultato.NonCollocate
            .Concat(conResiduo.Where(x => !Attiva(x.Voce))
                .Select(x => new NonCollocata(x.Voce.Id, x.Residuo, MotivoNonCollocata.AnagraficaDisattivata)))
            .Select(n => new NonCollocataDto(n.VoceId, perId[n.VoceId].Descrizione, n.Minuti, n.Motivo)).ToList();

        return Results.Ok(new SimulazioneDto(dal, al, proposte, nonCollocate, ConProposte(occupazione, proposte)));
    }

    /// <summary>
    /// Crea un lavoro per proposta, tutto o niente. Le proposte tornano dal client, quindi si rivalidano per intero;
    /// la capienza no: la pianificazione ammette di andare "Oltre", come a mano.
    /// </summary>
    private static async Task<IResult> ConfermaAsync(ConfermaSimulazioneRequest req,
        [AsParameters] LavoriPianificatiEndpoints.Servizi s, CancellationToken ct)
    {
        var proposte = req.Proposte!;
        var oggi = await LavoriPianificatiEndpoints.OggiAsync(s.Db, s.Ctx.AziendaId, s.Clock, ct);
        var passo = await s.Db.Aziende.Where(a => a.Id == s.Ctx.AziendaId).Select(a => (int)a.ArrotondamentoMinuti).FirstAsync(ct);

        await using var tx = await s.Db.Database.BeginTransactionAsync(ct);
        var ids = proposte.Select(p => p.LavoroDaFareId).Distinct().ToArray();
        // Due conferme sulle stesse voci si accodano: la seconda vede il residuo già consumato.
        await ListaLavoriEndpoints.BloccaAsync(s.Db, s.Ctx.AziendaId, ids, ct);
        var voci = await s.Db.LavoriDaFare.AsNoTracking()
            .Include(v => v.Cliente).Include(v => v.IndirizzoCliente).Include(v => v.TipoAttivita).Where(v => ids.Contains(v.Id)).ToDictionaryAsync(v => v.Id, ct);
        var idsDipendenti = proposte.Select(p => p.DipendenteId).Distinct().ToList();
        var disponibili = (await s.Db.Dipendenti.Where(d => idsDipendenti.Contains(d.Id) && d.Attivo && d.RegistraOre)
            .Select(d => d.Id).ToListAsync(ct)).ToHashSet();

        var errori = new Dictionary<string, string[]>();
        for (var n = 0; n < proposte.Count; n++)
        {
            var p = proposte[n];
            void Errore(string campo, string msg) => errori[$"proposte[{n}].{campo}"] = [msg];

            if (!disponibili.Contains(p.DipendenteId)) Errore("dipendenteId", "Dipendente non disponibile");
            if (p.Minuti <= 0 || p.Minuti > LavoroPianificatoValidator.MinutiMassimi || p.Minuti % passo != 0)
                Errore("minuti", $"La durata deve essere un multiplo di {passo} minuti");
            if (p.Data < oggi || p.Data.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                Errore("data", "La data deve essere tra lunedì e venerdì, non passata");
            if (!voci.TryGetValue(p.LavoroDaFareId, out var v)) Errore("lavoroDaFareId", "Voce della lista lavori non trovata");
            // Una voce già scaduta non ha più un termine da rispettare.
            else if (p.Data < v.NonPrimaDel || (p.Data > v.EntroIl && !(v.EntroIl < oggi)))
                Errore("data", "La data è fuori dalle date della voce");
        }
        if (errori.Count > 0) return Results.ValidationProblem(errori);

        var avanzamenti = await AvanzamentoLavori.CalcolaAsync(s.Db, ids, ct);
        var modalita = await AvanzamentoLavori.ModalitaAsync(s.Db, s.Ctx.AziendaId, ct);
        foreach (var perVoce in proposte.GroupBy(p => p.LavoroDaFareId))
        {
            var v = voci[perVoce.Key];
            var avanzamento = avanzamenti.GetValueOrDefault(v.Id, AvanzamentoVoce.Nessuno);
            var residui = avanzamento.Residui(v.StimaMinuti);
            if (v.Chiuso || avanzamento.ChiusaDaOre(v, modalita) || !Attiva(v) || perVoce.Sum(p => (long)p.Minuti) > residui)
                return Esiti.Conflitto(ListaCambiata);
        }

        var lavori = proposte.Select(p =>
        {
            var v = voci[p.LavoroDaFareId];
            return new LavoroPianificato
            {
                AziendaId = s.Ctx.AziendaId,
                Data = p.Data,
                OraInizio = p.OraInizio,
                ClienteId = v.ClienteId,
                IndirizzoClienteId = v.IndirizzoClienteId,
                Note = v.Note,
                LavoroDaFareId = v.Id,
                CreatoDaId = s.Ctx.DipendenteId,
                ModificatoDaId = s.Ctx.DipendenteId,
                Assegnazioni = [new AssegnazioneLavoro { AziendaId = s.Ctx.AziendaId, DipendenteId = p.DipendenteId }],
                Attivita = [new AttivitaPrevista { TipoAttivitaId = v.TipoAttivitaId, Descrizione = v.Descrizione, Minuti = p.Minuti }],
            };
        }).ToList();
        s.Db.LavoriPianificati.AddRange(lavori);
        await s.Db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var idsLavori = lavori.Select(l => l.Id).ToList();
        var creati = LavoriPianificatiEndpoints.Ordinati(await LavoriPianificatiEndpoints.ConDettagli(s.Db).AsNoTracking()
            .Where(l => idsLavori.Contains(l.Id)).ToListAsync(ct));
        var avvisi = creati.SelectMany(l => NotificheLavori.Avvisi(null,
            new IstantaneaLavoro(l.Data, l.OraInizio, l.IndirizzoClienteId, l.Cliente!.Nome,
                l.Assegnazioni.Select(a => a.DipendenteId).ToList(), l.Assegnazioni.Select(a => a.DipendenteId).ToList()),
            oggi)).ToList();
        await NotificheLavori.InviaAsync(s.Db, s.Notifiche, s.Ctx.AziendaId, avvisi, ct);

        return Results.Created((string?)null, await LavoriPianificatiEndpoints.DtoAsync(s.Db, creati, oggi, ct));
    }

    /// <summary>Cliente, indirizzo e tipo di attività della voce (caricati) sono ancora attivi.</summary>
    private static bool Attiva(LavoroDaFare v) => v.Cliente!.Attivo && v.IndirizzoCliente!.Attivo && v.TipoAttivita!.Attivo;

    private static Coordinate? Posizione(decimal? latitudine, decimal? longitudine)
        => latitudine is { } lat && longitudine is { } lon ? new(lat, lon) : null;

    /// <summary>Ora di fine, fermata alle 23:59 per i lavori che scavalcano la mezzanotte.</summary>
    private static TimeOnly Fine(TimeOnly inizio, int minuti)
        => TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(Math.Min(inizio.ToTimeSpan().TotalMinutes + minuti, 24 * 60 - 1)));

    /// <summary>Somma le ore proposte a quelle già pianificate, per dipendente e per squadra.</summary>
    private static OccupazioneDto ConProposte(OccupazioneDto occupazione, List<PropostaSimulazioneDto> proposte)
    {
        var minuti = proposte.GroupBy(p => (p.Data, p.DipendenteId)).ToDictionary(g => g.Key, g => g.Sum(p => p.Minuti));
        return new OccupazioneDto(occupazione.Giorni.Select(g =>
        {
            var dipendenti = g.Dipendenti.Select(d => d with
            {
                MinutiPianificati = d.MinutiPianificati + minuti.GetValueOrDefault((g.Data, d.DipendenteId)),
            }).ToList();
            return g with { Dipendenti = dipendenti, MinutiPianificati = dipendenti.Sum(d => d.MinutiPianificati) };
        }).ToList());
    }
}
