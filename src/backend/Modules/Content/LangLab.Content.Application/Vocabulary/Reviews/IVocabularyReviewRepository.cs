using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Vocabulary.Reviews;

public interface IVocabularyReviewRepository
{
    Task<IReadOnlyList<UserWord>> GetUserWordsAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default);
    Task<UserWord?> FindUserWordByIdAsync(Guid userWordId, CancellationToken cancellationToken = default);
    Task<WordReviewEvent?> FindReviewEventByRequestIdAsync(Guid userId, string requestId, CancellationToken cancellationToken = default);
    Task AddReviewEventAsync(WordReviewEvent reviewEvent, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
