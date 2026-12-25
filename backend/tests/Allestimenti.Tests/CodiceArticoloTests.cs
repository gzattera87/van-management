using Allestimenti.Domain;

namespace Allestimenti.Tests;

public class CodiceArticoloTests
{
    [Theory]
    [InlineData("ELETTR", 1, "ELETTR0000000001")]
    [InlineData("A", 9_999_999_999, "A9999999999")]
    public void Prefisso_e_dieci_cifre(string prefisso, long numero, string atteso)
        => Assert.Equal(atteso, CodiceArticolo.Componi(prefisso, numero));

    [Theory]
    [InlineData("A", "A")]
    [InlineData(" batt ", "BATT")]
    [InlineData("ELETTR", "ELETTR")]
    public void Prefisso_valido(string scritto, string salvato)
    {
        Assert.Equal(salvato, CodiceArticolo.Normalizza(scritto));
        Assert.True(CodiceArticolo.PrefissoValido(salvato));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("BATTERIE")]
    [InlineData("BAT1")]
    [InlineData("CAFFÈ")]
    [InlineData("BA T")]
    [InlineData("BA-T")]
    public void Prefisso_non_valido(string? scritto)
        => Assert.False(CodiceArticolo.PrefissoValido(CodiceArticolo.Normalizza(scritto)));
}
