using Allestimenti.Domain.Pianificazione;

namespace Allestimenti.Tests;

/// <summary>Simulatore: settimana da lunedì 15 a venerdì 19 marzo 2027.</summary>
public class SimulatorePianificazioneTests
{
    private const int Luca = 1, Marco = 2;
    private static readonly DateOnly Oggi = new(2027, 3, 10);
    private static DateOnly Giorno(int n) => new(2027, 3, n);

    private static List<GiornataDipendente> Settimana(int minuti = 480, params int[] persone)
        => [.. (persone.Length == 0 ? [Luca] : persone).SelectMany(p => Enumerable.Range(15, 5)
            .Select(g => new GiornataDipendente(p, Giorno(g), minuti)))];

    private static FaseDaPianificare Fase(int id, int residui, DateOnly? scadenza = null, int? preferito = null,
        int? dopo = null, DateOnly? inizio = null, int commessa = 1, DateOnly? ultimo = null)
        => new(id, commessa, residui, inizio ?? Oggi, scadenza, preferito, dopo, ultimo);

    private static RisultatoSimulazione Simula(List<FaseDaPianificare> fasi, List<GiornataDipendente>? giornate = null,
        List<Presenza>? presenze = null)
        => SimulatorePianificazione.Simula(new(Oggi, Giorno(19), fasi, giornate ?? Settimana(), presenze ?? [], 15));

    private static (int Fase, int Giorno, int Persona, int Minuti)[] Proposte(RisultatoSimulazione r)
        => [.. r.Proposte.Select(p => (p.FaseId, p.Data.Day, p.DipendenteId, p.Minuti))];

    [Fact]
    public void Una_fase_lunga_si_spezza_sui_giorni_del_preferito()
    {
        var r = Simula([Fase(1, 20 * 60, preferito: Luca)], Settimana(480, Luca, Marco));
        Assert.Equal([(1, 15, Luca, 480), (1, 16, Luca, 480), (1, 17, Luca, 240)], Proposte(r));
        Assert.Empty(r.NonCollocate);
    }

    [Fact]
    public void La_capienza_non_si_supera_e_il_resto_si_segnala()
    {
        var r = Simula([Fase(1, 45 * 60)]);
        Assert.Equal(5 * 480, r.Proposte.Sum(p => p.Minuti));
        Assert.Equal(new NonCollocata(1, 300, MotivoNonCollocata.CapienzaInsufficiente), Assert.Single(r.NonCollocate));
    }

    [Fact]
    public void Sotto_un_ora_libera_non_si_propone()
    {
        var r = Simula([Fase(1, 120)], [new(Luca, Giorno(15), 45), new(Luca, Giorno(16), 480)]);
        Assert.Equal([(1, 16, Luca, 120)], Proposte(r));
    }

    [Fact]
    public void Si_colloca_prima_la_scadenza_piu_vicina()
    {
        var r = Simula([Fase(1, 480, Giorno(19)), Fase(2, 480, Giorno(15))]);
        Assert.Equal([(2, 15, Luca, 480), (1, 16, Luca, 480)], Proposte(r));
    }

    [Fact]
    public void Oltre_la_scadenza_non_si_propone_e_il_motivo_lo_dice()
    {
        var r = Simula([Fase(1, 960, Giorno(15))]);
        Assert.Equal([(1, 15, Luca, 480)], Proposte(r));
        Assert.Equal(MotivoNonCollocata.CapienzaInsufficienteEntroScadenza, Assert.Single(r.NonCollocate).Motivo);
    }

    [Fact]
    public void Una_fase_scaduta_si_propone_e_si_segnala()
    {
        var r = Simula([Fase(1, 60, Giorno(1))]);
        Assert.Contains(SegnalazioneProposta.Scaduta, Assert.Single(r.Proposte).Segnalazioni);
    }

    [Fact]
    public void La_successiva_parte_il_giorno_dopo_la_precedente()
    {
        // L'impianto finisce martedì; il montaggio, pur con scadenza più vicina, parte da mercoledì.
        var r = Simula([Fase(1, 960), Fase(2, 240, Giorno(19), dopo: 1)], Settimana(480, Luca, Marco)
            .Where(g => g.DipendenteId == Luca || g.Data > Giorno(16)).ToList());
        Assert.Equal(Giorno(16), r.Proposte.Where(p => p.FaseId == 1).Max(p => p.Data));
        Assert.Equal(Giorno(17), r.Proposte.Where(p => p.FaseId == 2).Min(p => p.Data));
    }

    [Fact]
    public void La_precedente_gia_pianificata_conta_anche_senza_residui()
    {
        var r = Simula([Fase(1, 0, ultimo: Giorno(16)), Fase(2, 60, dopo: 1)]);
        Assert.Equal(Giorno(17), Assert.Single(r.Proposte).Data);
    }

    [Fact]
    public void Una_precedente_fatta_non_blocca()
    {
        // La precedente fatta non è tra le fasi in gioco.
        var r = Simula([Fase(2, 60, dopo: 1)]);
        Assert.Equal(Giorno(15), Assert.Single(r.Proposte).Data);
    }

    [Fact]
    public void Se_la_precedente_non_entra_la_successiva_resta_fuori()
    {
        var r = Simula([Fase(1, 100 * 60), Fase(2, 60, dopo: 1)]);
        Assert.Contains(r.NonCollocate, n => n.FaseId == 2 && n.Motivo == MotivoNonCollocata.FasePrecedenteNonPianificata);
        Assert.DoesNotContain(r.Proposte, p => p.FaseId == 2);
    }

    [Fact]
    public void Si_preferisce_chi_era_sulla_commessa_il_giorno_prima()
    {
        // Venerdì 12 è il giorno lavorativo prima di lunedì 15.
        var r = Simula([Fase(1, 60)], Settimana(480, Luca, Marco), [new(1, Marco, Giorno(12))]);
        Assert.Equal(Marco, Assert.Single(r.Proposte).DipendenteId);
    }

    [Fact]
    public void La_continuita_vale_solo_per_la_stessa_commessa()
    {
        var r = Simula([Fase(1, 60)], Settimana(480, Luca, Marco), [new(2, Marco, Giorno(12))]);
        Assert.Equal(Luca, Assert.Single(r.Proposte).DipendenteId);
    }

    [Theory]
    [InlineData(22, MotivoNonCollocata.InizioDopoLaSettimana)]
    [InlineData(null, MotivoNonCollocata.VeicoloSenzaDataDiArrivo)]
    public void Senza_veicolo_in_tempo_non_si_propone(int? arrivo, MotivoNonCollocata motivo)
    {
        var r = Simula([new FaseDaPianificare(1, 1, 60, arrivo is { } g ? Giorno(g) : null)]);
        Assert.Empty(r.Proposte);
        Assert.Equal(motivo, Assert.Single(r.NonCollocate).Motivo);
    }

    [Fact]
    public void A_parita_di_dati_la_proposta_e_la_stessa()
    {
        var fasi = new List<FaseDaPianificare> { Fase(1, 600), Fase(2, 600), Fase(3, 300, Giorno(17), commessa: 2) };
        var giornate = Settimana(480, Luca, Marco);
        var prima = Proposte(Simula(fasi, giornate));
        fasi.Reverse();
        giornate.Reverse();
        Assert.Equal(prima, Proposte(Simula(fasi, giornate)));
    }
}
