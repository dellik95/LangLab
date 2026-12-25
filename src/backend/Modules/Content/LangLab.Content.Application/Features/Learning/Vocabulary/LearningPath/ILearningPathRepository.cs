using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.LearningPaths;

public interface ILearningPathRepository
{
    Task<Course?> FindPublishedCourseAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PathCourse>> GetPublishedPathsAsync(LanguageCode targetLanguage, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CourseEnrollment>> GetUserEnrollmentsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<CourseEnrollment?> FindEnrollmentAsync(Guid userId, Guid courseId, CancellationToken cancellationToken = default);
    Task AddEnrollmentAsync(CourseEnrollment enrollment, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PathProgress>> GetUserLessonProgressesAsync(Guid userId, IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken = default);
    Task<bool> IsPublishedLessonAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(LessonLexeme Link, Lexeme Lexeme)>> GetLessonLexemesAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, int>> GetLexemeCountsByLessonIdsAsync(IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserWord>> GetUserWordsAsync(Guid userId, LanguageCode targetLanguage, string locale, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
