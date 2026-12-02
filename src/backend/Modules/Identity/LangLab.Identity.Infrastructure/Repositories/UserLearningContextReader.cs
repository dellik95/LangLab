using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Repositories;

public sealed class UserLearningContextReader(IdentityDbContext dbContext) : IUserLearningContextReader
{
    private const int DefaultDailyMinutes = 15;
    private const string DefaultTimezone = "UTC";

    public async Task<UserLearningContext> GetAsync(
        Guid userId,
        string? targetLanguageOverride = null,
        CancellationToken cancellationToken = default)
    {
        var profile = await dbContext.UserProfiles
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => new { p.Timezone, p.ActiveTargetLanguage })
            .SingleOrDefaultAsync(cancellationToken);

        var timezone = string.IsNullOrWhiteSpace(profile?.Timezone)
            ? DefaultTimezone
            : profile.Timezone.Trim();

        var activeLanguage = !string.IsNullOrWhiteSpace(targetLanguageOverride)
            ? targetLanguageOverride.Trim().ToLowerInvariant()
            : !string.IsNullOrWhiteSpace(profile?.ActiveTargetLanguage)
                ? profile.ActiveTargetLanguage.Trim().ToLowerInvariant()
                : DefaultLocales.Spanish;

        var languageProfiles = await dbContext.UserLanguageProfiles
            .AsNoTracking()
            .Where(lp => lp.UserId == userId)
            .Select(lp => new { TargetLanguage = lp.TargetLanguage.Value, lp.DailyMinutes, lp.LevelCode })
            .ToListAsync(cancellationToken);

        var matched = languageProfiles.FirstOrDefault(lp =>
            string.Equals(lp.TargetLanguage, activeLanguage, StringComparison.OrdinalIgnoreCase));

        var goalMinutes = matched is not null && matched.DailyMinutes > 0
            ? matched.DailyMinutes
            : DefaultDailyMinutes;

        var levelCode = !string.IsNullOrWhiteSpace(matched?.LevelCode)
            ? matched.LevelCode.Trim().ToUpperInvariant()
            : "A1";

        return new UserLearningContext(timezone, activeLanguage, goalMinutes, levelCode);
    }
}
