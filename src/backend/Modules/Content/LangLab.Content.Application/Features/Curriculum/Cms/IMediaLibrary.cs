using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public interface IMediaLibrary : ICmsChanges, IMediaReferences
{
    Task<bool> IsPersistedAsync(Guid assetId, CancellationToken ct);
    Task<bool> IsReferencedAsync(string url, CancellationToken ct);
    Task AddMediaAssetAsync(MediaAsset asset, CancellationToken cancellationToken = default);
    Task<MediaAsset?> FindMediaAssetByIdAsync(Guid assetId, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<MediaAsset> Items, int TotalCount)> QueryMediaAssetsAsync(
        string? search,
        MediaAssetKind? kind,
        string? language,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task RemoveMediaAssetAsync(MediaAsset asset, CancellationToken cancellationToken = default);
}
