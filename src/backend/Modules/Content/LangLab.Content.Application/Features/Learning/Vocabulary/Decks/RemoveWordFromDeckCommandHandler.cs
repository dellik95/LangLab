using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Decks;

public sealed class RemoveWordFromDeckCommandHandler(
    IVocabularyDeckRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<VocabularyDeckDto>> HandleAsync(
        Guid userId,
        Guid deckId,
        Guid wordId,
        string instructionLocale,
        CancellationToken cancellationToken = default)
    {
        var deck = await repository.FindDeckByIdAsync(deckId, cancellationToken);
        if (deck is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.VocabularyDeckNotFound, "Study module not found.");
        }

        if (deck.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.VocabularyDeckForbidden, "Study module belongs to another user.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        deck.RemoveWord(wordId, nowUtc);
        await repository.SaveChangesAsync(cancellationToken);

        var allWords = await repository.GetUserWordsAsync(userId, deck.TargetLanguage, instructionLocale, cancellationToken);
        return VocabularyDeckMapping.MapDeckDto(deck, allWords.ToDictionary(w => w.Id), nowUtc);
    }
}
