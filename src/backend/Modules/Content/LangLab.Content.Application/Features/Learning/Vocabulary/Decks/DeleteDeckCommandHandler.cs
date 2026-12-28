using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Decks;

public sealed class DeleteDeckCommandHandler(IVocabularyDeckRepository repository)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid userId,
        Guid deckId,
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

        await repository.RemoveDeckAsync(deck, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return Success.Value;
    }
}
