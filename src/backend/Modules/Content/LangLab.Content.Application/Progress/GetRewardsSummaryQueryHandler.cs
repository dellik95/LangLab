using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Progress.RewardProjections;
using static LangLab.Content.Application.Progress.StudentRewards;

namespace LangLab.Content.Application.Progress;

public sealed class GetRewardsSummaryQueryHandler(StudentRewards studentRewards)
{
    public async Task<RewardsSummaryDto> HandleAsync(
        Guid userId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = studentRewards._timeProvider.GetUtcNow();
        var timezone = NormalizeTimezone(preferences.Timezone);
        var localDate = StreakCalculator.ToLocalDate(nowUtc, timezone);
        var targetLanguage = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var dailyGoalMinutes = NormalizeDailyGoal(preferences.DailyMinutes);

        return await studentRewards.BuildRewardsSummaryAsync(
            userId,
            targetLanguage,
            localDate,
            dailyGoalMinutes,
            cancellationToken);
    }
}
