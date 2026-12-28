using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Features.Curriculum.Cms.MediaAssetMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class SearchMediaQueryHandler(IMediaLibrary repository)
{
    public async Task<MediaAssetsPageDto> HandleAsync(
        string? search,
        string? kind,
        string? language,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);
        MediaAssetKind? parsedKind = Enum.TryParse<MediaAssetKind>(kind, ignoreCase: true, out var k) ? k : null;
        var cleanLang = string.IsNullOrWhiteSpace(language) || string.Equals(language, "all", StringComparison.OrdinalIgnoreCase)
            ? null
            : language.Trim().ToLowerInvariant();

        var (items, totalCount) = await repository.QueryMediaAssetsAsync(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            parsedKind,
            cleanLang,
            safePage,
            safePageSize,
            cancellationToken);

        return new MediaAssetsPageDto(items.Select(Map).ToArray(), totalCount, safePage, safePageSize);
    }
}
