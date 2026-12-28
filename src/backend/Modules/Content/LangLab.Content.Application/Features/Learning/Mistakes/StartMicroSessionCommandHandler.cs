using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Exercises;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Learning.Mistakes.SmartMistakesRules;

namespace LangLab.Content.Application.Features.Learning.Mistakes;

public sealed class StartMicroSessionCommandHandler(
    IMistakeRepository mistakeRepository,
    IExerciseRepository exerciseRepository,
    PracticeSessionCreator sessions,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<ExerciseSessionDto>> HandleAsync(
        Guid userId,
        string targetLanguageCode,
        int? maxItems = null,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var desiredCount = Math.Clamp(
            maxItems ?? MistakeLimits.MicroSessionMaxItems,
            1,
            MistakeLimits.MicroSessionMaxItems);

        var active = await mistakeRepository.GetActiveByUserAndLanguageAsync(
            userId,
            lang,
            limit: 40,
            cancellationToken);

        var practiceExerciseIds = active
            .Where(m => m.SourceType == MistakeSourceType.PracticeExercise)
            .Select(m => m.SourceId)
            .Distinct()
            .Take(desiredCount)
            .ToArray();

        if (practiceExerciseIds.Length == 0)
        {
            return (DomainFailure)new NotFoundFailure(
                ContentErrorCodes.MistakesNoActiveItems,
                "There are no active practice mistakes to review right now.");
        }

        var exercises = await exerciseRepository.GetByIdsWithDetailsAsync(practiceExerciseIds, cancellationToken);
        var orderedExercises = practiceExerciseIds
            .Select(id => exercises.FirstOrDefault(e => e.Id == id))
            .Where(e => e is not null)
            .Cast<Exercise>()
            .ToArray();

        if (orderedExercises.Length == 0)
        {
            return (DomainFailure)new NotFoundFailure(
                ContentErrorCodes.MistakesNoActiveItems,
                "No exercises found for your active mistake entries.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        return await sessions.CreateAsync(
            userId,
            lang,
            orderedExercises,
            mode: "mistakes-review",
            nowUtc,
            cancellationToken);
    }
}
