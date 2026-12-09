using Rapportini.Domain.Calcolo;
using Rapportini.Domain.Entita;

namespace Rapportini.Tests;

/// <summary>Casi tabellari della valorizzazione (nessun database).</summary>
public class CalcolatoreImportiTests
{
    private const int Luca = 1, Tosatura = 10, Progettazione = 11, Decespugliatore = 20, Terriccio = 21;
    private const int Furgone = 30, FurgoneSenzaCosto = 31, Cliente = 40, ClienteNoTrasferta = 41;
    private const int Villa = 50, SenzaDistanza = 51;

    private static ListinoCorrente Listino(bool andataRitorno = true) => new()
    {
        CostiOrariDipendenti = new Dictionary<int, decimal?> { [Luca] = 32.00m },
        TariffeAttivita = new Dictionary<int, decimal?> { [Tosatura] = null, [Progettazione] = 60.00m },
        Attrezzature = new Dictionary<int, PrezzoAttrezzatura>
        {
            [Decespugliatore] = new(TipoCosto.Orario, 5.00m),
            [Terriccio] = new(TipoCosto.Unitario, 8.00m),
        },
        CostiKmMezzi = new Dictionary<int, decimal?> { [Furgone] = 0.45m, [FurgoneSenzaCosto] = null },
        DistanzeIndirizzi = new Dictionary<int, decimal?> { [Villa] = 12.4m, [SenzaDistanza] = null },
        AddebitaTrasfertaClienti = new Dictionary<int, bool> { [Cliente] = true, [ClienteNoTrasferta] = false },
        CostoKmPredefinito = 0.40m,
        ContaAndataRitorno = andataRitorno,
    };

    private static RisultatoCalcolo Calcola(int? mezzo = null, decimal? kmManuali = null, int cliente = Cliente,
        int indirizzo = Villa, bool andataRitorno = true, (int Id, int Minuti)[]? attivita = null,
        (int Id, decimal Quantita)[]? attrezzature = null)
        => new CalcolatoreImporti().Calcola(new InterventoDaCalcolare(Luca, cliente, indirizzo, mezzo, kmManuali,
            (attivita ?? [(Tosatura, 60)]).Select(a => new RigaDaCalcolare(a.Id, a.Minuti)).ToList(),
            (attrezzature ?? []).Select(a => new UtilizzoDaCalcolare(a.Id, a.Quantita)).ToList()), Listino(andataRitorno));

    [Theory]
    [InlineData(Tosatura, 150, 32.00, 80.00)]      // tariffa del dipendente, 2 h 30
    [InlineData(Progettazione, 75, 60.00, 75.00)]  // tariffa dell'attività, 1 h 15
    [InlineData(Tosatura, 50, 32.00, 26.67)]       // 26,666… → arrotondato per riga
    [InlineData(Tosatura, 5, 32.00, 2.67)]
    public void Manodopera(int attivita, int minuti, decimal tariffa, decimal importo)
    {
        var r = Calcola(attivita: [(attivita, minuti)]);
        Assert.Equal(tariffa, r.Attivita[0].TariffaApplicata);
        Assert.Equal(importo, r.Attivita[0].Importo);
        Assert.Equal(importo, r.ImportoManodopera);
        Assert.Equal(minuti, r.MinutiTotali);
    }

    [Theory]
    [InlineData(Decespugliatore, 1.5, TipoCosto.Orario, 5.00, 7.50)]
    [InlineData(Terriccio, 6, TipoCosto.Unitario, 8.00, 48.00)]
    public void Attrezzature(int attrezzatura, decimal quantita, TipoCosto tipo, decimal costo, decimal importo)
    {
        var u = Calcola(attrezzature: [(attrezzatura, quantita)]).Attrezzature[0];
        Assert.Equal(tipo, u.TipoCosto);
        Assert.Equal(costo, u.CostoApplicato);
        Assert.Equal(importo, u.Importo);
    }

