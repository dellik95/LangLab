using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class OpenMediaStreamQueryHandler(
    IMediaLibrary repository,
    IMediaStorageService storage)
{
    public async Task<Outcome<(MediaAsset Asset, Stream Content)>> HandleAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var asset = await repository.FindMediaAssetByIdAsync(id, cancellationToken);
        if (asset is null || asset.ScanStatus != MediaScanStatus.Clean)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.MediaAssetNotFound, "Media asset not found.");
        }

        if (asset.ImageBase64 is { } imageBase64)
        {
            return (asset, new MemoryStream(Convert.FromBase64String(imageBase64), writable: false));
        }

        var stream = await storage.OpenReadAsync(asset.StorageKey, cancellationToken);
        if (stream is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.MediaAssetNotFound, "Media binary not found in storage.");
        }

        return (asset, stream);
    }
}
