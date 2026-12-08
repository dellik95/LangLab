using LangLab.Content.Application.Progress;

namespace LangLab.Content.Application.Vocabulary.Reviews;

public sealed class CompleteSrsSessionCommandHandler(RecordSrsSessionCompletionCommandHandler progressHandler)
{
    public async Task<CompleteSrsSessionResponse> HandleAsync(
        Guid userId,
        CompleteSrsSessionRequest request,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var (xpAwarded, dailyGoalBonus, totalXp, currentStreak) =
            await progressHandler.HandleAsync(
                userId,
                request.SessionKey,
                preferences.ActiveTargetLanguage,
                request.DurationSeconds,
                preferences,
                cancellationToken);

        return new CompleteSrsSessionResponse(
            Math.Max(0, request.ReviewedCount),
            xpAwarded,
            dailyGoalBonus,
            totalXp,
            currentStreak);
    }
}
