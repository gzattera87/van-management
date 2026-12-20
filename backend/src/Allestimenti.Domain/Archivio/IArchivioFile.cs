namespace Allestimenti.Domain.Archivio;

/// <param name="Chiave">Percorso nell'archivio, con "/" come separatore.</param>
public sealed record FileArchiviato(string Chiave, long Dimensione, DateTimeOffset ModificatoIl);

/// <summary>Archivio privato dei file (PDF, foto, allegati, backup): mai nel database.</summary>
public interface IArchivioFile
{
    Task SalvaAsync(string chiave, Stream contenuto, string tipoContenuto, CancellationToken ct = default);
    /// <summary>Null se il file non esiste.</summary>
    Task<Stream?> LeggiAsync(string chiave, CancellationToken ct = default);
    Task<IReadOnlyList<FileArchiviato>> ElencaAsync(string prefisso, CancellationToken ct = default);
    Task EliminaAsync(string chiave, CancellationToken ct = default);
    /// <summary>Indirizzo per scaricare il file senza credenziali fino alla scadenza.</summary>
    Task<Uri> UrlFirmatoAsync(string chiave, TimeSpan durata, CancellationToken ct = default);
}
