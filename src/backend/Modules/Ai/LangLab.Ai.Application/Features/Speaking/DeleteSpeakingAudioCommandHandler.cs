using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Speaking.SpeechAttemptMapping;

namespace LangLab.Ai.Application.Features.Speaking;

public sealed class DeleteSpeakingAudioCommandHandler(
    ISpeechAttemptRepository repository,
    IClock clock)
{
    public async Task<Outcome<SpeechAttemptDto>> HandleAsync(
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
                "You do not have access to this speech attempt.");
        }

        var nowUtc = clock.UtcNow;
        attempt.DeleteAudio(nowUtc);
        await repository.SaveChangesAsync(cancellationToken);

        return MapDto(attempt, nowUtc);
    }
}
