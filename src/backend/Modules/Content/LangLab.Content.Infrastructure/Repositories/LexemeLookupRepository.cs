using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Vocabulary.Lookup;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class LexemeLookupRepository(ContentDbContext dbContext) : ILexemeLookupRepository
{
    public Task<PublishedLookupLesson?> GetPublishedLessonAsync(Guid lessonId, LanguageCode language, CancellationToken cancellationToken) =>
        (from lesson in dbContext.Lessons.AsNoTracking()
         join module in dbContext.Modules on lesson.ModuleId equals module.Id
         join course in dbContext.Courses on module.CourseId equals course.Id
         where lesson.Id == lessonId && lesson.Status == PublicationStatus.Published
            && module.Status == PublicationStatus.Published && course.Status == PublicationStatus.Published
            && course.TargetLanguage == language
         select new PublishedLookupLesson(lesson, course.InstructionLocale, course.LevelCode))
        .SingleOrDefaultAsync(cancellationToken);

    public Task<IReadOnlyList<Lexeme>> SearchLexemesAsync(
        LanguageCode targetLanguage,
        string? query,
        int limit,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.SearchLexemesAsync(dbContext, targetLanguage, query, limit, cancellationToken);

    public Task<IReadOnlyList<(LessonLexeme Link, Lexeme Lexeme)>> GetLessonLexemesAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.GetLessonLexemesAsync(dbContext, lessonId, cancellationToken);

    public Task<IReadOnlyList<UserWord>> GetUserWordsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.GetUserWordsAsync(dbContext, userId, targetLanguage, cancellationToken);
}
