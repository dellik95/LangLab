using System.Net;
using LangLab.BuildingBlocks.Application.Abstractions;
using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using LangLab.Content.Application.Speech;
using LangLab.Content.Contracts;
using Microsoft.Extensions.Configuration;

namespace LangLab.Content.Infrastructure.Speech;

public sealed class AzureSpeechBlobStore(IConfiguration configuration, IClock? clock = null) : ISpeechBlobStore
{
    private const string ContainerName = "tts";
    private const string BlobResource = "b";
    private const string AudioContentType = "audio/mpeg";
    private static readonly TimeSpan PlaybackLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan KeyLifetime = TimeSpan.FromHours(2);
    private static readonly TimeSpan RenewalMargin = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);
    private readonly SpeechDelegationKeyCache keys = new();
    private readonly Lazy<BlobServiceClient> service = new(() =>
    {
        var options = new BlobClientOptions(BlobClientOptions.ServiceVersion.V2023_11_03);
        if (configuration.GetConnectionString("SpeechBlobs") is { Length: > 0 } connection)
            return new BlobServiceClient(connection, options);
        var account = configuration["Storage:AccountName"] ?? throw new InvalidOperationException("Storage:AccountName is required for TTS.");
        return new BlobServiceClient(new Uri($"https://{account}.blob.core.windows.net"), new DefaultAzureCredential(), options);
    }, LazyThreadSafetyMode.PublicationOnly);
    private BlobContainerClient Container => service.Value.GetBlobContainerClient(ContainerName);
    private BlobClient Blob(string hash) => Container.GetBlobClient($"{hash}.mp3");

    public async Task<int?> FindSizeAsync(string hash, CancellationToken ct)
    {
        try { return checked((int)(await Blob(hash).GetPropertiesAsync(cancellationToken: ct)).Value.ContentLength); }
        catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound) { return null; }
    }

    public async Task UploadAsync(string hash, byte[] audio, CancellationToken ct)
    {
        // Pulumi provisions Azure containers. Azurite (localhost or Docker http://azurite:10000) initializes on first use.
        if (service.Value.Uri.IsLoopback || string.Equals(service.Value.Uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            await Container.CreateIfNotExistsAsync(cancellationToken: ct);
        try
        {
            await Blob(hash).UploadAsync(BinaryData.FromBytes(audio), new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders
                {
                    ContentType = AudioContentType,
                    CacheControl = $"private, max-age={(int)PlaybackLifetime.TotalSeconds}"
                },
                Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All }
            }, ct);
        }
        catch (RequestFailedException ex) when (ex.ErrorCode == BlobErrorCode.BlobAlreadyExists.ToString()
            || ex.ErrorCode == BlobErrorCode.ConditionNotMet.ToString())
        {
            // The object is immutable. The caller reads the winning blob's actual size.
        }
    }

    public async Task<SpeechPlaybackUrl> GetPlaybackUrlAsync(string hash, CancellationToken ct)
    {
        var now = clock?.UtcNow ?? DateTimeOffset.UtcNow;
        var expires = now + PlaybackLifetime;
        var blob = Blob(hash);
        var sas = new BlobSasBuilder(BlobSasPermissions.Read, expires)
        {
            BlobContainerName = Container.Name, BlobName = blob.Name, Resource = BlobResource
        };
        if (blob.CanGenerateSasUri) return new(RewritePublicBlobUri(blob.GenerateSasUri(sas)), expires);
        var key = await keys.GetAsync(expires + RenewalMargin, async token =>
            (await service.Value.GetUserDelegationKeyAsync(now - ClockSkew, now + KeyLifetime, token)).Value, ct);
        sas.Protocol = SasProtocol.Https;
        var url = new BlobUriBuilder(blob.Uri) { Sas = sas.ToSasQueryParameters(key, service.Value.AccountName) };
        return new(url.ToUri(), expires);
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
