using Allestimenti.Domain.Calendario;

namespace Allestimenti.Domain.Pianificazione;

/// <summary>Fase di una commessa che si può proporre nella settimana, o che ne blocca un'altra.</summary>
/// <param name="Residui">Minuti ancora da pianificare.</param>
/// <param name="Inizio">Primo giorno possibile; null = veicolo senza data di arrivo.</param>
/// <param name="DopoFaseId">Fase da fare prima, se non è già fatta.</param>
/// <param name="UltimoPianificato">Ultimo giorno, da oggi in poi, in cui la fase è già pianificata.</param>
/// <param name="ConStima">La fase ha minuti previsti: senza, i residui non si possono calcolare.</param>
public sealed record FaseDaPianificare(int Id, int CommessaId, int Residui, DateOnly? Inizio, DateOnly? Scadenza = null,
    int? DipendentePreferitoId = null, int? DopoFaseId = null, DateOnly? UltimoPianificato = null, bool ConStima = true);

/// <summary>Un dipendente in un giorno: la capienza ancora libera.</summary>
public sealed record GiornataDipendente(int DipendenteId, DateOnly Data, int MinutiLiberi);

/// <summary>Chi è (o è stato) su una commessa in un giorno: serve alla continuità.</summary>
public sealed record Presenza(int CommessaId, int DipendenteId, DateOnly Data);

/// <param name="Al">Ultimo giorno pianificabile (il venerdì della settimana).</param>
/// <param name="Fasi">Le fasi aperte delle commesse pianificabili, comprese quelle senza residui.</param>
/// <param name="Passo">Arrotondamento delle durate in minuti.</param>
public sealed record InputSimulazione(DateOnly Oggi, DateOnly Al, IReadOnlyList<FaseDaPianificare> Fasi,
    IReadOnlyList<GiornataDipendente> Giornate, IReadOnlyList<Presenza> Presenze, int Passo);

public enum SegnalazioneProposta { Scaduta, NonAlPreferito }

public enum MotivoNonCollocata
{
    CapienzaInsufficiente, CapienzaInsufficienteEntroScadenza, InizioDopoLaSettimana, FasePrecedenteNonPianificata,
    VeicoloSenzaDataDiArrivo,
}

public sealed record PropostaSimulata(int FaseId, DateOnly Data, int DipendenteId, int Minuti,
    List<SegnalazioneProposta> Segnalazioni);

public sealed record NonCollocata(int FaseId, int Minuti, MotivoNonCollocata Motivo);

public sealed record RisultatoSimulazione(List<PropostaSimulata> Proposte, List<NonCollocata> NonCollocate);

/// <summary>
/// Proposta di una settimana: euristica greedy, deterministica e senza servizi esterni. Le fasi si collocano in ordine
/// di scadenza, rispettando le precedenze; per ciascuna si preferisce, nell'ordine, il dipendente preferito, chi è già
/// sulla commessa lo stesso giorno o quello lavorativo prima, il giorno più vicino.
/// </summary>
public static class SimulatorePianificazione
{
    /// <summary>Una proposta dura almeno così, o quanto il residuo della fase se è minore.</summary>
    public const int BloccoMinimoMinuti = 60;

    private sealed class Giornata(GiornataDipendente g)
    {
        public int DipendenteId => g.DipendenteId;
        public DateOnly Data => g.Data;
        public int Liberi = g.MinutiLiberi;
    }

    /// <summary>Esito di una fase già trattata: da che giorno può partire quella che la segue.</summary>
    private sealed record Esito(bool Completa, DateOnly? Ultimo);

    public static RisultatoSimulazione Simula(InputSimulazione input)
    {
        var giornate = input.Giornate.OrderBy(g => g.Data).ThenBy(g => g.DipendenteId).Select(g => new Giornata(g)).ToList();
        var presenze = input.Presenze.ToHashSet();
        var proposte = new List<PropostaSimulata>();
        var nonCollocate = new List<NonCollocata>();
        var esiti = new Dictionary<int, Esito>();

        var daFare = input.Fasi.OrderBy(f => f.Scadenza ?? DateOnly.MaxValue)
            .ThenBy(f => f.Inizio ?? DateOnly.MaxValue)
            .ThenByDescending(f => f.Residui)
            .ThenBy(f => f.Id)
            .ToList();
        var presenti = daFare.Select(f => f.Id).ToHashSet();

        while (daFare.Count > 0)
        {
            // La più urgente tra quelle la cui precedente è già trattata (o non è in gioco, cioè è fatta).
            var fase = daFare.FirstOrDefault(f => f.DopoFaseId is not { } p || !presenti.Contains(p) || esiti.ContainsKey(p))
                       ?? daFare[0];
            daFare.Remove(fase);
            esiti[fase.Id] = Tratta(fase, input, giornate, presenze, esiti, presenti, proposte, nonCollocate);
        }

        return new RisultatoSimulazione(
            [.. proposte.OrderBy(p => p.Data).ThenBy(p => p.DipendenteId).ThenBy(p => p.FaseId)], nonCollocate);
    }

