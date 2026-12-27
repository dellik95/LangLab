using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Decks;

public sealed class UpdateDeckCommandHandler(
    IVocabularyDeckRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<VocabularyDeckDto>> HandleAsync(
        Guid userId,
        Guid deckId,
        UpdateVocabularyDeckRequest request,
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
        var updatedOutcome = deck.Update(
            request.Title,
            request.Description,
            request.Icon,
            request.Color,
            request.IsPinned,
            nowUtc);

        if (updatedOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        await repository.SaveChangesAsync(cancellationToken);

        var words = await repository.GetUserWordsAsync(userId, deck.TargetLanguage, instructionLocale, cancellationToken);
        var wordsById = words.ToDictionary(w => w.Id);

        return VocabularyDeckMapping.MapDeckDto(deck, wordsById, nowUtc);
    }
}
