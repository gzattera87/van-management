using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace Allestimenti.Infrastructure.Posta;

/// <summary>La chiave manca, non è valida o non è quella con cui la password è stata cifrata.</summary>
public sealed class ErroreChiavePosta(string messaggio) : Exception(messaggio);

/// <summary>
/// AES-GCM con la chiave di 32 byte (in base64) di <c>Posta:ChiaveCifratura</c>. Il risultato è nonce, tag e testo
/// cifrato di seguito. La chiave si controlla al primo uso: se manca, il resto dell'app funziona.
/// </summary>
public sealed class CifraturaPosta(IConfiguration cfg)
{
    public const string Impostazione = "Posta:ChiaveCifratura";
    private const int Nonce = 12, Tag = 16, Chiave = 32;

    public byte[] Cifra(string testo)
    {
        var chiaro = Encoding.UTF8.GetBytes(testo);
        var risultato = new byte[Nonce + Tag + chiaro.Length];
        var nonce = risultato.AsSpan(0, Nonce);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(LeggiChiave(), Tag);
        aes.Encrypt(nonce, chiaro, risultato.AsSpan(Nonce + Tag), risultato.AsSpan(Nonce, Tag));
        return risultato;
    }

    public string Decifra(byte[] cifrato)
    {
        using var aes = new AesGcm(LeggiChiave(), Tag);
        try
        {
            var chiaro = new byte[cifrato.Length - Nonce - Tag];
            aes.Decrypt(cifrato.AsSpan(0, Nonce), cifrato.AsSpan(Nonce + Tag), cifrato.AsSpan(Nonce, Tag), chiaro);
            return Encoding.UTF8.GetString(chiaro);
        }
        catch (Exception e) when (e is CryptographicException or ArgumentException or OverflowException)
        {
            throw new ErroreChiavePosta("La password di posta salvata non è più leggibile: reinseriscila nelle Impostazioni");
        }
    }

    private byte[] LeggiChiave()
    {
        var valore = cfg[Impostazione]?.Trim();
        var byteChiave = new byte[Chiave + 1];
        if (string.IsNullOrEmpty(valore) || !Convert.TryFromBase64String(valore, byteChiave, out var letti) || letti != Chiave)
            throw new ErroreChiavePosta("Sul server manca la chiave di cifratura della posta: contatta l'assistenza");
        return byteChiave[..Chiave];
    }
}
