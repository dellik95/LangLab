using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Gamification;

public sealed class CreateRewardRuleVersionCommandHandler(
    IGamificationRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<RewardRuleVersionDto>> HandleAsync(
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
}
