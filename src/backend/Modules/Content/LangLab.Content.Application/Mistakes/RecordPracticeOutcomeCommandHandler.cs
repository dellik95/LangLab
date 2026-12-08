using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Mistakes;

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
        var existing = await mistakeRepository.FindAsync(
            userId,
            targetLanguage,
            MistakeSourceType.PracticeExercise,
            exerciseId,
            cancellationToken);

        if (!isCorrect)
        {
            if (existing is null)
            {
                await mistakeRepository.AddAsync(
                    UserMistake.Create(
                        userId,
                        targetLanguage,
                        MistakeSourceType.PracticeExercise,
                        exerciseId,
                        promptPreview,
                        expectedAnswer,
                        submittedAnswer,
                        nowUtc),
                    cancellationToken);
            }
            else
            {
                existing.RecordMistake(promptPreview, expectedAnswer, submittedAnswer, nowUtc);
            }

            await mistakeRepository.SaveChangesAsync(cancellationToken);
        }
        else if (existing is { IsActive: true })
        {
            existing.RecordCorrectReview(nowUtc);
            await mistakeRepository.SaveChangesAsync(cancellationToken);
        }
    }
}
