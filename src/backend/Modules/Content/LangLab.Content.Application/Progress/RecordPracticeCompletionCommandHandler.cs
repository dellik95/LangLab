using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Progress;

public sealed class RecordPracticeCompletionCommandHandler(StudentRewards studentRewards, IStudentProgressRepository repository)
{
    public async Task<(int XpAwarded, int DailyGoalBonusXp, int TotalXp, int CurrentStreak)> HandleAsync(
        Guid userId,
        Guid sessionId,
        Guid? lessonId,
        string targetLanguageCode,
        int durationSeconds,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var result = await studentRewards.StageRewardedActivityAsync(
            userId,
            lessonId,
            targetLanguageCode,
            XpEventType.PracticeCompleted,
            XpRulesV1.PracticeCompletedXp,
            xpEventKey: $"practice-complete:{sessionId:D}",
            activityEventId: $"practice:{userId:N}:{sessionId:N}",
            durationSeconds,
            preferences,
            cancellationToken);
        if (result.XpAwarded > 0) await repository.SaveChangesAsync(cancellationToken);
        return result;
    }
}
