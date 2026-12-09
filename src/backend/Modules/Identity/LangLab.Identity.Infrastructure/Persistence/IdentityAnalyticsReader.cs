using LangLab.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Enums;
namespace LangLab.Identity.Infrastructure.Persistence;

public sealed class IdentityAnalyticsReader(IdentityDbContext identityDb) : IIdentityAnalyticsReader
{
    public async Task<IdentityAnalytics> ReadAsync(DateTimeOffset currentStartOffset, DateTimeOffset prevStartOffset, LanguageCode? langCodeFilter, int suppressionThreshold, CancellationToken cancellationToken)
    {
        var usersQuery = identityDb.Users.AsNoTracking().Where(u => u.Status != UserStatus.Deleted);
        var totalUsers = await usersQuery.CountAsync(cancellationToken);
        var newUsersPrev = await usersQuery.CountAsync(u => u.CreatedAtUtc >= prevStartOffset && u.CreatedAtUtc < currentStartOffset, cancellationToken);

        var registrationDates = await usersQuery
            .Where(u => u.CreatedAtUtc >= currentStartOffset)
            .GroupBy(u => EF.Functions.DateDiffDay(DateTimeOffset.UnixEpoch, u.CreatedAtUtc))
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => DateOnly.FromDateTime(DateTime.UnixEpoch).AddDays(g.Day), g => g.Count, cancellationToken);

        var lpQuery = identityDb.UserLanguageProfiles.AsNoTracking().AsQueryable();
        if (langCodeFilter.HasValue)
        {
            lpQuery = lpQuery.Where(lp => lp.TargetLanguage == langCodeFilter.Value);
        }

        var rawLevelCounts = await lpQuery
            .Where(lp => lp.LevelCode != null && lp.LevelCode != "")
            .GroupBy(lp => lp.LevelCode!)
            .Select(g => new { Level = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var totalLevelProfiles = rawLevelCounts.Sum(x => x.Count);
        string[] cefrOrder = ["A1", "A2", "B1", "B2", "C1", "C2"];
        var cefrDistribution = cefrOrder
            .Select(lvl =>
            {
                var rawCount = rawLevelCounts.FirstOrDefault(x => x.Level.Equals(lvl, StringComparison.OrdinalIgnoreCase))?.Count ?? 0;
                var suppressed = rawCount > 0 && rawCount < suppressionThreshold;
                double? share = suppressed || totalLevelProfiles == 0
                    ? null
                    : Math.Round(rawCount * 100.0 / totalLevelProfiles, 1);
                return new CefrCohortDto(lvl, suppressed ? null : rawCount, suppressed, share);
            })
            .ToArray();

        return new(totalUsers, registrationDates.Values.Sum(), newUsersPrev, registrationDates, cefrDistribution);
    }
}
