using Rapportini.Domain.Geo;

namespace Rapportini.Domain.Pianificazione;

/// <summary>
/// Proposta di una settimana a partire dalla lista lavori: euristica greedy, deterministica e senza servizi esterni.
/// Le voci si collocano in ordine di urgenza; per ciascuna si preferisce, nell'ordine, il dipendente preferito, la
/// continuità con i giorni già assegnati, la zona, il giorno più vicino.
/// </summary>
public static class SimulatorePianificazione
{
    /// <summary>Una proposta dura almeno così, o quanto il residuo della voce se è minore.</summary>
    public const int BloccoMinimoMinuti = 60;

    /// <summary>
    /// Costo di zona di una giornata ancora vuota: si riempie una giornata già avviata se i suoi indirizzi sono più
    /// vicini di così, altrimenti se ne apre una nuova.
    /// </summary>
    public const double KmGiornataVuota = 10;

    private const double RaggioTerraKm = 6371;

    private sealed class Giornata(GiornataDipendente g)
    {
        public int DipendenteId => g.DipendenteId;
        public DateOnly Data => g.Data;
        public TimeOnly? FineUltimoLavoro => g.FineUltimoLavoro;
        public int Liberi = g.MinutiLiberi;
        public List<(VoceDaPianificare Voce, int Minuti)> Blocchi { get; } = [];

        public Coordinate? Baricentro()
        {
            var punti = Blocchi.Where(b => b.Voce.Posizione is not null).Select(b => b.Voce.Posizione!).ToList();
            return punti.Count == 0 ? null : new(punti.Average(p => p.Latitudine), punti.Average(p => p.Longitudine));
        }
    }

    public static RisultatoSimulazione Simula(InputSimulazione input)
    {
        var giornate = input.Giornate.OrderBy(g => g.Data).ThenBy(g => g.DipendenteId).Select(g => new Giornata(g)).ToList();
        var nonCollocate = new List<NonCollocata>();

        var perUrgenza = input.Voci.Where(v => v.MinutiResidui > 0)
            .OrderBy(v => v.EntroIl ?? DateOnly.MaxValue)
            .ThenBy(v => v.NonPrimaDel ?? DateOnly.MinValue)
            .ThenByDescending(v => v.MinutiResidui)
            .ThenBy(v => v.Id);
        foreach (var voce in perUrgenza)
        {
            if (voce.NonPrimaDel > input.Al)
            {
                nonCollocate.Add(new(voce.Id, voce.MinutiResidui, MotivoNonCollocata.InizioDopoLaSettimana));
                continue;
            }
            var residuo = Colloca(voce, giornate, input);
            if (residuo == 0) continue;
            // Succede se il passo è stato aumentato: quel resto non si può proporre, con qualunque capienza.
            if (residuo < input.Passo)
            {
                nonCollocate.Add(new(voce.Id, residuo, MotivoNonCollocata.ResiduoSottoIlPasso));
                continue;
            }
            // La scadenza conta solo se cade nella settimana (fino a domenica) e non è già passata.
            var entroScadenza = !Scaduta(voce, input.Oggi) && voce.EntroIl <= input.Al.AddDays(2);
            nonCollocate.Add(new(voce.Id, residuo, entroScadenza
                ? MotivoNonCollocata.CapienzaInsufficienteEntroScadenza
                : MotivoNonCollocata.CapienzaInsufficiente));
        }

        return new RisultatoSimulazione(Proposte(giornate, input), nonCollocate);
    }

    private static bool Scaduta(VoceDaPianificare v, DateOnly oggi) => v.EntroIl < oggi;

    /// <summary>Assegna la voce alle giornate migliori finché ha ore e capienza; restituisce i minuti rimasti.</summary>
    private static int Colloca(VoceDaPianificare voce, List<Giornata> giornate, InputSimulazione input)
    {
        var residuo = voce.MinutiResidui;
        var proprie = new List<Giornata>();
        var scaduta = Scaduta(voce, input.Oggi);
        var ammesse = giornate.Where(g => !(g.Data < voce.NonPrimaDel) && (scaduta || !(g.Data > voce.EntroIl))).ToList();

        while (residuo > 0)
        {
            var minimo = PerDifetto(Math.Min(BloccoMinimoMinuti, residuo), input.Passo);
            var scelta = ammesse
                .Where(g => !proprie.Contains(g))
                .Select(g => (Giornata: g, Minuti: PerDifetto(Math.Min(residuo, g.Liberi), input.Passo)))
                .Where(c => c.Minuti > 0 && c.Minuti >= minimo)
                .OrderBy(c => c.Giornata.DipendenteId == voce.DipendentePreferitoId ? 0 : 1)
                .ThenBy(c => Continua(c.Giornata, proprie) ? 0 : 1)
                .ThenBy(c => KmDiZona(voce, c.Giornata))
                .ThenBy(c => c.Giornata.Data)
                .ThenBy(c => c.Giornata.DipendenteId)
                .FirstOrDefault();
            if (scelta.Giornata is null) break;

            scelta.Giornata.Blocchi.Add((voce, scelta.Minuti));
            scelta.Giornata.Liberi -= scelta.Minuti;
            proprie.Add(scelta.Giornata);
            residuo -= scelta.Minuti;
        }
        return residuo;
    }

