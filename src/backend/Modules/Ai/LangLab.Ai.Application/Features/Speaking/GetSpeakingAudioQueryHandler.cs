using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Speaking;

public sealed class GetSpeakingAudioQueryHandler(
    ISpeechAttemptRepository repository,
    IClock clock)
{
    public async Task<Outcome<SpeechAudioPayload>> HandleAsync(
        Guid userId,
        Guid attemptId,
        CancellationToken cancellationToken = default)
    {
        var attempt = await repository.FindAttemptByIdAsync(attemptId, cancellationToken);
        if (attempt is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.SpeechAttemptNotFound,
                "Speech attempt was not found.");
        }

        if (attempt.OwnerUserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(
                AiErrorCodes.SpeechAttemptForbidden,
                "You do not have access to this audio recording.");
        }

        var nowUtc = clock.UtcNow;
        if (!attempt.HasActiveAudio(nowUtc))
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.SpeechAudioDeleted,
                "Audio recording has been deleted or expired.");
        }

        return new SpeechAudioPayload(attempt.AudioData!, attempt.AudioContentType ?? "audio/webm");
    }
}
