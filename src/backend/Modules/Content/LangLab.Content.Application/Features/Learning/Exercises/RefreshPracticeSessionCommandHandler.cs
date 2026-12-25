using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Learning.Exercises.PracticeSessionMapping;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class RefreshPracticeSessionCommandHandler(
    IExerciseRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<ExerciseSessionDto>> HandleAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var session = await repository.FindSessionByIdWithDetailsAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.SessionNotFound, "Practice session not found.");
        }

        if (session.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.SessionForbidden, "You do not have access to this practice session.");
        }

        var prev = session.Status;
        session.MarkAbandonedIfExpired(_timeProvider.GetUtcNow());
        if (session.Status != prev)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        return MapSessionDto(session);
    }
}
