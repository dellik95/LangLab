using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Vocabulary.Lookup;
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

    public Task<Lexeme?> FindLexemeAsync(LanguageCode language, string normalizedTerm, string locale, Guid? lessonId, CancellationToken ct) =>
        dbContext.Lexemes.AsNoTracking()
            .Where(x => x.TargetLanguage == language && x.NormalizedLemma == normalizedTerm &&
                x.Translations.Any(t => t.InstructionLocale == locale))
            .OrderByDescending(x => x.LessonLinks.Any(link => link.LessonId == lessonId))
            .ThenBy(x => x.Id)
            .Include(x => x.Translations.Where(t => t.InstructionLocale == locale))
            .Include(x => x.LessonLinks.Where(link => link.LessonId == lessonId))
            .AsSplitQuery()
            .FirstOrDefaultAsync(ct);

    public Task<UserWord?> FindWordAsync(Guid userId, LanguageCode language, string normalizedTerm, string locale, CancellationToken ct) =>
        dbContext.UserWords.AsNoTracking()
            .Where(x => x.UserId == userId && x.TargetLanguage == language &&
                x.InstructionLocale == locale && x.NormalizedLemma == normalizedTerm)
            .OrderByDescending(x => x.UpdatedAtUtc).ThenBy(x => x.Id)
            .FirstOrDefaultAsync(ct);
}
