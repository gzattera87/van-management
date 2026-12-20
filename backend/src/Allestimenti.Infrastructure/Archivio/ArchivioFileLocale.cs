using Allestimenti.Domain.Archivio;

namespace Allestimenti.Infrastructure.Archivio;

/// <summary>Archivio su cartella locale, per sviluppo e test. L'URL "firmato" è il percorso del file.</summary>
public sealed class ArchivioFileLocale(string radice) : IArchivioFile
{
    private readonly string _radice = Path.GetFullPath(radice);

    public async Task SalvaAsync(string chiave, Stream contenuto, string tipoContenuto, CancellationToken ct = default)
    {
        var percorso = Percorso(chiave);
        Directory.CreateDirectory(Path.GetDirectoryName(percorso)!);
        await using var file = File.Create(percorso);
        await contenuto.CopyToAsync(file, ct);
    }

    public Task<Stream?> LeggiAsync(string chiave, CancellationToken ct = default)
    {
        var percorso = Percorso(chiave);
        return Task.FromResult<Stream?>(File.Exists(percorso) ? File.OpenRead(percorso) : null);
    }

    public Task<IReadOnlyList<FileArchiviato>> ElencaAsync(string prefisso, CancellationToken ct = default)
    {
        IReadOnlyList<FileArchiviato> elenco = !Directory.Exists(_radice)
            ? []
            : [.. new DirectoryInfo(_radice).EnumerateFiles("*", SearchOption.AllDirectories)
                .Select(f => new FileArchiviato(Path.GetRelativePath(_radice, f.FullName).Replace('\\', '/'), f.Length,
                    new DateTimeOffset(f.LastWriteTimeUtc, TimeSpan.Zero)))
                .Where(f => f.Chiave.StartsWith(prefisso, StringComparison.Ordinal))
                .OrderBy(f => f.Chiave, StringComparer.Ordinal)];
        return Task.FromResult(elenco);
    }

    public Task EliminaAsync(string chiave, CancellationToken ct = default)
    {
        var percorso = Percorso(chiave);
        if (File.Exists(percorso)) File.Delete(percorso);
        return Task.CompletedTask;
    }

    public Task<Uri> UrlFirmatoAsync(string chiave, TimeSpan durata, CancellationToken ct = default)
        => Task.FromResult(new Uri(Percorso(chiave)));

    /// <summary>La chiave non può uscire dalla cartella dell'archivio.</summary>
    private string Percorso(string chiave)
    {
        var percorso = Path.GetFullPath(Path.Combine(_radice, chiave));
        return percorso.StartsWith(_radice + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? percorso
            : throw new ArgumentException($"Chiave non valida: {chiave}", nameof(chiave));
    }
}
