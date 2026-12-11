using Rapportini.Domain.Geo;
using Rapportini.Domain.Pianificazione;

namespace Rapportini.Tests;

/// <summary>Algoritmo puro della simulazione. Settimana di riferimento: 14–18 dicembre 2026.</summary>
public class SimulatorePianificazioneTests
{
    private const int Luca = 1, Marco = 2;
    private static readonly DateOnly Lunedi = new(2026, 12, 14);
    private static readonly DateOnly Martedi = Lunedi.AddDays(1), Mercoledi = Lunedi.AddDays(2),
        Giovedi = Lunedi.AddDays(3), Venerdi = Lunedi.AddDays(4);

    private static readonly Coordinate Monza = new(45.5845m, 9.2744m);
    private static readonly Coordinate MonzaNord = new(45.5990m, 9.2750m);
    private static readonly Coordinate Lecco = new(45.8566m, 9.3977m);
    private static readonly Coordinate LeccoSud = new(45.8450m, 9.4000m);

    /// <summary>Giornate da 8 h per i dipendenti indicati; <paramref name="liberi"/> cambia i minuti di alcune.</summary>
    private static List<GiornataDipendente> Settimana(int[] dipendenti, Func<int, DateOnly, int?>? liberi = null, int giorni = 5)
        => (from d in dipendenti
            from n in Enumerable.Range(0, giorni)
            let data = Lunedi.AddDays(n)
            select new GiornataDipendente(d, data, liberi?.Invoke(d, data) ?? 480)).ToList();

    private static RisultatoSimulazione Simula(IReadOnlyList<VoceDaPianificare> voci, List<GiornataDipendente>? giornate = null,
        Coordinate? sede = null, DateOnly? oggi = null, int passo = 15)
        => SimulatorePianificazione.Simula(new InputSimulazione(oggi ?? Lunedi.AddDays(-3), Venerdi, voci,
            giornate ?? Settimana([Luca, Marco]), sede ?? Monza, passo, new TimeOnly(8, 0)));

    private static VoceDaPianificare Voce(int id, int ore, DateOnly? nonPrimaDel = null, DateOnly? entroIl = null,
        int? preferito = null, Coordinate? posizione = null)
        => new(id, ore * 60, nonPrimaDel, entroIl, preferito, posizione ?? Monza);

    private static IEnumerable<(DateOnly, int, int)> Blocchi(RisultatoSimulazione r, int voceId)
        => r.Proposte.Where(p => p.VoceId == voceId).Select(p => (p.Data, p.DipendenteId, p.Minuti));

    // --- Capienza, frazionamento, date ---

    [Fact]
    public void Una_voce_di_piu_giorni_resta_al_preferito_in_giorni_consecutivi()
    {
        var r = Simula([Voce(10, 20, preferito: Luca)]);

        Assert.Equal([(Lunedi, Luca, 480), (Martedi, Luca, 480), (Mercoledi, Luca, 240)], Blocchi(r, 10));
        Assert.Empty(r.NonCollocate);
    }

    [Fact]
    public void Una_voce_che_scade_presto_si_divide_tra_due_dipendenti()
    {
        // Luca ha in tutto 8 h libere tra lunedì e martedì.
        var giornate = Settimana([Luca, Marco], (d, data) => d == Luca && data <= Martedi ? 240 : null);

        var r = Simula([Voce(10, 12, entroIl: Martedi, preferito: Luca)], giornate);

        Assert.Equal(480, r.Proposte.Where(p => p.DipendenteId == Luca).Sum(p => p.Minuti));
        Assert.Equal(240, r.Proposte.Where(p => p.DipendenteId == Marco).Sum(p => p.Minuti));
        Assert.All(r.Proposte, p => Assert.True(p.Data <= Martedi));
        Assert.Empty(r.NonCollocate);
    }

