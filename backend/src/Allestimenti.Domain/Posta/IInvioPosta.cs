namespace Allestimenti.Domain.Posta;

public record ServerPosta(string Server, int Porta, string Utente, string Password)
{
    // La password non deve finire nei log nemmeno per errore.
    public override string ToString() => $"{Utente}@{Server}:{Porta}";
}

public record AllegatoPosta(string Nome, byte[] Contenuto, string TipoContenuto);

public record MessaggioPosta(string Mittente, string? NomeMittente, string Destinatario, string? Ccn, string Oggetto,
    string Testo, AllegatoPosta? Allegato = null);

/// <summary>Il server di posta rifiuta o non risponde. Il messaggio si può mostrare all'utente.</summary>
public sealed class ErroreInvioPosta(string messaggio, Exception? causa = null) : Exception(messaggio, causa);

public interface IInvioPosta
{
    /// <exception cref="ErroreInvioPosta">Il messaggio non è stato accettato dal server.</exception>
    Task InviaAsync(ServerPosta server, MessaggioPosta messaggio, CancellationToken ct);
}
