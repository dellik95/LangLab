using LangLab.BuildingBlocks.Domain.ValueObjects;

namespace LangLab.Identity.Contracts;

public sealed record CefrCohortDto(
    string LevelCode,
    int? Count,
    bool Suppressed,
    double? SharePercent);

public sealed record IdentityAnalytics(int TotalUsers, int NewUsersCurrent, int NewUsersPrev, Dictionary<DateOnly, int> Registrations, IReadOnlyList<CefrCohortDto> Cohorts);

public interface IIdentityAnalyticsReader
{
    Task<IdentityAnalytics> ReadAsync(DateTimeOffset currentStartOffset, DateTimeOffset prevStartOffset, LanguageCode? langCodeFilter, int suppressionThreshold, CancellationToken cancellationToken);
}
