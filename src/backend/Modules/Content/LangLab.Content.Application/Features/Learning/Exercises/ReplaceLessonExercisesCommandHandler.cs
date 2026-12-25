using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class ReplaceLessonExercisesCommandHandler(IExerciseRepository repository)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid lessonId,
        ReplaceLessonExercisesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await repository.LessonExistsAsync(lessonId, cancellationToken))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var uniqueIds = request.ExerciseIds.Distinct().ToArray();
        if (uniqueIds.Length > 0)
        {
            var existing = await repository.GetByIdsWithDetailsAsync(uniqueIds, cancellationToken);
            if (existing.Count != uniqueIds.Length)
            {
                return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "One or more exercises were not found.");
            }
        }

        await repository.ReplaceLessonLinksAsync(lessonId, uniqueIds, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return Success.Value;
    }
}
