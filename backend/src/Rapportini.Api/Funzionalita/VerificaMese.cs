using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rapportini.Domain.Calcolo;
using Rapportini.Domain.Calendario;
using Rapportini.Domain.Entita;
using Rapportini.Infrastructure.Calcolo;
using Rapportini.Infrastructure.Persistenza;

namespace Rapportini.Api.Funzionalita;

public enum TipoAnomalia
{
    GiornoSenzaOre,
    DistanzaMancante,
    TrasfertaDoppia,
    GiornataLunga,
    ClienteDaVerificare,
    PrezziNonAggiornati,
    PropostaInAttesa,
}

/// <summary>
/// Problema da controllare prima di chiudere il mese. <see cref="Chiave"/> è stabile (stessi dati → stessa chiave) e
/// serve a ignorarla; <see cref="Bloccante"/> impedisce la chiusura e non si può ignorare.
/// </summary>
public record AnomaliaDto(string Chiave, TipoAnomalia Tipo, string Descrizione, bool Bloccante, DateOnly? Data,
    int? DipendenteId, int? ClienteId, List<int> InterventiIds);

public record VariazioneRicalcoloDto(int InterventoId, DateOnly Data, string Dipendente, string Cliente, decimal Prima, decimal Dopo);
public record RicalcoloMeseDto(decimal TotaleAttuale, decimal TotaleNuovo, List<VariazioneRicalcoloDto> Variazioni);