    [Fact]
    public void Arrotondamento_a_meta_centesimo_per_eccesso()
    {
        // 0,25 × 0,50 = 0,125 → 0,13 (AwayFromZero, non al pari).
        var listino = Listino();
        var r = new CalcolatoreImporti().Calcola(new InterventoDaCalcolare(Luca, Cliente, Villa, null, null,
            [new RigaDaCalcolare(Tosatura, 15)], [new UtilizzoDaCalcolare(Decespugliatore, 0.25m)]),
            new ListinoCorrente
            {
                CostiOrariDipendenti = listino.CostiOrariDipendenti, TariffeAttivita = listino.TariffeAttivita,
                Attrezzature = new Dictionary<int, PrezzoAttrezzatura> { [Decespugliatore] = new(TipoCosto.Orario, 0.50m) },
                CostiKmMezzi = listino.CostiKmMezzi, DistanzeIndirizzi = listino.DistanzeIndirizzi,
                AddebitaTrasfertaClienti = listino.AddebitaTrasfertaClienti, CostoKmPredefinito = 0.40m, ContaAndataRitorno = true,
            });
        Assert.Equal(0.13m, r.ImportoAttrezzature);
    }

    public static TheoryData<int?, decimal?, int, int, bool, decimal?, decimal?, bool, decimal> Trasferte => new()
    {
        // mezzo, km manuali, cliente, indirizzo, A/R → km, costo km, distanza mancante, importo
        { Furgone, null, Cliente, Villa, true, 24.8m, 0.45m, false, 11.16m },              // standard A/R
        { Furgone, null, Cliente, Villa, false, 12.4m, 0.45m, false, 5.58m },              // sola andata
        { FurgoneSenzaCosto, null, Cliente, Villa, true, 24.8m, 0.40m, false, 9.92m },     // costo km predefinito
        { Furgone, 40m, Cliente, Villa, true, 40m, 0.45m, false, 18.00m },                 // km manuali
        { Furgone, 40m, Cliente, SenzaDistanza, true, 40m, 0.45m, false, 18.00m },         // km manuali senza distanza
        { null, null, Cliente, Villa, true, 0m, null, false, 0m },                         // passeggero
        { null, 40m, Cliente, Villa, true, 0m, null, false, 0m },                          // senza mezzo i km manuali non contano
        { Furgone, null, ClienteNoTrasferta, Villa, true, 24.8m, 0.45m, false, 0m },       // cliente senza addebito
        { Furgone, null, Cliente, SenzaDistanza, true, null, 0.45m, true, 0m },            // distanza mancante
    };

    [Theory]
    [MemberData(nameof(Trasferte))]
    public void Trasferta(int? mezzo, decimal? kmManuali, int cliente, int indirizzo, bool andataRitorno,
        decimal? km, decimal? costoKm, bool distanzaMancante, decimal importo)
    {
        var r = Calcola(mezzo, kmManuali, cliente, indirizzo, andataRitorno);
        Assert.Equal(km, r.KmTrasferta);
        Assert.Equal(costoKm, r.CostoKmApplicato);
        Assert.Equal(distanzaMancante, r.DistanzaMancante);
        Assert.Equal(importo, r.ImportoTrasferta);
    }

    [Fact]
    public void Totale_somma_manodopera_attrezzature_e_trasferta()
    {
        var r = Calcola(Furgone, attivita: [(Tosatura, 120), (Tosatura, 90)],
            attrezzature: [(Decespugliatore, 2m), (Terriccio, 6m)]);
        Assert.Equal(210, r.MinutiTotali);
        Assert.Equal(112.00m, r.ImportoManodopera);
        Assert.Equal(58.00m, r.ImportoAttrezzature);
        Assert.Equal(11.16m, r.ImportoTrasferta);
        Assert.Equal(181.16m, r.ImportoTotale);
    }
}
