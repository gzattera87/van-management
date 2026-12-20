using Allestimenti.Domain.Archivio;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

namespace Allestimenti.Infrastructure.Archivio;

/// <summary>Cloudflare R2 attraverso l'API S3.</summary>
public sealed class ArchivioFileR2 : IArchivioFile, IDisposable
{
    private readonly AmazonS3Client _s3;
    private readonly string _bucket;

    /// <param name="endpoint">Per un bucket in giurisdizione UE: https://{account}.eu.r2.cloudflarestorage.com</param>
    public ArchivioFileR2(string endpoint, string accessKeyId, string secretAccessKey, string bucket)
    {
        _bucket = bucket;
        _s3 = new AmazonS3Client(new BasicAWSCredentials(accessKeyId, secretAccessKey), new AmazonS3Config
        {
            ServiceURL = endpoint,
            ForcePathStyle = true,
            AuthenticationRegion = "auto",
            // R2 non supporta i checksum che l'SDK aggiungerebbe di suo.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        });
    }

    public Task SalvaAsync(string chiave, Stream contenuto, string tipoContenuto, CancellationToken ct = default)
        => _s3.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _bucket, Key = chiave, InputStream = contenuto, ContentType = tipoContenuto,
            DisablePayloadSigning = true, AutoCloseStream = false,
        }, ct);

    public async Task<Stream?> LeggiAsync(string chiave, CancellationToken ct = default)
    {
        try
        {
            return (await _s3.GetObjectAsync(_bucket, chiave, ct)).ResponseStream;
        }
        catch (AmazonS3Exception e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<FileArchiviato>> ElencaAsync(string prefisso, CancellationToken ct = default)
    {
        var elenco = new List<FileArchiviato>();
        var richiesta = new ListObjectsV2Request { BucketName = _bucket, Prefix = prefisso };
        ListObjectsV2Response risposta;
        do
        {
            risposta = await _s3.ListObjectsV2Async(richiesta, ct);
            elenco.AddRange((risposta.S3Objects ?? []).Select(o => new FileArchiviato(o.Key, o.Size ?? 0,
                new DateTimeOffset((o.LastModified ?? default).ToUniversalTime(), TimeSpan.Zero))));
            richiesta.ContinuationToken = risposta.NextContinuationToken;
        } while (risposta.IsTruncated == true);
        return elenco;
    }

    public Task EliminaAsync(string chiave, CancellationToken ct = default) => _s3.DeleteObjectAsync(_bucket, chiave, ct);

    public async Task<Uri> UrlFirmatoAsync(string chiave, TimeSpan durata, CancellationToken ct = default)
        => new(await _s3.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = _bucket, Key = chiave, Verb = HttpVerb.GET, Expires = DateTime.UtcNow + durata,
        }));

    public void Dispose() => _s3.Dispose();
}
