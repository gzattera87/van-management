using System.Security.Cryptography;

namespace Allestimenti.Domain.Entita;

/// <summary>
/// Logo di un'azienda (al più uno). In una tabella a parte, senza navigation da <see cref="Azienda"/>, per non
/// caricare l'immagine a ogni lettura dell'azienda.
/// </summary>
public class LogoAzienda : IDiAzienda, IConAudit
{
    public const int DimensioneMassima = 512 * 1024;

    public int Id { get; set; }
    public int AziendaId { get; set; }
    public byte[] Contenuto { get; set; } = [];
    /// <summary>Ricavato dalla firma del contenuto (<see cref="TipoDaFirma"/>), mai da quanto dichiara il client.</summary>
    public string TipoContenuto { get; set; } = "";
    /// <summary>Hash del contenuto (<see cref="CalcolaVersione"/>): ETag e chiave di cache del client.</summary>
    public string Versione { get; set; } = "";
    public int? CreatoDaId { get; set; }
    public int? ModificatoDaId { get; set; }
    public DateTimeOffset CreatoIl { get; set; }
    public DateTimeOffset ModificatoIl { get; set; }

    /// <summary>
    /// Tipo MIME dalla firma (magic bytes): PNG, JPEG o WebP; null per ogni altro contenuto. SVG è escluso perché
    /// può contenere script.
    /// </summary>
    public static string? TipoDaFirma(ReadOnlySpan<byte> contenuto)
    {
        if (contenuto.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return "image/png";
        if (contenuto.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return "image/jpeg";
        if (contenuto.Length >= 12 && contenuto.StartsWith("RIFF"u8) && contenuto[8..12].SequenceEqual("WEBP"u8))
            return "image/webp";
        return null;
    }

    /// <summary>Primi 32 caratteri esadecimali dello SHA-256: lo stesso file ha sempre la stessa versione.</summary>
    public static string CalcolaVersione(byte[] contenuto) => Convert.ToHexStringLower(SHA256.HashData(contenuto))[..32];
}
