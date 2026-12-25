using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class CheckSingleExerciseCommandHandler(
    IExerciseRepository repository,
    ExerciseGradingService gradingService)
{
    public async Task<Outcome<GradeResultDto>> HandleAsync(
        Guid exerciseId,
        CheckExerciseRequest request,
        CancellationToken cancellationToken = default)
    {
        var exercise = await repository.FindByIdWithDetailsAsync(exerciseId, cancellationToken);
        if (exercise is null || exercise.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "Exercise not found.");
        }

        if (request.ExerciseVersion != exercise.Version)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.ExerciseVersionConflict,
                "Exercise version is outdated. Reload the latest version before submitting.");
        }

        return gradingService.Grade(
            exercise.Type,
            exercise.TargetLanguage.Value,
            exercise.AccentPolicy,
            exercise.Direction,
            exercise.AnswerKeyJson,
            exercise.Explanation,
            request.Answer,
            request.UsedHint);
    }
}
