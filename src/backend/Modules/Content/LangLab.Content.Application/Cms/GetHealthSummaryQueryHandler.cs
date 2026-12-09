
namespace LangLab.Content.Application.Cms;

public sealed class GetHealthSummaryQueryHandler(ICmsRepository repository)
{
    public Task<ContentHealthSummaryDto> HandleAsync(
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var cleanLang = string.IsNullOrWhiteSpace(targetLanguage) || string.Equals(targetLanguage, "all", StringComparison.OrdinalIgnoreCase)
            ? null
            : targetLanguage.Trim().ToLowerInvariant();
        return repository.ComputeContentHealthAsync(cleanLang, cancellationToken);
    }
}
