using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Mistakes;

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
        var outcome = new MistakeOutcome(userId, targetLanguage, MistakeSourceType.SrsCard,
            userWordId, lemma, translation, Submitted: null, Failed: failed);
        if (await outcome.StageAsync(mistakeRepository, nowUtc, cancellationToken))
            await mistakeRepository.SaveChangesAsync(cancellationToken);
    }
}
