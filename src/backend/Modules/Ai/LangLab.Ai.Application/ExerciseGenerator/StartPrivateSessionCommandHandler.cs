using System.Security.Cryptography;
using System.Text;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;

namespace LangLab.Ai.Application.ExerciseGenerator;

public sealed class StartPrivateSessionCommandHandler(
    IExerciseGeneratorRepository repository,
    IPrivatePracticeSessionLauncher sessionLauncher)
{
    public async Task<Outcome<StartExerciseSetResponse>> HandleAsync(
        Guid userId,
        Guid jobId,
        string? startRequestKey,
        CancellationToken cancellationToken = default)
    {
        var job = await repository.FindJobByIdAsync(jobId, includeExercises: true, cancellationToken);
        if (job is null)
        {
            return (DomainFailure)new NotFoundFailure(AiErrorCodes.ExerciseSetNotFound, "Exercise set not found.");
        }

        if (job.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(AiErrorCodes.ExerciseSetForbidden, "You do not have access to this exercise set.");
        }

        if (job.Status != GenerationJobStatus.Completed || job.Exercises.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "jobId",
                "Only validated and completed exercise sets can start a practice session.",
                AiErrorCodes.ExerciseSetInvalidState);
        }

        startRequestKey = string.IsNullOrWhiteSpace(startRequestKey) ? null : startRequestKey.Trim();
        if (startRequestKey?.Length > AiLimits.RequestIdMaxLength)
            return (DomainFailure)ValidationFailure.ForField("startRequestKey", "Start request key is too long.");

        // Content owns the session. Replaying a lost response must address the same record.
        var key = Encoding.UTF8.GetBytes($"private-practice:v1:{userId:N}:{jobId:N}:{startRequestKey}");
        var stableId = new Guid(SHA256.HashData(key).AsSpan(0, 16));
        if (job.StartedSessionId.HasValue &&
            string.Equals(job.StartRequestKey, startRequestKey, StringComparison.Ordinal))
        {
            return new StartExerciseSetResponse(
                job.Id,
                job.StartedSessionId.Value,
                job.Exercises.Count,
                ReusedExistingSession: true);
        }

        var ordered = job.Exercises.OrderBy(e => e.Position).ToArray();
        var specs = ordered.Select(e => new PrivateExerciseItemSpec(
            e.Id,
            job.TargetLanguage,
            job.InstructionLocale,
            job.LevelCode,
            e.ExerciseType,
            e.Difficulty,
            e.AccentPolicy,
            e.Direction,
            e.Topic,
            e.Prompt,
            e.Hint,
            e.Explanation,
            e.PayloadJson,
            e.AnswerKeyJson)).ToArray();

        var sessionId = await sessionLauncher.StartPrivateSessionAsync(
            new StartPrivatePracticeSessionCommand(
                userId,
                job.TargetLanguage,
                Mode: "ai-personal",
                specs,
                stableId),
            cancellationToken);

        job.RecordStartedSession(sessionId, startRequestKey);
        await repository.SaveChangesAsync(cancellationToken);

        return new StartExerciseSetResponse(
            job.Id,
            sessionId,
            ordered.Length,
            ReusedExistingSession: false);
    }
}
