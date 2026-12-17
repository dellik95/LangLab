using System.Text.Json;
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
            .Select(lp => new
            {
                TargetLanguage = lp.TargetLanguage.Value,
                lp.DailyMinutes,
                lp.LevelCode,
                lp.GoalsJson,
                lp.InterestsJson
            })
            .ToListAsync(cancellationToken);

        var matches = languageProfiles.Where(lp =>
            string.Equals(lp.TargetLanguage.Trim(), activeLanguage, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        // Ambiguous legacy rows need reconciliation. Do not mix goals from an arbitrary record.
        var matched = matches.Length == 1 ? matches[0] : null;

        var goalMinutes = matched is not null && matched.DailyMinutes > 0
            ? matched.DailyMinutes
            : DefaultDailyMinutes;

        var levelCode = !string.IsNullOrWhiteSpace(matched?.LevelCode)
            ? matched.LevelCode.Trim().ToUpperInvariant()
            : "A1";

        var goals = ParseStringArray(matched?.GoalsJson);
        var interests = ParseStringArray(matched?.InterestsJson);

        return new UserLearningContext(timezone, activeLanguage, goalMinutes, levelCode, goals, interests);
    }

    private static IReadOnlyList<string> ParseStringArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            var items = JsonSerializer.Deserialize<List<string>>(json);
            if (items is null || items.Count == 0)
            {
                return [];
            }

            return items
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim().ToLowerInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
