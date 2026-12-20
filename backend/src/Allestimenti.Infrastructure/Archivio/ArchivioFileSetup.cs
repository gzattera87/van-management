using Allestimenti.Domain.Archivio;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Allestimenti.Infrastructure.Archivio;

public static class ArchivioFileSetup
{
    /// <summary>
    /// <c>Archivio:Provider</c> = <c>R2</c> (predefinito, con Endpoint, AccessKeyId, SecretAccessKey e Bucket) oppure
    /// <c>Locale</c> (con Cartella). La configurazione si controlla al primo uso: un archivio mancante non blocca l'app.
    /// </summary>
    public static IServiceCollection AddArchivioFile(this IServiceCollection services, IConfiguration cfg)
        => services.AddSingleton<IArchivioFile>(_ =>
        {
            if (string.Equals(cfg["Archivio:Provider"], "Locale", StringComparison.OrdinalIgnoreCase))
                return new ArchivioFileLocale(cfg["Archivio:Cartella"] is { Length: > 0 } c ? c : "archivio");
            string Richiesto(string nome) => cfg[$"Archivio:{nome}"] is { Length: > 0 } v
                ? v : throw new InvalidOperationException($"Manca la configurazione Archivio:{nome}");
            return new ArchivioFileR2(Richiesto("Endpoint"), Richiesto("AccessKeyId"), Richiesto("SecretAccessKey"),
                Richiesto("Bucket"));
        });
}
