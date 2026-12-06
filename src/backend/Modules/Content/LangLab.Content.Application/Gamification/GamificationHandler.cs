using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Progress;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Gamification;

public sealed record UserAchievementDto(
    Guid Id,
    string Code,
    string Category,
    string Icon,
    string TitleUk,
    string TitleEn,
    string DescriptionUk,
    string DescriptionEn,
    int ProgressValue,
    int TargetValue,
    int ProgressPercent,
    int XpReward,
    bool IsUnlocked,
    DateTimeOffset? UnlockedAtUtc);

public sealed record AchievementsOverviewDto(
    string TargetLanguage,
    int TotalXp,
    int CurrentStreak,
    int LongestStreak,
    int LevelNumber,
    int LevelXpProgress,
    int LevelXpTarget,
    int UnlockedCount,
    int TotalCount,
    IReadOnlyList<UserAchievementDto> Achievements);

public sealed record DailyChallengeDto(
    Guid Id,
    string Code,
    string TitleUk,
    string TitleEn,
    string DescriptionUk,
    string DescriptionEn,
    int ProgressValue,
    int TargetValue,
    int ProgressPercent,
    int XpReward,
    bool IsCompleted,
    DateTimeOffset? CompletedAtUtc);

public sealed record TodayChallengesDto(
    string TargetLanguage,
    DateOnly LocalDate,
    int CompletedCount,
    int TotalCount,
    IReadOnlyList<DailyChallengeDto> Challenges);

public sealed record RewardRuleVersionDto(
    Guid Id,
    int Version,
    int LessonCompletedXp,
    int PracticeCompletedXp,
    int SrsSessionCompletedXp,
    int DailyGoalBonusXp,
    string Notes,
    bool IsActive,
    DateTimeOffset CreatedAtUtc);

public sealed record CreateRewardRuleVersionRequest(
    int LessonCompletedXp,
    int PracticeCompletedXp,
    int SrsSessionCompletedXp,
    int DailyGoalBonusXp,
    string Notes);

public sealed record UserGamificationMetrics(
    int TotalXp,
    int CurrentStreak,
    int LongestStreak,
    int CompletedLessons,
    int CompletedPracticeSessions,
    int PerfectPracticeSessions,
    int SavedWords,
    int TodayXp,
    int TodayLessons,
    int TodayPracticeSessions,
    int TodaySrsReviews);