    [Fact]
    public void La_voce_con_scadenza_ha_la_precedenza()
    {
        var r = Simula([Voce(1, 24), Voce(2, 24, entroIl: Mercoledi)], Settimana([Luca]));

        Assert.Equal([Lunedi, Martedi, Mercoledi], Blocchi(r, 2).Select(b => b.Item1));
        Assert.Equal([Giovedi, Venerdi], Blocchi(r, 1).Select(b => b.Item1));
        Assert.Equal(new NonCollocata(1, 480, MotivoNonCollocata.CapienzaInsufficiente), Assert.Single(r.NonCollocate));
    }

    [Fact]
    public void Rispetta_non_prima_del()
    {
        var r = Simula([Voce(1, 10, nonPrimaDel: Mercoledi), Voce(2, 8, nonPrimaDel: Lunedi.AddDays(7))]);

        Assert.All(r.Proposte, p => Assert.True(p.Data >= Mercoledi));
        Assert.Equal(600, r.Proposte.Sum(p => p.Minuti));
        Assert.Equal(new NonCollocata(2, 480, MotivoNonCollocata.InizioDopoLaSettimana), Assert.Single(r.NonCollocate));
    }

    [Fact]
    public void Una_scadenza_non_rispettabile_colloca_cio_che_entra()
    {
        var r = Simula([Voce(1, 20, entroIl: Martedi)], Settimana([Luca]));

        Assert.Equal(960, r.Proposte.Sum(p => p.Minuti));
        Assert.Equal(new NonCollocata(1, 240, MotivoNonCollocata.CapienzaInsufficienteEntroScadenza), Assert.Single(r.NonCollocate));
    }

    [Fact]
    public void Non_propone_ritagli_sotto_l_ora()
    {
        var giornate = Settimana([Luca], (_, data) => data == Venerdi ? 30 : 0);

        var r = Simula([Voce(1, 6)], giornate);

        Assert.Empty(r.Proposte);
        Assert.Equal(360, Assert.Single(r.NonCollocate).Minuti);
    }

    [Fact]
    public void Una_voce_piu_corta_di_un_ora_si_propone_per_intero()
    {
        var r = Simula([new VoceDaPianificare(1, 30)], Settimana([Luca], (_, _) => 30));

        Assert.Equal(30, Assert.Single(r.Proposte).Minuti);
    }

    [Fact]
    public void Le_durate_sono_multipli_del_passo_e_non_superano_capienza_e_residuo()
    {
        var giornate = Settimana([Luca, Marco], (d, _) => d == Luca ? 100 : 50);

        var r = Simula([Voce(1, 10)], giornate, passo: 30);

        // 100 minuti liberi valgono 90; 50 minuti non bastano per un blocco di un'ora.
        Assert.All(r.Proposte, p => Assert.Equal((Luca, 90), (p.DipendenteId, p.Minuti)));
        Assert.Equal(150, Assert.Single(r.NonCollocate).Minuti);
    }

    // --- Preferito e ferie ---

    [Fact]
    public void Il_preferito_libero_riceve_la_voce()
    {
        var r = Simula([Voce(1, 4, preferito: Marco)]);

        var p = Assert.Single(r.Proposte);
        Assert.Equal(Marco, p.DipendenteId);
        Assert.Empty(p.Segnalazioni);
    }

    [Fact]
    public void Con_il_preferito_in_ferie_propone_un_altro_e_lo_segnala()
    {
        var r = Simula([Voce(1, 4, preferito: Marco)], Settimana([Luca, Marco], (d, _) => d == Marco ? 0 : null));

        var p = Assert.Single(r.Proposte);
        Assert.Equal(Luca, p.DipendenteId);
        Assert.Equal([SegnalazioneProposta.NonAlPreferito], p.Segnalazioni);
    }

    // --- Zona, giro e ore ---

