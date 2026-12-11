namespace Rapportini.Api.Funzionalita;

/// <summary>Indirizzi della PWA: le origini ammesse (CORS) e i link che l'API consegna da condividere.</summary>
public sealed class LinkApp(IConfiguration cfg)
{
    /// <summary>Origini della PWA: configurate, di sviluppo e quelle di Firebase Hosting del progetto.</summary>
    public static string[] OriginiAmmesse(IConfiguration cfg)
    {
        var projectId = cfg["Firebase:ProjectId"] ?? "";
        return (cfg.GetSection("Cors:Origins").Get<string[]>() ?? [])
            .Concat(["http://localhost:8100", "http://localhost:4200"])
            .Concat(projectId == "" ? [] : [$"https://{projectId}.web.app", $"https://{projectId}.firebaseapp.com"])
            .ToArray();
    }

    /// <summary>
    /// <c>{base}/invito/{codice}</c>. La base è l'Origin della richiesta se è tra quelle ammesse, altrimenti
    /// <c>Notifiche:UrlApp</c>, altrimenti il sito Firebase del progetto.
    /// </summary>
    public string Invito(string? origine, string codice)
    {
        var radice = origine is not null && OriginiAmmesse(cfg).Contains(origine) ? origine
            : cfg["Notifiche:UrlApp"] is { Length: > 0 } configurata ? configurata
            : $"https://{cfg["Firebase:ProjectId"]}.web.app";
        return $"{radice.TrimEnd('/')}/invito/{codice}";
    }
}
