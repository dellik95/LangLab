using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Learning.Exercises.AdminExercisesRules;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class UpdateAdminExerciseCommandHandler(IExerciseRepository repository)
{
    public async Task<Outcome<AdminExerciseDto>> HandleAsync(
        Guid id,
        UpdateAdminExerciseRequest request,
        CancellationToken cancellationToken = default)
    {
        var exercise = await repository.FindByIdWithDetailsAsync(id, cancellationToken);
        if (exercise is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "Exercise not found.");
        }

        var levelOutcome = Level.Create(DefaultLocales.CefrScale, request.LevelCode);
        if (levelOutcome.Value is DomainFailure levelFailure)
        {
            return levelFailure;
        }

        var keyValidation = ValidateAnswerKeyForType(request.Type, request.AnswerKeyJson, request.Options);
        if (keyValidation is { } keyFailure)
        {
            return keyFailure;
        }

        var updateOutcome = exercise.Update(
            (Level)levelOutcome.Value,
            request.Type,
            request.Difficulty,
            request.AccentPolicy,
            request.Topic,
            request.Prompt,
            request.Hint,
            request.Explanation,
            request.PayloadJson,
            request.AnswerKeyJson,
            request.Status,
            request.ExpectedVersion,
            request.Direction,
            request.Options);

        if (updateOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        await repository.SaveChangesAsync(cancellationToken);
        return MapAdminDto(exercise);
    }
}
