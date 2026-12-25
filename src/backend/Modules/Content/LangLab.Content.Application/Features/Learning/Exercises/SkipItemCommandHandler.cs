using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Features.Learning.Exercises.PracticeSessionMapping;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class SkipItemCommandHandler(
    IExerciseRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<SkipSessionItemResponse>> HandleAsync(
        Guid userId,
        Guid sessionId,
        SkipSessionItemRequest request,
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

        if (session.Status != ExerciseSessionStatus.InProgress)
        {
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.SessionAlreadyCompleted, "This practice session is no longer active.");
        }

        var item = session.Items.SingleOrDefault(i => i.Id == request.SessionItemId);
        if (item is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "Session item not found.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        item.MarkSkipped();
        session.Touch(nowUtc);
        await repository.SaveChangesAsync(cancellationToken);

        var ordered = session.Items.OrderBy(i => i.Position).ToArray();
        var answered = ordered.Count(i => i.IsAnswered);
        var nextIndex = FindNextUnansweredIndex(ordered);

        return new SkipSessionItemResponse(
            session.Id,
            item.Id,
            answered,
            session.TotalItems,
            nextIndex,
            answered >= session.TotalItems);
    }
}
