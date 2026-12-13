using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using LangLab.Content.Application.Speech;
using LangLab.Content.Contracts;
using Microsoft.Extensions.Configuration;

namespace LangLab.Content.Infrastructure.Speech;

public sealed class AzureSpeechBlobStore(IConfiguration configuration) : ISpeechBlobStore
{
    private readonly Lazy<BlobServiceClient> service = new(() =>
    {
        var options = new BlobClientOptions(BlobClientOptions.ServiceVersion.V2023_11_03);
        if (configuration.GetConnectionString("SpeechBlobs") is { Length: > 0 } connection)
            return new BlobServiceClient(connection, options);
        var account = configuration["Storage:AccountName"] ?? throw new InvalidOperationException("Storage:AccountName is required for TTS.");
        return new BlobServiceClient(new Uri($"https://{account}.blob.core.windows.net"), new DefaultAzureCredential(), options);
    });
    private readonly SemaphoreSlim keyLock = new(1);
    private UserDelegationKey? delegationKey;
    private BlobContainerClient Container => service.Value.GetBlobContainerClient("tts");
    private BlobClient Blob(string hash) => Container.GetBlobClient($"{hash}.mp3");

    public async Task<int?> FindSizeAsync(string hash, CancellationToken ct)
    {
        try { return checked((int)(await Blob(hash).GetPropertiesAsync(cancellationToken: ct)).Value.ContentLength); }
        catch (RequestFailedException ex) when (ex.Status == 404) { return null; }
    }

    public async Task UploadAsync(string hash, byte[] audio, CancellationToken ct)
    {
        // Pulumi provisions Azure containers. Azurite (localhost or Docker http://azurite:10000) initializes on first use.
        if (service.Value.Uri.IsLoopback || string.Equals(service.Value.Uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            await Container.CreateIfNotExistsAsync(cancellationToken: ct);
        await Blob(hash).UploadAsync(BinaryData.FromBytes(audio), new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = "audio/mpeg", CacheControl = "private, max-age=900" },
            Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }
        }, ct);
    }

    public async Task<SpeechPlaybackUrl> GetPlaybackUrlAsync(string hash, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var expires = now.AddMinutes(15);
        var blob = Blob(hash);
        var sas = new BlobSasBuilder(BlobSasPermissions.Read, expires)
        {
            BlobContainerName = Container.Name, BlobName = blob.Name, Resource = "b"
        };
        if (blob.CanGenerateSasUri) return new(RewritePublicBlobUri(blob.GenerateSasUri(sas)), expires);
        await keyLock.WaitAsync(ct);
        try
        {
            if (delegationKey is null || delegationKey.SignedExpiresOn < expires.AddMinutes(1))
                delegationKey = (await service.Value.GetUserDelegationKeyAsync(now.AddMinutes(-5), now.AddHours(2), ct)).Value;
            sas.Protocol = SasProtocol.Https;
            var url = new BlobUriBuilder(blob.Uri) { Sas = sas.ToSasQueryParameters(delegationKey, service.Value.AccountName) };
            return new(url.ToUri(), expires);
        }
        finally { keyLock.Release(); }
    }

    private Uri RewritePublicBlobUri(Uri sasUri)
    {
        var publicBase = configuration["Speech:PublicBlobBaseUrl"];
        if (string.IsNullOrWhiteSpace(publicBase) || !Uri.TryCreate(publicBase.Trim(), UriKind.Absolute, out var baseUri))
        {
            return sasUri;
        }

        var builder = new UriBuilder(sasUri)
        {
            Scheme = baseUri.Scheme,
            Host = baseUri.Host,
            Port = baseUri.Port
        };
        return builder.Uri;
    }
}
