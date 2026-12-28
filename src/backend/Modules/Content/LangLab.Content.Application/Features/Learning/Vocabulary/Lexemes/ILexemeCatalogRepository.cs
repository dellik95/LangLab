using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes;

public interface ILexemeCatalogRepository
{
    Task<IReadOnlyList<Lexeme>> SearchLexemesAsync(LanguageCode targetLanguage, string? query, int limit, CancellationToken cancellationToken = default);
    Task<Lexeme?> FindLexemeByNormalizedAsync(LanguageCode targetLanguage, string normalizedLemma, string partOfSpeech, CancellationToken cancellationToken = default);
    Task AddLexemeAsync(Lexeme lexeme, CancellationToken cancellationToken = default);
    Task<bool> LessonExistsAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(LessonLexeme Link, Lexeme Lexeme)>> GetLessonLexemesAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task ReplaceLessonLexemesAsync(Guid lessonId, IReadOnlyList<(Guid LexemeId, string ContextExample)> items, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserWord>> GetUserWordsAsync(Guid userId, LanguageCode targetLanguage, string locale, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
