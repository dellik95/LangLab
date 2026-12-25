using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;

public interface IPersonalDictionaryRepository
{
    Task<IReadOnlyList<Lexeme>> SearchLexemesAsync(LanguageCode targetLanguage, string? query, int limit, CancellationToken cancellationToken = default);
    Task<Lexeme?> FindLexemeByIdAsync(Guid lexemeId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserWord>> GetUserWordsAsync(Guid userId, LanguageCode targetLanguage, string locale, CancellationToken cancellationToken = default);
    Task<UserWord?> FindUserWordByIdAsync(Guid userWordId, CancellationToken cancellationToken = default);
    Task<UserWord?> FindUserWordByLexemeAsync(Guid userId, Guid lexemeId, string locale, CancellationToken cancellationToken = default);
    Task AddUserWordAsync(UserWord word, CancellationToken cancellationToken = default);
    Task RemoveUserWordAsync(UserWord word, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
