using Rapportini.Api.Funzionalita;
using Rapportini.Domain.Entita;
using static Rapportini.Domain.Entita.ModalitaChiusuraLavori;

namespace Rapportini.Tests;

/// <summary>Regole di D2: ore registrate, residui, oltre e stato di una voce nelle due modalità di chiusura.</summary>
public class AvanzamentoVoceTests
{
    private const int Ora = 60;

    private static LavoroDaFare Voce(int ore = 20, bool chiuso = false, bool riaperta = false)
        => new() { StimaMinuti = ore * Ora, Chiuso = chiuso, Riaperta = riaperta };

    private static AvanzamentoVoce Avanzamento(int pianificati = 0, int registrati = 0) => new(pianificati * Ora, registrati * Ora, false);

    [Fact]
    public void Totale_una_sola_ora_su_venti_chiude_la_voce()
    {
        var v = Voce();
        var a = Avanzamento(registrati: 1);
        Assert.Equal(StatoLavoroDaFare.Chiuso, a.Stato(v, Totale));
        Assert.True(a.ChiusaDaOre(v, Totale));
        Assert.Equal(19 * Ora, a.Residui(v.StimaMinuti));
    }

    [Fact]
    public void Parziale_sei_ore_su_venti_sono_parziale_con_quattordici_residue()
    {
        var v = Voce();
        var a = Avanzamento(registrati: 6);
        Assert.Equal(StatoLavoroDaFare.Parziale, a.Stato(v, Parziale));
        Assert.False(a.ChiusaDaOre(v, Parziale));
        Assert.Equal(14 * Ora, a.Residui(v.StimaMinuti));
    }

    [Theory]
    [InlineData(20, 0)]
    [InlineData(24, 4)]
    public void Parziale_ore_pari_o_oltre_la_stima_chiudono_senza_residui(int registrati, int oltre)
    {
        var v = Voce();
        var a = Avanzamento(registrati: registrati);
        Assert.Equal(StatoLavoroDaFare.Chiuso, a.Stato(v, Parziale));
        Assert.Equal((0, oltre * Ora), (a.Residui(v.StimaMinuti), a.Oltre(v.StimaMinuti)));
    }

    [Fact]
    public void Riaperta_in_totale_con_sei_ore_e_in_parte_pianificata_con_quattordici_residue()
    {
        var v = Voce(riaperta: true);
        var a = Avanzamento(registrati: 6);
        Assert.False(a.ChiusaDaOre(v, Totale));
        Assert.Equal(StatoLavoroDaFare.InParte, a.Stato(v, Totale));
        Assert.Equal(14 * Ora, a.Residui(v.StimaMinuti));
    }

    [Fact]
    public void Chiusa_a_mano_resta_chiusa_in_ogni_modalita()
    {
        var v = Voce(chiuso: true);
        foreach (var modalita in new[] { Totale, Parziale })
        {
            Assert.Equal(StatoLavoroDaFare.Chiuso, Avanzamento().Stato(v, modalita));
            Assert.Equal(StatoLavoroDaFare.Chiuso, Avanzamento(registrati: 6).Stato(v, modalita));
        }
    }

    [Fact]
    public void Senza_ore_registrate_gli_stati_sono_quelli_della_pianificazione()
    {
        var v = Voce();
        foreach (var modalita in new[] { Totale, Parziale })
        {
            Assert.Equal(StatoLavoroDaFare.DaPianificare, Avanzamento().Stato(v, modalita));
            Assert.Equal(StatoLavoroDaFare.InParte, Avanzamento(pianificati: 8).Stato(v, modalita));
            Assert.Equal(StatoLavoroDaFare.Pianificato, Avanzamento(pianificati: 24).Stato(v, modalita));
        }
    }

    [Fact]
    public void Le_ore_pianificate_si_sommano_a_quelle_registrate_nei_residui()
    {
        var v = Voce();
        var a = Avanzamento(pianificati: 4, registrati: 5); // Luca ha registrato 5 h, Marco deve ancora fare 4 h
        Assert.Equal(11 * Ora, a.Residui(v.StimaMinuti));
        Assert.Equal(StatoLavoroDaFare.Parziale, a.Stato(v, Parziale));
    }
}
