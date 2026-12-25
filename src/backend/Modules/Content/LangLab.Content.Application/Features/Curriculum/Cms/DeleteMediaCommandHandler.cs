using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class DeleteMediaCommandHandler(
    IMediaLibrary repository,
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

        if (await repository.IsReferencedAsync(asset.PublicUrl, cancellationToken))
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.MediaAssetReferenced,
                "This media is referenced by a course, lesson or revision.");

        await repository.RemoveMediaAssetAsync(asset, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        if (asset.ImageBase64 is null)
            await storage.DeleteAsync(asset.StorageKey, CancellationToken.None);

        return Success.Value;
    }
}
