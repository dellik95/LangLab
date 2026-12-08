using LangLab.BuildingBlocks.Domain.ValueObjects;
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
