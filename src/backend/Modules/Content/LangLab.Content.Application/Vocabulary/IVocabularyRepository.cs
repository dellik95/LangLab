using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Vocabulary;

public interface IVocabularyRepository
{
    // Courses & Enrollments
    Task<Course?> FindPublishedCourseByIdWithGraphAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Course>> GetPublishedCoursesWithGraphByLanguageAsync(LanguageCode targetLanguage, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CourseEnrollment>> GetUserEnrollmentsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<CourseEnrollment?> FindEnrollmentAsync(Guid userId, Guid courseId, CancellationToken cancellationToken = default);
    Task AddEnrollmentAsync(CourseEnrollment enrollment, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LessonProgress>> GetUserLessonProgressesAsync(Guid userId, IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken = default);

    // Lexemes & LessonLexemes
    Task<IReadOnlyList<Lexeme>> SearchLexemesAsync(LanguageCode targetLanguage, string? query, int limit, CancellationToken cancellationToken = default);
    Task<Lexeme?> FindLexemeByIdAsync(Guid lexemeId, CancellationToken cancellationToken = default);
    Task<Lexeme?> FindLexemeByNormalizedAsync(LanguageCode targetLanguage, string normalizedLemma, string partOfSpeech, CancellationToken cancellationToken = default);
    Task AddLexemeAsync(Lexeme lexeme, CancellationToken cancellationToken = default);
    Task<bool> IsPublishedLessonAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<bool> LessonExistsAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(LessonLexeme Link, Lexeme Lexeme)>> GetLessonLexemesAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, int>> GetLexemeCountsByLessonIdsAsync(IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken = default);
    Task ReplaceLessonLexemesAsync(Guid lessonId, IReadOnlyList<(Guid LexemeId, string ContextExample)> items, CancellationToken cancellationToken = default);

    // Personal Dictionary & FSRS-5 Reviews
    Task<IReadOnlyList<UserWord>> GetUserWordsAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default);
    Task<UserWord?> FindUserWordByIdAsync(Guid userWordId, CancellationToken cancellationToken = default);
    Task<UserWord?> FindUserWordByLexemeAsync(Guid userId, Guid lexemeId, CancellationToken cancellationToken = default);
    Task AddUserWordAsync(UserWord word, CancellationToken cancellationToken = default);
    Task RemoveUserWordAsync(UserWord word, CancellationToken cancellationToken = default);
    Task<WordReviewEvent?> FindReviewEventByRequestIdAsync(Guid userId, string requestId, CancellationToken cancellationToken = default);
    Task AddReviewEventAsync(WordReviewEvent reviewEvent, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