    private static int PerDifetto(int minuti, int passo) => minuti / passo * passo;

    private static bool Continua(Giornata g, List<Giornata> proprie)
        => proprie.Any(p => p.DipendenteId == g.DipendenteId && Math.Abs(p.Data.DayNumber - g.Data.DayNumber) == 1);

    private static double KmDiZona(VoceDaPianificare voce, Giornata g)
        => voce.Posizione is null || g.Baricentro() is not { } centro ? KmGiornataVuota : Km(voce.Posizione, centro);

    /// <summary>Distanza in linea d'aria (haversine).</summary>
    public static double Km(Coordinate a, Coordinate b)
    {
        static double Radianti(decimal gradi) => (double)gradi * Math.PI / 180;
        var dLat = Radianti(b.Latitudine - a.Latitudine);
        var dLon = Radianti(b.Longitudine - a.Longitudine);
        var h = Math.Pow(Math.Sin(dLat / 2), 2)
                + Math.Cos(Radianti(a.Latitudine)) * Math.Cos(Radianti(b.Latitudine)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 2 * RaggioTerraKm * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    /// <summary>Per ogni giornata ordina i blocchi come un giro dalla sede e assegna le ore di inizio in sequenza.</summary>
    private static List<PropostaSimulata> Proposte(List<Giornata> giornate, InputSimulazione input)
    {
        var proposte = new List<PropostaSimulata>();
        foreach (var g in giornate.Where(g => g.Blocchi.Count > 0))
        {
            var inizio = g.FineUltimoLavoro > input.OraInizio ? g.FineUltimoLavoro.Value : input.OraInizio;
            var minuti = inizio.Hour * 60 + inizio.Minute;
            short ordine = 0;
            foreach (var (voce, durata) in Giro(g.Blocchi, input.Sede))
            {
                var segnalazioni = new List<SegnalazioneProposta>();
                if (Scaduta(voce, input.Oggi)) segnalazioni.Add(SegnalazioneProposta.Scaduta);
                if (voce.DipendentePreferitoId is { } preferito && preferito != g.DipendenteId)
                    segnalazioni.Add(SegnalazioneProposta.NonAlPreferito);
                if (voce.Posizione is null) segnalazioni.Add(SegnalazioneProposta.PosizioneSconosciuta);

                // Un'ora oltre la mezzanotte (capienze enormi) si ferma a fine giornata invece di ripartire da zero.
                var ora = TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(Math.Min(minuti, 24 * 60 - input.Passo)));
                proposte.Add(new PropostaSimulata(voce.Id, g.Data, ora, g.DipendenteId, durata, ordine++, segnalazioni));
                minuti += durata;
            }
        }
        return proposte;
    }

    /// <summary>Vicino più prossimo a partire dalla sede; le voci senza coordinate in coda.</summary>
    private static IEnumerable<(VoceDaPianificare Voce, int Minuti)> Giro(
        List<(VoceDaPianificare Voce, int Minuti)> blocchi, Coordinate? sede)
    {
        var daVisitare = blocchi.Where(b => b.Voce.Posizione is not null).ToList();
        var da = sede;
        while (daVisitare.Count > 0)
        {
            // Senza sede si parte dalla voce più urgente; a parità di distanza decide l'Id.
            var prossimo = da is null
                ? daVisitare[0]
                : daVisitare.OrderBy(b => Km(da, b.Voce.Posizione!)).ThenBy(b => b.Voce.Id).First();
            daVisitare.Remove(prossimo);
            da = prossimo.Voce.Posizione;
            yield return prossimo;
        }
        foreach (var b in blocchi.Where(b => b.Voce.Posizione is null)) yield return b;
    }
}
