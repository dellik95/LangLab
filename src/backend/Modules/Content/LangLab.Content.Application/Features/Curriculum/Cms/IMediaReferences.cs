using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public interface IMediaReferences
{
    Task<IReadOnlyList<MediaAsset>> FindMediaAssetsByIdsAsync(IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken = default);
}
