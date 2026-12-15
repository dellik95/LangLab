using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Vocabulary.Lookup;

public interface ILexemeLookupRepository
{
    Task<PublishedLookupLesson?> GetPublishedLessonAsync(Guid lessonId, LanguageCode language, CancellationToken cancellationToken);
    Task<IReadOnlyList<Lexeme>> SearchLexemesAsync(LanguageCode targetLanguage, string? query, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(LessonLexeme Link, Lexeme Lexeme)>> GetLessonLexemesAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserWord>> GetUserWordsAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default);
}
