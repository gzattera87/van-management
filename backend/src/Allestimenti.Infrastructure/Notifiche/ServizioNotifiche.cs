using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Allestimenti.Infrastructure.Persistenza;

namespace Allestimenti.Infrastructure.Notifiche;

/// <summary>Notifica per un utente: va a tutti i suoi dispositivi.</summary>
public sealed record Notifica(int UtenteId, string Titolo, string Testo, string Link);

/// <summary>
/// Invia le notifiche ai dispositivi degli utenti ed elimina i token che FCM non riconosce più. Un invio non riuscito
/// non fa fallire l'operazione che l'ha chiesto: si registra nel log e si prosegue.
/// </summary>
public sealed class ServizioNotifiche(AllestimentiDbContext db, IClientFcm fcm, ILogger<ServizioNotifiche> log)
{
    /// <summary>Restituisce il numero di messaggi consegnati a FCM.</summary>
    public async Task<int> InviaAsync(IReadOnlyCollection<Notifica> notifiche, CancellationToken ct)
    {
        if (notifiche.Count == 0) return 0;
        var utenti = notifiche.Select(n => n.UtenteId).Distinct().ToList();
        var dispositivi = await db.DispositiviNotifiche.AsNoTracking().Where(d => utenti.Contains(d.UtenteId))
            .Select(d => new { d.UtenteId, d.TokenFcm }).ToListAsync(ct);
        var messaggi = (from n in notifiche
                        join d in dispositivi on n.UtenteId equals d.UtenteId
                        select new MessaggioPush(d.TokenFcm, n.Titolo, n.Testo, n.Link)).ToList();
        if (messaggi.Count == 0) return 0;

        IReadOnlyList<EsitoInvio> esiti;
        try
        {
            esiti = await fcm.InviaAsync(messaggi, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Invio di {Numero} notifiche non riuscito", messaggi.Count);
            return 0;
        }

        var nonValidi = messaggi.Zip(esiti).Where(x => x.Second == EsitoInvio.TokenNonValido)
            .Select(x => x.First.Token).Distinct().ToList();
        if (nonValidi.Count > 0)
        {
            await db.DispositiviNotifiche.Where(d => nonValidi.Contains(d.TokenFcm)).ExecuteDeleteAsync(ct);
            log.LogInformation("Eliminati {Numero} token FCM non più registrati", nonValidi.Count);
        }
        return esiti.Count(e => e == EsitoInvio.Inviato);
    }
}
