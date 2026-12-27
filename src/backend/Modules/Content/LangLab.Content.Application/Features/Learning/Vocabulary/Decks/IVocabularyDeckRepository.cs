using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Decks;

public interface IVocabularyDeckRepository
{
    Task<IReadOnlyList<VocabularyDeck>> ListDecksAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default);

    Task<VocabularyDeck?> FindDeckByIdAsync(
        Guid deckId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserWord>> GetUserWordsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        string locale,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserWord>> FindUserWordsByIdsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> wordIds,
        CancellationToken cancellationToken = default);

    Task AddDeckAsync(VocabularyDeck deck, CancellationToken cancellationToken = default);
    Task RemoveDeckAsync(VocabularyDeck deck, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
