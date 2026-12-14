using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Cms;

public sealed class DeleteMediaCommandHandler(
    ICmsRepository repository,
    IMediaStorageService storage)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var asset = await repository.FindMediaAssetByIdAsync(id, cancellationToken);
        if (asset is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.MediaAssetNotFound, "Media asset not found.");
        }

        if (asset.ImageBase64 is null)
        {
            await storage.DeleteAsync(asset.StorageKey, cancellationToken);
        }
        await repository.RemoveMediaAssetAsync(asset, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return Success.Value;
    }
}
