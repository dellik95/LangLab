namespace LangLab.Content.Application.Progress;

public sealed class GetRewardsSummaryQueryHandler(StudentProgressReader reader)
{
    public Task<RewardsSummaryDto> HandleAsync(
        Guid userId, StudentLearningPreferences preferences, CancellationToken cancellationToken = default) =>
        reader.ReadRewardsAsync(userId, preferences, cancellationToken);
}