    private static Esito Tratta(FaseDaPianificare fase, InputSimulazione input, List<Giornata> giornate,
        HashSet<Presenza> presenze, Dictionary<int, Esito> esiti, HashSet<int> presenti,
        List<PropostaSimulata> proposte, List<NonCollocata> nonCollocate)
    {
        // Senza stima non c'è niente da proporre: la fase si considera coperta solo da ciò che è pianificato a mano.
        if (fase.Residui <= 0) return new(fase.ConStima || fase.UltimoPianificato is not null, fase.UltimoPianificato);

        Esito NonColloca(int minuti, MotivoNonCollocata motivo)
        {
            nonCollocate.Add(new(fase.Id, minuti, motivo));
            return new(false, null);
        }

        // Le durate proposte rispettano il passo: un resto più piccolo vale un passo intero.
        var residuo = (fase.Residui + input.Passo - 1) / input.Passo * input.Passo;

        if (fase.Inizio is not { } inizio) return NonColloca(fase.Residui, MotivoNonCollocata.VeicoloSenzaDataDiArrivo);
        if (inizio > input.Al) return NonColloca(fase.Residui, MotivoNonCollocata.InizioDopoLaSettimana);

        DateOnly? dopo = null;
        if (fase.DopoFaseId is { } precedente && presenti.Contains(precedente))
        {
            if (!esiti.TryGetValue(precedente, out var esito) || !esito.Completa)
                return NonColloca(fase.Residui, MotivoNonCollocata.FasePrecedenteNonPianificata);
            dopo = esito.Ultimo;
        }

        var scaduta = fase.Scadenza < input.Oggi;
        var ammesse = giornate
            .Where(g => g.Data >= inizio && !(g.Data <= dopo) && (scaduta || !(g.Data > fase.Scadenza)))
            .ToList();
        var ultimo = fase.UltimoPianificato;

        while (residuo > 0)
        {
            var minimo = Math.Min(BloccoMinimoMinuti, residuo);
            var scelta = ammesse
                .Select(g => (Giornata: g, Minuti: Math.Min(residuo, g.Liberi) / input.Passo * input.Passo))
                .Where(c => c.Minuti > 0 && c.Minuti >= minimo)
                .OrderBy(c => c.Giornata.DipendenteId == fase.DipendentePreferitoId ? 0 : 1)
                .ThenBy(c => Continua(presenze, fase.CommessaId, c.Giornata) ? 0 : 1)
                .ThenBy(c => c.Giornata.Data)
                .ThenBy(c => c.Giornata.DipendenteId)
                .FirstOrDefault();
            if (scelta.Giornata is not { } g) break;

            var segnalazioni = new List<SegnalazioneProposta>();
            if (scaduta) segnalazioni.Add(SegnalazioneProposta.Scaduta);
            if (fase.DipendentePreferitoId is { } preferito && preferito != g.DipendenteId)
                segnalazioni.Add(SegnalazioneProposta.NonAlPreferito);
            proposte.Add(new PropostaSimulata(fase.Id, g.Data, g.DipendenteId, scelta.Minuti, segnalazioni));

            g.Liberi -= scelta.Minuti;
            ammesse.Remove(g);
            presenze.Add(new Presenza(fase.CommessaId, g.DipendenteId, g.Data));
            if (ultimo is null || g.Data > ultimo) ultimo = g.Data;
            residuo -= scelta.Minuti;
        }

        if (residuo <= 0) return new(true, ultimo);
        // La scadenza conta solo se cade nella settimana (fino a domenica) e non è già passata.
        var entroScadenza = !scaduta && fase.Scadenza <= input.Al.AddDays(2);
        return NonColloca(Math.Min(residuo, fase.Residui), entroScadenza
            ? MotivoNonCollocata.CapienzaInsufficienteEntroScadenza
            : MotivoNonCollocata.CapienzaInsufficiente);
    }

    private static bool Continua(HashSet<Presenza> presenze, int commessaId, Giornata g)
        => presenze.Contains(new(commessaId, g.DipendenteId, g.Data))
           || presenze.Contains(new(commessaId, g.DipendenteId, LavorativoPrima(g.Data)));

    /// <summary>L'ultimo giorno lavorativo prima di quello indicato: per il lunedì è il venerdì.</summary>
    public static DateOnly LavorativoPrima(DateOnly data)
    {
        do data = data.AddDays(-1);
        while (!FestivitaItaliane.ELavorativo(data));
        return data;
    }
}
