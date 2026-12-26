using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Allestimenti.Domain.Posta;

namespace Allestimenti.Infrastructure.Posta;

/// <summary>SMTP con MailKit, sempre cifrato (465 TLS, altrimenti STARTTLS obbligatorio), entro 30 secondi.</summary>
public sealed class InvioPostaSmtp : IInvioPosta
{
    public static readonly TimeSpan Attesa = TimeSpan.FromSeconds(30);

    public static SecureSocketOptions Sicurezza(int porta)
        => porta == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;

    public async Task InviaAsync(ServerPosta server, MessaggioPosta messaggio, CancellationToken ct)
    {
        using var scadenza = CancellationTokenSource.CreateLinkedTokenSource(ct);
        scadenza.CancelAfter(Attesa);
        try
        {
            using var email = Componi(messaggio);
            using var client = new SmtpClient { Timeout = (int)Attesa.TotalMilliseconds };
            await client.ConnectAsync(server.Server, server.Porta, Sicurezza(server.Porta), scadenza.Token);
            await client.AuthenticateAsync(server.Utente, server.Password, scadenza.Token);
            await client.SendAsync(new SendRequest(email), scadenza.Token);
            // Il messaggio è già accettato: un errore in chiusura non deve far credere che non sia partito.
            try { await client.DisconnectAsync(true, scadenza.Token); }
            catch (Exception) { /* ignorato */ }
        }
        catch (Exception e) when (Spiega(e, ct) is { } spiegazione)
        {
            throw new ErroreInvioPosta(spiegazione, e);
        }
    }

    public static MimeMessage Componi(MessaggioPosta m)
    {
        var email = new MimeMessage { Subject = m.Oggetto };
        email.From.Add(new MailboxAddress(m.NomeMittente, m.Mittente));
        email.To.Add(MailboxAddress.Parse(m.Destinatario));
        if (m.Ccn is { } ccn) email.Bcc.Add(MailboxAddress.Parse(ccn));
        var corpo = new BodyBuilder { TextBody = m.Testo };
        if (m.Allegato is { } a) corpo.Attachments.Add(a.Nome, a.Contenuto, ContentType.Parse(a.TipoContenuto));
        email.Body = corpo.ToMessageBody();
        return email;
    }

    /// <summary>Il motivo per l'utente; null se l'errore non riguarda il server di posta.</summary>
    public static string? Spiega(Exception e, CancellationToken richiesta) => e switch
    {
        AuthenticationException or SaslException =>
            "Il server di posta ha rifiutato utente o password. Con Gmail serve una password per le app.",
        SmtpCommandException { ErrorCode: SmtpErrorCode.RecipientNotAccepted } c =>
            $"Il server di posta ha rifiutato il destinatario: {c.Message}",
        SmtpCommandException { ErrorCode: SmtpErrorCode.SenderNotAccepted } c =>
            $"Il server di posta ha rifiutato il mittente: {c.Message}",
        SmtpCommandException c => $"Il server di posta ha rifiutato la richiesta: {c.Message}",
        SslHandshakeException or NotSupportedException =>
            "Non è stato possibile aprire una connessione cifrata con il server di posta: controlla server e porta.",
        OperationCanceledException or TimeoutException when !richiesta.IsCancellationRequested =>
            "Il server di posta non risponde.",
        SocketException or IOException or SmtpProtocolException or MailKit.ServiceNotConnectedException =>
            "Non è stato possibile raggiungere il server di posta: controlla server e porta.",
        _ => null,
    };
}
