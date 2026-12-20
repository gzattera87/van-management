using System.Buffers.Text;
using System.Security.Cryptography;

namespace Allestimenti.Domain;

/// <summary>Segreti casuali da mettere in un URL (inviti, feed del calendario).</summary>
public static class GeneratoreCodici
{
    /// <summary><paramref name="byteCasuali"/> byte casuali in base64url (24 byte → 32 caratteri).</summary>
    public static string Nuovo(int byteCasuali) => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(byteCasuali));
}