/// <summary>Anomalie del mese (una query per tipo, poi confronto in memoria) e ricalcolo con il listino attuale.</summary>
public sealed class VerificaMeseService(RapportiniDbContext db, ListinoProvider listino, CalcolatoreImporti calcolatore,
    TimeProvider clock)
{
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
    private static string Giorno(DateOnly d) => d.ToString("ddd dd/MM", It);
    private static string Euro(decimal v) => v.ToString("#,##0.00", It) + " €";

    /// <summary>Anomalie non ignorate, ordinate per tipo e data.</summary>
    public async Task<List<AnomaliaDto>> AnomalieAsync(int anno, int mese, IReadOnlyCollection<string> ignorate, CancellationToken ct)
    {
        var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
        var interventi = await db.Interventi.AsNoTracking().Where(i => i.Data >= dal && i.Data <= al)
            .OrderBy(i => i.Data).ThenBy(i => i.Id)
            .Select(i => new
            {
                i.Id, i.Data, i.DipendenteId, Dipendente = i.Dipendente!.Nome + " " + i.Dipendente.Cognome,
                i.ClienteId, Cliente = i.Cliente!.Nome, ClienteDaVerificare = i.Cliente.DaVerificare,
                i.IndirizzoClienteId, Etichetta = i.IndirizzoCliente!.Etichetta, Via = i.IndirizzoCliente.Via,
                i.MezzoId, Mezzo = i.Mezzo != null ? i.Mezzo.Nome : null, i.MinutiTotali, i.DistanzaMancante,
            })
            .ToListAsync(ct);
        string Luogo(string cliente, string? etichetta, string via) => $"{cliente} ({etichetta ?? via})";

        var anomalie = new List<AnomaliaDto>();

        // GiornoSenzaOre: giorni lavorativi fino a ieri senza interventi, per chi registra le ore. Un'assenza a giornata
        // intera copre il giorno; una a ore no (il resto della giornata andava lavorato).
        var ieri = ValidatoreIntervento.OggiIn(clock).AddDays(-1);
        var giorniLavorativi = new List<DateOnly>();
        for (var d = dal; d <= al && d <= ieri; d = d.AddDays(1))
            if (FestivitaItaliane.ELavorativo(d)) giorniLavorativi.Add(d);
        if (giorniLavorativi.Count > 0)
        {
            var dipendenti = await db.Dipendenti.AsNoTracking().Where(x => x.Attivo && x.RegistraOre)
                .OrderBy(x => x.Cognome).ThenBy(x => x.Nome).Select(x => new { x.Id, x.Nome, x.Cognome }).ToListAsync(ct);
            var lavorati = interventi.Select(i => (i.DipendenteId, i.Data)).ToHashSet();
            var assenti = await db.Assenze.AsNoTracking().Where(x => x.GiornataIntera && x.Data >= dal && x.Data <= al)
                .Select(x => new { x.DipendenteId, x.Data }).ToListAsync(ct);
            lavorati.UnionWith(assenti.Select(x => (x.DipendenteId, x.Data)));
            foreach (var d in giorniLavorativi)
                foreach (var p in dipendenti.Where(p => !lavorati.Contains((p.Id, d))))
                    anomalie.Add(new($"GiornoSenzaOre:{p.Id}:{d:yyyy-MM-dd}", TipoAnomalia.GiornoSenzaOre,
                        $"{p.Nome} {p.Cognome}: nessun intervento {Giorno(d)}", false, d, p.Id, null, []));
        }

        foreach (var i in interventi.Where(i => i.DistanzaMancante))
            anomalie.Add(new($"DistanzaMancante:{i.Id}", TipoAnomalia.DistanzaMancante,
                $"Distanza mancante: {Luogo(i.Cliente, i.Etichetta, i.Via)} {Giorno(i.Data)}, {i.Dipendente}", false,
                i.Data, i.DipendenteId, i.ClienteId, [i.Id]));

        foreach (var g in interventi.Where(i => i.MezzoId != null).GroupBy(i => (MezzoId: i.MezzoId!.Value, i.IndirizzoClienteId, i.Data))
                     .Where(g => g.Count() > 1))
        {
            var primo = g.First();
            anomalie.Add(new($"TrasfertaDoppia:{g.Key.MezzoId}:{g.Key.IndirizzoClienteId}:{g.Key.Data:yyyy-MM-dd}",
                TipoAnomalia.TrasfertaDoppia,
                $"Trasferta doppia: {string.Join(" e ", g.Select(i => i.Dipendente))} con {primo.Mezzo} da {Luogo(primo.Cliente, primo.Etichetta, primo.Via)} {Giorno(g.Key.Data)}",
                false, g.Key.Data, null, primo.ClienteId, g.Select(i => i.Id).ToList()));
        }

        foreach (var g in interventi.GroupBy(i => (i.DipendenteId, i.Data))
                     .Where(g => g.Sum(i => i.MinutiTotali) > InterventiEndpoints.MinutiAvviso))
        {
            var minuti = g.Sum(i => i.MinutiTotali);
            anomalie.Add(new($"GiornataLunga:{g.Key.DipendenteId}:{g.Key.Data:yyyy-MM-dd}", TipoAnomalia.GiornataLunga,
                $"{g.First().Dipendente}: {minuti / 60} h {minuti % 60:00} {Giorno(g.Key.Data)}", false, g.Key.Data,
                g.Key.DipendenteId, null, g.Select(i => i.Id).ToList()));
        }

        foreach (var g in interventi.Where(i => i.ClienteDaVerificare).GroupBy(i => i.ClienteId))
            anomalie.Add(new($"ClienteDaVerificare:{g.Key}", TipoAnomalia.ClienteDaVerificare,
                $"Completa i dati del cliente {g.First().Cliente}", true, null, null, g.Key, g.Select(i => i.Id).ToList()));

        // Proposte di squadra mai confermate né ignorate: il collega potrebbe aver lavorato senza registrarlo.
        var proposte = await db.ProposteInterventi.AsNoTracking()
            .Where(p => p.Stato == StatoProposta.InAttesa && p.InterventoOrigine!.Data >= dal && p.InterventoOrigine.Data <= al)
            .OrderBy(p => p.InterventoOrigine!.Data).ThenBy(p => p.Id)
            .Select(p => new
            {
                p.Id, p.InterventoOrigineId, p.InterventoOrigine!.Data, p.DestinatarioId,
                Destinatario = p.Destinatario!.Nome + " " + p.Destinatario.Cognome,
                Mittente = p.InterventoOrigine.Dipendente!.Nome + " " + p.InterventoOrigine.Dipendente.Cognome,
                p.InterventoOrigine.ClienteId, Cliente = p.InterventoOrigine.Cliente!.Nome,
            })
            .ToListAsync(ct);
        foreach (var p in proposte)
            anomalie.Add(new($"PropostaInAttesa:{p.Id}", TipoAnomalia.PropostaInAttesa,
                $"{p.Destinatario}: proposta di {p.Mittente} non confermata, {p.Cliente} {Giorno(p.Data)}", false,
                p.Data, p.DestinatarioId, p.ClienteId, [p.InterventoOrigineId]));

        var (_, ricalcolati) = await RicalcolaAsync(dal, al, traccia: false, ct);
        foreach (var r in ricalcolati.Where(r => r.Cambia))
            anomalie.Add(new($"PrezziNonAggiornati:{r.Intervento.Id}", TipoAnomalia.PrezziNonAggiornati,
                $"Prezzi diversi dal listino attuale: {r.Intervento.Cliente!.Nome} {Giorno(r.Intervento.Data)}, " +
                $"{r.Intervento.Dipendente!.Nome} {r.Intervento.Dipendente.Cognome}: {Euro(r.Intervento.ImportoTotale)} → {Euro(r.Calcolo.ImportoTotale)}",
                false, r.Intervento.Data, r.Intervento.DipendenteId, r.Intervento.ClienteId, [r.Intervento.Id]));

        return anomalie.Where(a => !ignorate.Contains(a.Chiave)).OrderBy(a => a.Tipo).ThenBy(a => a.Data).ToList();
    }

    /// <summary>
    /// Ricalcola gli interventi del mese con prezzi, distanze e impostazioni attuali. Con <paramref name="applica"/> aggiorna
    /// le entità tracciate (il chiamante salva nella sua transazione), altrimenti è solo un'anteprima.
    /// </summary>
    public async Task<RicalcoloMeseDto> RicalcoloAsync(int anno, int mese, bool applica, int modificatoDaId, CancellationToken ct)
    {
        var (dal, al) = PeriodoMensile.Intervallo(anno, mese);
        var (attuale, ricalcolati) = await RicalcolaAsync(dal, al, traccia: applica, ct);
        if (applica)
            foreach (var r in ricalcolati.Where(r => r.Cambia))
            {
                Applica(r.Intervento, r.Calcolo);
                r.Intervento.ModificatoDaId = modificatoDaId;
            }
        return new RicalcoloMeseDto(attuale, ricalcolati.Sum(r => r.Calcolo.ImportoTotale),
            ricalcolati.Where(r => r.Cambia).Select(r => new VariazioneRicalcoloDto(r.Intervento.Id, r.Intervento.Data,
                $"{r.Intervento.Dipendente!.Nome} {r.Intervento.Dipendente.Cognome}", r.Intervento.Cliente!.Nome,
                r.Prima, r.Calcolo.ImportoTotale)).ToList());
    }

    private sealed record Ricalcolato(Intervento Intervento, RisultatoCalcolo Calcolo, decimal Prima, bool Cambia);

    private async Task<(decimal Attuale, List<Ricalcolato> Ricalcolati)> RicalcolaAsync(DateOnly dal, DateOnly al, bool traccia,
        CancellationToken ct)
    {
        var q = db.Interventi.Where(i => i.Data >= dal && i.Data <= al)
            .Include(i => i.Dipendente).Include(i => i.Cliente).Include(i => i.Attivita).Include(i => i.Attrezzature)
            .OrderBy(i => i.Data).ThenBy(i => i.Id).AsSplitQuery();
        var interventi = await (traccia ? q.AsTracking() : q.AsNoTracking()).ToListAsync(ct);
        var dati = interventi.Select(Dati).ToList();
        var l = await listino.CaricaAsync(dati, ct);
        var esito = interventi.Select((i, n) =>
        {
            var c = calcolatore.Calcola(dati[n], l);
            return new Ricalcolato(i, c, i.ImportoTotale, Diverso(i, c));
        }).ToList();
        return (interventi.Sum(i => i.ImportoTotale), esito);
    }

    // Le righe si abbinano al risultato per posizione: attività per Ordine, attrezzature per Id.
    private static List<RigaAttivita> Righe(Intervento i) => i.Attivita.OrderBy(r => r.Ordine).ThenBy(r => r.Id).ToList();
    private static List<UtilizzoAttrezzatura> Utilizzi(Intervento i) => i.Attrezzature.OrderBy(u => u.Id).ToList();

    private static InterventoDaCalcolare Dati(Intervento i) => new(i.DipendenteId, i.ClienteId, i.IndirizzoClienteId, i.MezzoId,
        i.KmManuali, Righe(i).Select(r => new RigaDaCalcolare(r.TipoAttivitaId, r.Minuti)).ToList(),
        Utilizzi(i).Select(u => new UtilizzoDaCalcolare(u.AttrezzaturaId, u.Quantita)).ToList());

    private static bool Diverso(Intervento i, RisultatoCalcolo c)
    {
        var righe = Righe(i);
        var utilizzi = Utilizzi(i);
        return i.ImportoTotale != c.ImportoTotale || i.ImportoManodopera != c.ImportoManodopera
            || i.ImportoAttrezzature != c.ImportoAttrezzature || i.ImportoTrasferta != c.ImportoTrasferta
            || i.KmTrasferta != c.KmTrasferta || i.CostoKmApplicato != c.CostoKmApplicato || i.DistanzaMancante != c.DistanzaMancante
            || righe.Where((r, n) => r.TariffaApplicata != c.Attivita[n].TariffaApplicata || r.Importo != c.Attivita[n].Importo).Any()
            || utilizzi.Where((u, n) => u.CostoApplicato != c.Attrezzature[n].CostoApplicato
                || u.TipoCostoApplicato != c.Attrezzature[n].TipoCosto || u.Importo != c.Attrezzature[n].Importo).Any();
    }

    private static void Applica(Intervento i, RisultatoCalcolo c)
    {
        i.MinutiTotali = c.MinutiTotali;
        i.KmTrasferta = c.KmTrasferta;
        i.CostoKmApplicato = c.CostoKmApplicato;
        i.DistanzaMancante = c.DistanzaMancante;
        i.ImportoManodopera = c.ImportoManodopera;
        i.ImportoAttrezzature = c.ImportoAttrezzature;
        i.ImportoTrasferta = c.ImportoTrasferta;
        i.ImportoTotale = c.ImportoTotale;
        var righe = Righe(i);
        for (var n = 0; n < righe.Count; n++)
        {
            righe[n].TariffaApplicata = c.Attivita[n].TariffaApplicata;
            righe[n].Importo = c.Attivita[n].Importo;
        }
        var utilizzi = Utilizzi(i);
        for (var n = 0; n < utilizzi.Count; n++)
        {
            utilizzi[n].TipoCostoApplicato = c.Attrezzature[n].TipoCosto;
            utilizzi[n].CostoApplicato = c.Attrezzature[n].CostoApplicato;
            utilizzi[n].Importo = c.Attrezzature[n].Importo;
        }
    }
}
