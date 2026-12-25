using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Reviews;

public interface IVocabularyReviewRepository
{
    Task<IReadOnlyList<UserWord>> GetUserWordsAsync(Guid userId, LanguageCode targetLanguage, string locale, CancellationToken cancellationToken = default);
    Task<UserWord?> FindUserWordByIdAsync(Guid userWordId, CancellationToken cancellationToken = default);
    Task<WordReviewEvent?> FindReviewEventByRequestIdAsync(Guid userId, string requestId, CancellationToken cancellationToken = default);
    Task AddReviewEventAsync(WordReviewEvent reviewEvent, CancellationToken cancellationToken = default);
    Task<bool> TrySaveReviewAsync(CancellationToken ct);
}
