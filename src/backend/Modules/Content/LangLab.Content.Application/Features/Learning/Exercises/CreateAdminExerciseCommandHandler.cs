using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Learning.Exercises.AdminExercisesRules;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class CreateAdminExerciseCommandHandler(IExerciseRepository repository)
{
    public async Task<Outcome<AdminExerciseDto>> HandleAsync(
        CreateAdminExerciseRequest request,
        CancellationToken cancellationToken = default)
    {
        var langOutcome = LanguageCode.Create(request.TargetLanguage);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            return langFailure;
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

        var createOutcome = Exercise.Create(
            (LanguageCode)langOutcome.Value,
            request.InstructionLocale,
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
            request.Direction,
            sourceKey: null,
            options: request.Options);

        if (createOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var exercise = (Exercise)createOutcome.Value;
        await repository.AddExerciseAsync(exercise, cancellationToken);
        if (request.LessonIds is { Count: > 0 })
        {
            await repository.AddLessonLinksAsync(exercise.Id, request.LessonIds, cancellationToken);
        }

        await repository.SaveChangesAsync(cancellationToken);

        var saved = await repository.FindByIdWithDetailsAsync(exercise.Id, cancellationToken) ?? exercise;
        return MapAdminDto(saved);
    }
}
