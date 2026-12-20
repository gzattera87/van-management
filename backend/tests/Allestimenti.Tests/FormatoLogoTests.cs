using System.Text;
using Allestimenti.Domain.Entita;

namespace Allestimenti.Tests;

public class FormatoLogoTests
{
    internal static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    internal static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    internal static readonly byte[] Webp = [.. "RIFF"u8, 4, 0, 0, 0, .. "WEBPVP8 "u8];

    [Fact]
    public void Riconosce_PNG_JPEG_e_WebP_dalla_firma()
    {
        Assert.Equal("image/png", LogoAzienda.TipoDaFirma(Png));
        Assert.Equal("image/jpeg", LogoAzienda.TipoDaFirma(Jpeg));
        Assert.Equal("image/webp", LogoAzienda.TipoDaFirma(Webp));
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><script/></svg>")]
    [InlineData("%PDF-1.7")]
    [InlineData("testo rinominato in logo.png")]
    [InlineData("RIFF0000WAVEfmt ")]
    [InlineData("RIFF")]
    [InlineData("")]
    public void Rifiuta_ogni_altro_contenuto(string testo)
        => Assert.Null(LogoAzienda.TipoDaFirma(Encoding.ASCII.GetBytes(testo)));

    [Fact]
    public void La_versione_dipende_solo_dal_contenuto()
    {
        var versione = LogoAzienda.CalcolaVersione(Png);
        Assert.Matches("^[0-9a-f]{32}$", versione);
        Assert.Equal(versione, LogoAzienda.CalcolaVersione([.. Png]));
        Assert.NotEqual(versione, LogoAzienda.CalcolaVersione(Jpeg));
    }
}
