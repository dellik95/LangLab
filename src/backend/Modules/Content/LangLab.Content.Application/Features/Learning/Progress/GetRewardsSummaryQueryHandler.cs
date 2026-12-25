namespace LangLab.Content.Application.Features.Learning.Progress;

public sealed class GetRewardsSummaryQueryHandler(StudentProgressReader reader)
{
    public Task<RewardsSummaryDto> HandleAsync(
        Guid userId, StudentLearningPreferences preferences, CancellationToken cancellationToken = default) =>
        reader.ReadRewardsAsync(userId, preferences, cancellationToken);
}
