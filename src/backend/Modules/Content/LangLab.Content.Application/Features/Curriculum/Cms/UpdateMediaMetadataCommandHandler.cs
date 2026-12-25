using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.Cms.MediaAssetMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class UpdateMediaMetadataCommandHandler(IMediaLibrary repository)
{
    public async Task<Outcome<MediaAssetDto>> HandleAsync(
        Guid id,
        UpdateMediaMetadataRequest request,
        CancellationToken cancellationToken = default)
    {
        var asset = await repository.FindMediaAssetByIdAsync(id, cancellationToken);
        if (asset is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.MediaAssetNotFound, "Media asset not found.");
        }

        asset.UpdateMetadata(request.AltText, request.Language, request.TranscriptText, request.SubtitlesVtt);
        await repository.SaveChangesAsync(cancellationToken);

        return Map(asset);
    }
}
