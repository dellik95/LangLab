using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Gamification;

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
