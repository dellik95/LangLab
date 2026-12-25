using System.Security.Cryptography;
using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Reviews;

public sealed class CompleteSrsSessionCommandHandler(StudentRewards rewards, IStudentProgressRepository repository)
{
    public async Task<Outcome<CompleteSrsSessionResponse>> HandleAsync(
        Guid userId,
        CompleteSrsSessionRequest request,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var key = request.SessionKey?.Trim();
        var activityId = $"srs:{userId:N}:{key}";
        if (string.IsNullOrEmpty(key) || activityId.Length > ContentLimits.EventIdMaxLength)
            return (DomainFailure)ValidationFailure.ForField("sessionKey", "A valid session key is required.");
        if (request.ReviewedCount <= 0)
            return (DomainFailure)ValidationFailure.ForField("reviewedCount", "Review at least one card.");

        var language = preferences.ActiveTargetLanguage;
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { language, request.ReviewedCount, request.DurationSeconds })));
        for (var attempt = 0; attempt < ContentLimits.ProgressWriteAttempts; attempt++)
        {
            var result = await rewards.StageRewardedActivityAsync(
                userId, null, language, XpEventType.SrsSessionCompleted,
                $"srs-session:{key}", activityId, request.DurationSeconds, preferences, cancellationToken, hash);

            if (result.Replayed)
            {
                var previous = await repository.FindActivityAsync(userId, activityId, cancellationToken);
                if (previous?.PayloadHash is { } existing && existing != hash)
                    return (DomainFailure)new ConflictFailure(ContentErrorCodes.ReviewRequestConflict,
                        "Session key already used with different inputs.");
            }
            else if (!await repository.TrySaveProgressAsync(cancellationToken)) continue;

            return new CompleteSrsSessionResponse(request.ReviewedCount, result.Replayed ? 0 : result.XpAwarded, result.DailyGoalBonusXp,
                result.TotalXp, result.CurrentStreak);
        }

        return (DomainFailure)new ConflictFailure(ContentErrorCodes.ProgressConcurrent, "Retry with the same session key.");
    }
}
