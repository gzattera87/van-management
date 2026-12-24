using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;

namespace Allestimenti.Infrastructure.Notifiche;

/// <summary>Notifica push verso un token. <see cref="Link"/> è la rotta dell'app (es. <c>/oggi/nuovo?azienda=3</c>).</summary>
public sealed record MessaggioPush(string Token, string Titolo, string Testo, string Link);

public enum EsitoInvio
{
    Inviato,
    /// <summary>FCM dice che il token non è (più) registrato: va eliminato.</summary>
    TokenNonValido,
    /// <summary>Errore temporaneo o di configurazione: il token resta.</summary>
    Errore,
}

/// <summary>Invio verso Firebase Cloud Messaging; un esito per messaggio, nello stesso ordine.</summary>
public interface IClientFcm
{
    Task<IReadOnlyList<EsitoInvio>> InviaAsync(IReadOnlyList<MessaggioPush> messaggi, CancellationToken ct);
}

public sealed class OpzioniNotifiche
{
    public const string Firebase = "Firebase";
    public const string Fake = "Fake";

    public string Provider { get; init; } = Firebase;
    public string? ProjectId { get; init; }
    /// <summary>URL pubblico della PWA (https): serve a <c>fcm_options.link</c>, che vuole un indirizzo assoluto.</summary>
    public string? UrlApp { get; init; }
}

/// <summary>
/// FCM con il Firebase Admin SDK e le credenziali di default (su Cloud Run: il service account del servizio).
/// Il payload <c>webpush.notification</c> è nel formato del service worker Angular (ngsw): <c>data.onActionClick</c>
/// apre la rotta al tocco, senza un service worker Firebase separato.
/// </summary>
public sealed class FirebaseClientFcm(OpzioniNotifiche opzioni, ILogger<FirebaseClientFcm> log) : IClientFcm
{
    private const string NomeApp = "allestimenti-fcm";
    private const int MassimoPerChiamata = 500;

    private readonly Lazy<FirebaseMessaging> _messaging = new(() =>
    {
        var app = FirebaseApp.GetInstance(NomeApp) ?? FirebaseApp.Create(new AppOptions
        {
            Credential = GoogleCredential.GetApplicationDefault(),
            ProjectId = opzioni.ProjectId,
        }, NomeApp);
        return FirebaseMessaging.GetMessaging(app);
    });

    public async Task<IReadOnlyList<EsitoInvio>> InviaAsync(IReadOnlyList<MessaggioPush> messaggi, CancellationToken ct)
    {
        var esiti = new List<EsitoInvio>(messaggi.Count);
        foreach (var blocco in messaggi.Chunk(MassimoPerChiamata))
        {
            var risposta = await _messaging.Value.SendEachAsync(blocco.Select(Messaggio).ToList(), ct);
            foreach (var r in risposta.Responses)
            {
                if (r.IsSuccess) esiti.Add(EsitoInvio.Inviato);
                else if (r.Exception?.MessagingErrorCode is MessagingErrorCode.Unregistered or MessagingErrorCode.SenderIdMismatch)
                    esiti.Add(EsitoInvio.TokenNonValido);
                else
                {
                    log.LogWarning(r.Exception, "Invio FCM non riuscito ({Codice})", r.Exception?.MessagingErrorCode);
                    esiti.Add(EsitoInvio.Errore);
                }
            }
        }
        return esiti;
    }

    private Message Messaggio(MessaggioPush m) => new()
    {
        // Il web SDK (getToken) restituisce un token di registrazione, non un FID: Token resta il campo giusto.
#pragma warning disable CS0618
        Token = m.Token,
#pragma warning restore CS0618
        Webpush = new WebpushConfig
        {
            Notification = new WebpushNotification
            {
                Title = m.Titolo,
                Body = m.Testo,
                Icon = "/icons/icon-192.png",
                Data = DatiClick(m.Link),
            },
            FcmOptions = LinkAssoluto(m.Link) is { } link ? new WebpushFcmOptions { Link = link } : null,
        },
    };

    /// <summary>Azione al tocco per ngsw: porta in primo piano l'app (o la apre) e naviga alla rotta.</summary>
    public static object DatiClick(string link) => new Dictionary<string, object>
    {
        ["onActionClick"] = new Dictionary<string, object>
        {
            ["default"] = new Dictionary<string, string> { ["operation"] = "navigateLastFocusedOrOpen", ["url"] = link },
        },
    };

    private string? LinkAssoluto(string link)
    {
        var baseUrl = opzioni.UrlApp is { Length: > 0 } u ? u
            : opzioni.ProjectId is { Length: > 0 } p ? $"https://{p}.web.app" : null;
        return baseUrl is not null && Uri.TryCreate(new Uri(baseUrl), link, out var assoluto) && assoluto.Scheme == Uri.UriSchemeHttps
            ? assoluto.ToString() : null;
    }
}

/// <summary>Per lo sviluppo locale: nessun invio, solo log.</summary>
public sealed class FakeClientFcm(ILogger<FakeClientFcm> log) : IClientFcm
{
    public Task<IReadOnlyList<EsitoInvio>> InviaAsync(IReadOnlyList<MessaggioPush> messaggi, CancellationToken ct)
    {
        foreach (var m in messaggi) log.LogInformation("Notifica (finta) a {Token}: {Titolo} — {Testo} → {Link}", m.Token, m.Titolo, m.Testo, m.Link);
        return Task.FromResult<IReadOnlyList<EsitoInvio>>(messaggi.Select(_ => EsitoInvio.Inviato).ToList());
    }
}
