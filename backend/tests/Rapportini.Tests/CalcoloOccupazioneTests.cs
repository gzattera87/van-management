using Rapportini.Domain.Calcolo;

namespace Rapportini.Tests;

/// <summary>Scenari di "Calcolo dell'occupazione della giornata" (nessun database).</summary>
public class CalcoloOccupazioneTests
{
    private static readonly TimeOnly Otto = new(8, 0);

    private static OccupazioneGiorno Calcola(decimal ore = 8m, AssenzaDaOccupare[]? assenze = null,
        params LavoroDaOccupare[] lavori) => CalcoloOccupazione.Calcola(ore, assenze ?? [], lavori);

    private static LavoroDaOccupare Lavoro(int? minuti, TimeOnly? ora = null, bool annullato = false) => new(ora, minuti, annullato);

    [Fact]
    public void Giornata_parzialmente_occupata()
    {
        var o = Calcola(lavori: [Lavoro(180, Otto), Lavoro(120)]);
        Assert.Equal(new OccupazioneGiorno(300, 480, false, false, 0), o);
    }

    [Fact]
    public void Lavoro_di_squadra_conta_per_ogni_assegnato()
    {
        // Lo stesso lavoro da 3 h è nell'elenco di Luca e in quello di Marco: la squadra somma i due.
        var luca = Calcola(lavori: [Lavoro(180)]);
        var marco = Calcola(lavori: [Lavoro(180)]);
        Assert.Equal(180, luca.MinutiPianificati);
        Assert.Equal(180, marco.MinutiPianificati);
        Assert.Equal(360, luca.MinutiPianificati + marco.MinutiPianificati);
    }

    [Fact]
    public void Lavoro_annullato_escluso()
    {
        Assert.Equal(0, Calcola(lavori: [Lavoro(240, annullato: true)]).MinutiPianificati);
        Assert.False(Calcola(lavori: [Lavoro(null, annullato: true)]).Stima);
    }

    [Fact]
    public void Dipendente_part_time()
    {
        var o = Calcola(4m, lavori: [Lavoro(240)]);
        Assert.Equal(240, o.MinutiPianificati);
        Assert.Equal(240, o.MinutiCapienza);
    }

    [Fact]
    public void Assenza_a_ore_riduce_la_capienza()
    {
        var o = Calcola(assenze: [new(false, 120)]);
        Assert.Equal(360, o.MinutiCapienza);
        Assert.Equal(120, o.MinutiAssenza);
        Assert.False(o.AssenteGiornata);
    }

    [Fact]
    public void Assenze_oltre_la_capienza_la_portano_a_zero()
        => Assert.Equal(0, Calcola(4m, assenze: [new(false, 180), new(false, 120)]).MinutiCapienza);

    [Fact]
    public void Ferie_a_giornata_intera_con_lavoro()
    {
        var o = Calcola(assenze: [new(true, null)], lavori: [Lavoro(180)]);
        Assert.Equal(0, o.MinutiCapienza);
        Assert.Equal(180, o.MinutiPianificati);
        Assert.True(o.AssenteGiornata);
        Assert.Equal(480, o.MinutiAssenza);
    }

    [Fact]
    public void Ferie_di_un_part_time_valgono_le_sue_ore()
        => Assert.Equal(240, Calcola(4m, assenze: [new(true, null)]).MinutiAssenza);

    [Fact]
    public void Ferie_con_lavoro_di_giornata_intera_senza_durate_vale_la_giornata_piena()
    {
        var o = Calcola(assenze: [new(true, null)], lavori: [Lavoro(null)]);
        Assert.Equal(480, o.MinutiPianificati);
        Assert.Equal(0, o.MinutiCapienza);
        Assert.True(o.Stima);
    }

    [Fact]
    public void Lavoro_di_giornata_intera_senza_durate_riempie_la_capienza_residua()
    {
        var o = Calcola(assenze: [new(false, 120)], lavori: [Lavoro(null)]);
        Assert.Equal(360, o.MinutiPianificati);
        Assert.Equal(360, o.MinutiCapienza);
        Assert.True(o.Stima);

        // Con altri lavori riempie solo ciò che resta.
        Assert.Equal(480, Calcola(lavori: [Lavoro(null), Lavoro(180, Otto)]).MinutiPianificati);
        Assert.Equal(600, Calcola(lavori: [Lavoro(null), Lavoro(600)]).MinutiPianificati);
    }

    [Fact]
    public void Lavoro_con_ora_senza_durate_vale_un_ora()
    {
        var o = Calcola(lavori: [Lavoro(null, Otto)]);
        Assert.Equal(60, o.MinutiPianificati);
        Assert.True(o.Stima);
    }

    [Fact]
    public void Due_lavori_di_giornata_intera_senza_durata_sono_una_giornata_piena()
    {
        var o = Calcola(lavori: [Lavoro(null), Lavoro(null)]);
        Assert.Equal(480, o.MinutiPianificati);
        Assert.True(o.Stima);
    }

    [Fact]
    public void Senza_lavori_ne_assenze()
        => Assert.Equal(new OccupazioneGiorno(0, 450, false, false, 0), Calcola(7.5m));
}