public interface IGamificationRepository
{
    Task<UserGamificationMetrics> GetUserMetricsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly localDate,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AchievementDefinition>> GetActiveAchievementsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserAchievement>> GetUserAchievementsAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default);
    Task AddUserAchievementAsync(UserAchievement achievement, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DailyChallenge>> GetActiveDailyChallengesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserDailyChallenge>> GetUserDailyChallengesAsync(Guid userId, LanguageCode targetLanguage, DateOnly localDate, CancellationToken cancellationToken = default);
    Task AddUserDailyChallengeAsync(UserDailyChallenge challenge, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RewardRuleVersion>> GetRewardRuleVersionsAsync(CancellationToken cancellationToken = default);
    Task AddRewardRuleVersionAsync(RewardRuleVersion version, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class GamificationHandler(
    IGamificationRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<AchievementsOverviewDto> GetAchievementsAsync(
        Guid userId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var localDate = StreakCalculator.ToLocalDate(nowUtc, NormalizeTimezone(preferences.Timezone));

        var metrics = await repository.GetUserMetricsAsync(userId, lang, localDate, cancellationToken);
        var defs = await repository.GetActiveAchievementsAsync(cancellationToken);
        var existing = await repository.GetUserAchievementsAsync(userId, lang, cancellationToken);
        var byAchievementId = existing.ToDictionary(x => x.AchievementId);

        var dirty = false;
        var dtos = new List<UserAchievementDto>(defs.Count);

        foreach (var def in defs.OrderBy(d => d.Position))
        {
            var progress = ResolveMetricValue(def.MetricKey, metrics);
            if (!byAchievementId.TryGetValue(def.Id, out var ua))
            {
                ua = UserAchievement.Create(userId, lang, def.Id, progress, def.TargetValue, def.XpReward, nowUtc);
                await repository.AddUserAchievementAsync(ua, cancellationToken);
                byAchievementId[def.Id] = ua;
                dirty = true;
            }
            else if (progress > ua.ProgressValue || (!ua.IsUnlocked && progress >= def.TargetValue))
            {
                ua.SyncProgress(progress, def.TargetValue, def.XpReward, nowUtc);
                dirty = true;
            }

            var pct = Math.Clamp((int)Math.Round(Math.Min(ua.ProgressValue, def.TargetValue) * 100.0 / def.TargetValue), 0, 100);
            dtos.Add(new UserAchievementDto(
                def.Id,
                def.Code,
                def.Category,
                def.Icon,
                def.TitleUk,
                def.TitleEn,
                def.DescriptionUk,
                def.DescriptionEn,
                Math.Min(ua.ProgressValue, def.TargetValue),
                def.TargetValue,
                pct,
                def.XpReward,
                ua.IsUnlocked,
                ua.UnlockedAtUtc));
        }

        if (dirty)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        var levelXpStep = 150;
        var levelNum = (metrics.TotalXp / levelXpStep) + 1;
        var levelProgress = metrics.TotalXp % levelXpStep;

        return new AchievementsOverviewDto(
            lang.Value,
            metrics.TotalXp,
            metrics.CurrentStreak,
            metrics.LongestStreak,
            levelNum,
            levelProgress,
            levelXpStep,
            dtos.Count(d => d.IsUnlocked),
            dtos.Count,
            dtos);
    }

    public async Task<TodayChallengesDto> GetTodayChallengesAsync(
        Guid userId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var localDate = StreakCalculator.ToLocalDate(nowUtc, NormalizeTimezone(preferences.Timezone));

        var metrics = await repository.GetUserMetricsAsync(userId, lang, localDate, cancellationToken);
        var defs = await repository.GetActiveDailyChallengesAsync(cancellationToken);
        var existing = await repository.GetUserDailyChallengesAsync(userId, lang, localDate, cancellationToken);
        var byChallengeId = existing.ToDictionary(c => c.ChallengeId);

        var dirty = false;
        var dtos = new List<DailyChallengeDto>(defs.Count);

        foreach (var def in defs.OrderBy(d => d.Position))
        {
            var progress = ResolveMetricValue(def.MetricKey, metrics);
            if (!byChallengeId.TryGetValue(def.Id, out var udc))
            {
                udc = UserDailyChallenge.Create(userId, lang, def.Id, localDate, progress, def.TargetValue, def.XpReward, nowUtc);
                await repository.AddUserDailyChallengeAsync(udc, cancellationToken);
                byChallengeId[def.Id] = udc;
                dirty = true;
            }
            else if (progress > udc.ProgressValue || (!udc.IsCompleted && progress >= def.TargetValue))
            {
                udc.SyncProgress(progress, def.TargetValue, def.XpReward, nowUtc);
                dirty = true;
            }

            var pct = Math.Clamp((int)Math.Round(Math.Min(udc.ProgressValue, def.TargetValue) * 100.0 / def.TargetValue), 0, 100);
            dtos.Add(new DailyChallengeDto(
                def.Id,
                def.Code,
                def.TitleUk,
                def.TitleEn,
                def.DescriptionUk,
                def.DescriptionEn,
                Math.Min(udc.ProgressValue, def.TargetValue),
                def.TargetValue,
                pct,
                def.XpReward,
                udc.IsCompleted,
                udc.CompletedAtUtc));
        }

        if (dirty)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        return new TodayChallengesDto(
            lang.Value,
            localDate,
            dtos.Count(d => d.IsCompleted),
            dtos.Count,
            dtos);
    }

    public async Task<IReadOnlyList<RewardRuleVersionDto>> GetRewardRulesAsync(CancellationToken cancellationToken = default)
    {
        var versions = await repository.GetRewardRuleVersionsAsync(cancellationToken);
        return versions
            .OrderByDescending(v => v.Version)
            .Select(v => new RewardRuleVersionDto(
                v.Id,
                v.Version,
                v.LessonCompletedXp,
                v.PracticeCompletedXp,
                v.SrsSessionCompletedXp,
                v.DailyGoalBonusXp,
                v.Notes,
                v.IsActive,
                v.CreatedAtUtc))
            .ToArray();
    }

    public async Task<Outcome<RewardRuleVersionDto>> CreateRewardRuleVersionAsync(
        CreateRewardRuleVersionRequest request,
        CancellationToken cancellationToken = default)
    {
        var existing = await repository.GetRewardRuleVersionsAsync(cancellationToken);
        foreach (var prev in existing.Where(x => x.IsActive))
        {
            prev.Deactivate();
        }

        var nextVer = existing.Count == 0 ? 1 : existing.Max(x => x.Version) + 1;
        var created = RewardRuleVersion.Create(
            nextVer,
            request.LessonCompletedXp,
            request.PracticeCompletedXp,
            request.SrsSessionCompletedXp,
            request.DailyGoalBonusXp,
            request.Notes,
            _timeProvider.GetUtcNow());

        await repository.AddRewardRuleVersionAsync(created, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return new RewardRuleVersionDto(
            created.Id,
            created.Version,
            created.LessonCompletedXp,
            created.PracticeCompletedXp,
            created.SrsSessionCompletedXp,
            created.DailyGoalBonusXp,
            created.Notes,
            created.IsActive,
            created.CreatedAtUtc);
    }

    private static int ResolveMetricValue(string metricKey, UserGamificationMetrics m) =>
        metricKey.ToLowerInvariant() switch
        {
            "lessons_completed" => m.CompletedLessons,
            "streak_days" => Math.Max(m.CurrentStreak, m.LongestStreak),
            "total_xp" => m.TotalXp,
            "words_saved" => m.SavedWords,
            "practice_sessions" => m.CompletedPracticeSessions,
            "perfect_sessions" => m.PerfectPracticeSessions,
            "daily_xp" => m.TodayXp,
            "daily_lessons" => m.TodayLessons,
            "daily_practice" => m.TodayPracticeSessions,
            "daily_srs" => m.TodaySrsReviews,
            _ => 0
        };

    private static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();

    private static string NormalizeTimezone(string? tz) =>
        string.IsNullOrWhiteSpace(tz) ? "UTC" : tz.Trim();
}
