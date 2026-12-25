
namespace LangLab.Content.Application.Features.Learning.Gamification;

public sealed class GetRewardRulesQueryHandler(IGamificationRepository repository)
{
    public async Task<IReadOnlyList<RewardRuleVersionDto>> HandleAsync(CancellationToken cancellationToken = default)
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
}