    [Theory]
    [InlineData(45.5845, 9.2744)] // sede a Monza
    [InlineData(45.8566, 9.3977)] // sede a Lecco
    [InlineData(45.4642, 9.1900)] // sede altrove
    public void Due_zone_non_si_mescolano(double latitudine, double longitudine)
    {
        VoceDaPianificare[] voci =
            [Voce(1, 4, posizione: Monza), Voce(2, 4, posizione: Lecco), Voce(3, 4, posizione: MonzaNord), Voce(4, 4, posizione: LeccoSud)];

        var r = Simula(voci, Settimana([Luca, Marco], giorni: 1), new Coordinate((decimal)latitudine, (decimal)longitudine));

        var monza = r.Proposte.Where(p => p.VoceId is 1 or 3).Select(p => p.DipendenteId).Distinct().ToList();
        var lecco = r.Proposte.Where(p => p.VoceId is 2 or 4).Select(p => p.DipendenteId).Distinct().ToList();
        Assert.Single(monza);
        Assert.Single(lecco);
        Assert.NotEqual(monza[0], lecco[0]);
    }

    [Fact]
    public void Il_giro_parte_dalla_sede_e_le_ore_si_susseguono()
    {
        var r = Simula([Voce(1, 3, posizione: MonzaNord), Voce(2, 2, posizione: Monza)], Settimana([Luca], giorni: 1));

        Assert.Equal([(2, new TimeOnly(8, 0), (short)0), (1, new TimeOnly(10, 0), (short)1)],
            r.Proposte.Select(p => (p.VoceId, p.OraInizio, p.Ordine)));
    }

    [Fact]
    public void Inizia_dopo_l_ultimo_lavoro_gia_pianificato()
    {
        List<GiornataDipendente> giornate = [new(Luca, Lunedi, 300, new TimeOnly(11, 0))];

        var r = Simula([Voce(1, 2)], giornate);

        Assert.Equal(new TimeOnly(11, 0), Assert.Single(r.Proposte).OraInizio);
    }

    [Fact]
    public void Un_indirizzo_senza_coordinate_va_in_coda_e_viene_segnalato()
    {
        var senza = new VoceDaPianificare(1, 240);

        var r = Simula([senza, Voce(2, 4, posizione: Lecco)], Settimana([Luca], giorni: 1));

        Assert.Equal([2, 1], r.Proposte.Select(p => p.VoceId));
        Assert.Equal([SegnalazioneProposta.PosizioneSconosciuta], r.Proposte[1].Segnalazioni);
        Assert.Equal(new TimeOnly(12, 0), r.Proposte[1].OraInizio);
    }

    [Fact]
    public void La_voce_scaduta_va_per_prima_ed_e_segnalata()
    {
        var oggi = Lunedi;

        var r = Simula([Voce(1, 8, entroIl: Martedi), Voce(2, 8, entroIl: Lunedi.AddDays(-4))], Settimana([Luca]), oggi: oggi);

        Assert.Equal([(Lunedi, 2), (Martedi, 1)], r.Proposte.Select(p => (p.Data, p.VoceId)));
        Assert.Equal([SegnalazioneProposta.Scaduta], r.Proposte[0].Segnalazioni);
    }

    [Fact]
    public void Gli_stessi_dati_danno_la_stessa_proposta()
    {
        VoceDaPianificare[] voci =
            [Voce(1, 12, posizione: Monza), Voce(2, 7, posizione: Lecco, entroIl: Giovedi), Voce(3, 20, preferito: Marco), Voce(4, 5)];
        static string Testo(RisultatoSimulazione r) => string.Join(';',
            r.Proposte.Select(p => $"{p.VoceId}/{p.Data}/{p.OraInizio}/{p.DipendenteId}/{p.Minuti}"));

        var prima = Simula(voci);
        var dopo = Simula(voci.Reverse().ToArray(), Settimana([Marco, Luca]));

        Assert.Equal(Testo(prima), Testo(dopo));
    }

    [Fact]
    public void Un_residuo_sotto_il_passo_ha_un_motivo_proprio()
    {
        var r = Simula([new(1, 45, null, null, null, Monza)], passo: 30);

        Assert.Equal(30, r.Proposte.Sum(p => p.Minuti));
        Assert.Equal(new NonCollocata(1, 15, MotivoNonCollocata.ResiduoSottoIlPasso), r.NonCollocate.Single());
    }
}
