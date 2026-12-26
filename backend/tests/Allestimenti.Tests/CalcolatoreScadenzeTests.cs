using System.Xml.Linq;
using Allestimenti.Domain;
using Allestimenti.Domain.FatturaPa;

namespace Allestimenti.Tests;

public class CalcolatoreScadenzeTests
{
    private static DateOnly D(string s) => DateOnly.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    private static List<ScadenzaCalcolata> Calcola(string documento, decimal totale, params RataPagamento[] rate)
        => CalcolatoreScadenze.Calcola(D(documento), totale, rate).ToList();

    [Fact]
    public void Tre_rate_uguali_lasciano_la_differenza_sull_ultima()
        => Assert.Equal([33.33m, 33.33m, 33.34m],
            Calcola("2027-03-10", 100m, new(33.33m, 30), new(33.33m, 60), new(33.34m, 90)).Select(x => x.Importo));

    [Theory]
    [InlineData("2027-03-10", 30, false, 0, "2027-04-09")]
    [InlineData("2027-01-31", 30, true, 0, "2027-02-28")]
    [InlineData("2027-01-31", 60, true, 0, "2027-03-31")]
    [InlineData("2028-01-31", 30, true, 0, "2028-02-29")]
    [InlineData("2027-03-15", 30, true, 10, "2027-05-10")]
    [InlineData("2027-03-15", 45, true, 0, "2027-04-30")]
    [InlineData("2027-01-31", 0, false, 0, "2027-01-31")]
    public void Data_della_rata(string documento, short giorni, bool fineMese, short giorniDopo, string attesa)
        => Assert.Equal(D(attesa), Calcola(documento, 10m, new RataPagamento(100m, giorni, fineMese, giorniDopo)).Single().Data);

    [Fact]
    public void Esempio_della_spec()
        => Assert.Equal([new ScadenzaCalcolata(D("2027-04-30"), 478.80m), new ScadenzaCalcolata(D("2027-05-31"), 478.80m)],
            Calcola("2027-03-15", 957.60m, new(50m, 30, true), new(50m, 60, true)));

    [Fact]
    public void Importi_piccoli_non_diventano_negativi()
    {
        var scadenze = Calcola("2027-03-15", 0.05m, Enumerable.Range(1, 10).Select(i => new RataPagamento(10m, (short)i)).ToArray());

        Assert.Equal(0.05m, scadenze.Sum(x => x.Importo));
        Assert.All(scadenze, x => Assert.True(x.Importo > 0));
    }

    [Fact]
    public void I_codici_di_pagamento_sono_quelli_dello_schema()
    {
        var assembly = typeof(ValidatoreSchemaFatturaPa).Assembly;
        var nome = assembly.GetManifestResourceNames()
            .Single(n => n.EndsWith("Schema_del_file_xml_FatturaPA_v1.2.2.xsd", StringComparison.Ordinal));
        using var schema = assembly.GetManifestResourceStream(nome)!;
        XNamespace xs = "http://www.w3.org/2001/XMLSchema";
        var codici = XDocument.Load(schema).Descendants(xs + "enumeration").Select(e => e.Attribute("value")!.Value)
            .Where(v => v.StartsWith("MP", StringComparison.Ordinal)).Distinct().Order().ToList();

        Assert.Equal(codici, CodiciPagamento.Tutti.Select(c => c.Codice));
    }
}
