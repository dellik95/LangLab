using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Mistakes;

public sealed class RecordSrsOutcomeCommandHandler(IMistakeRepository mistakeRepository)
{
    public async Task HandleAsync(
        Guid userId,
        LanguageCode targetLanguage,
        Guid userWordId,
        string lemma,
        string translation,
        bool failed,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var existing = await mistakeRepository.FindAsync(
            userId,
            targetLanguage,
            MistakeSourceType.SrsCard,
            userWordId,
            cancellationToken);

        if (failed)
        {
            if (existing is null)
            {
                await mistakeRepository.AddAsync(
                    UserMistake.Create(
                        userId,
                        targetLanguage,
                        MistakeSourceType.SrsCard,
                        userWordId,
                        lemma,
                        translation,
                        submittedAnswer: null,
                        nowUtc),
                    cancellationToken);
            }
            else
            {
                existing.RecordMistake(lemma, translation, submittedAnswer: null, nowUtc);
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
