using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Mistakes;

public sealed class RecordPracticeOutcomeCommandHandler(IMistakeRepository mistakeRepository)
{
    public async Task HandleAsync(
        Guid userId,
        LanguageCode targetLanguage,
        Guid exerciseId,
        string promptPreview,
        string expectedAnswer,
        string? submittedAnswer,
        bool isCorrect,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var outcome = new MistakeOutcome(userId, targetLanguage, MistakeSourceType.PracticeExercise,
            exerciseId, promptPreview, expectedAnswer, submittedAnswer, Failed: !isCorrect);
        if (await outcome.StageAsync(mistakeRepository, nowUtc, cancellationToken))
            await mistakeRepository.SaveChangesAsync(cancellationToken);
    }
}
