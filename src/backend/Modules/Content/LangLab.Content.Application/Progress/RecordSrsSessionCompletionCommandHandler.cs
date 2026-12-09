using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Progress;

public sealed class RecordSrsSessionCompletionCommandHandler(StudentRewards studentRewards)
{
    public Task<(int XpAwarded, int DailyGoalBonusXp, int TotalXp, int CurrentStreak)> HandleAsync(
        Guid userId,
        string sessionKey,
        string targetLanguageCode,
        int durationSeconds,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = string.IsNullOrWhiteSpace(sessionKey) ? Guid.CreateVersion7().ToString("N") : sessionKey.Trim();
        return studentRewards.RecordRewardedActivityAsync(
            userId,
            lessonId: null,
            targetLanguageCode,
            XpEventType.SrsSessionCompleted,
            XpRulesV1.SrsSessionCompletedXp,
            xpEventKey: $"srs-session:{normalizedKey}",
            activityEventId: $"srs:{userId:N}:{normalizedKey}",
            durationSeconds,
            preferences,
            cancellationToken);
    }
}
