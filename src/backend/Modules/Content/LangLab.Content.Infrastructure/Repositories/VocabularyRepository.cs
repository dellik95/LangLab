using LangLab.Content.Application.Vocabulary.LearningPaths;
using LangLab.Content.Application.Vocabulary.Lexemes;
using LangLab.Content.Application.Vocabulary.Lookup;
using LangLab.Content.Application.Vocabulary.PersonalDictionary;
using LangLab.Content.Application.Vocabulary.Reviews;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Vocabulary;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class VocabularyRepository(ContentDbContext dbContext) : IVocabularyReviewRepository, ILexemeLookupRepository, ILexemeCatalogRepository, IPersonalDictionaryRepository, ILearningPathRepository
{
    public Task<Course?> FindPublishedCourseByIdWithGraphAsync(
        Guid courseId,
        CancellationToken cancellationToken = default) =>
        dbContext.Courses
            .AsNoTracking()
            .Where(c => c.Id == courseId && c.Status == PublicationStatus.Published)
            .Include(c => c.Modules.Where(m => m.Status == PublicationStatus.Published))
                .ThenInclude(m => m.Lessons.Where(l => l.Status == PublicationStatus.Published))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Course>> GetPublishedCoursesWithGraphByLanguageAsync(
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        await dbContext.Courses
            .AsNoTracking()
            .Where(c => c.TargetLanguage == targetLanguage && c.Status == PublicationStatus.Published)
            .Include(c => c.Modules.Where(m => m.Status == PublicationStatus.Published))
                .ThenInclude(m => m.Lessons.Where(l => l.Status == PublicationStatus.Published))
            .OrderBy(c => c.LevelCode)
            .ThenBy(c => c.Title)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CourseEnrollment>> GetUserEnrollmentsAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await dbContext.CourseEnrollments
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.StartedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<CourseEnrollment?> FindEnrollmentAsync(
        Guid userId,
        Guid courseId,
        CancellationToken cancellationToken = default) =>
        dbContext.CourseEnrollments
            .SingleOrDefaultAsync(e => e.UserId == userId && e.CourseId == courseId, cancellationToken);

    public Task AddEnrollmentAsync(CourseEnrollment enrollment, CancellationToken cancellationToken = default)
    {
        dbContext.CourseEnrollments.Add(enrollment);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<LessonProgress>> GetUserLessonProgressesAsync(
        Guid userId,
        IReadOnlyCollection<Guid> lessonIds,
        CancellationToken cancellationToken = default)
    {
        if (lessonIds.Count == 0) return [];
        return await dbContext.LessonProgresses
            .AsNoTracking()
            .Where(p => p.UserId == userId && lessonIds.Contains(p.LessonId))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Lexeme>> SearchLexemesAsync(
        LanguageCode targetLanguage,
        string? query,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var q = dbContext.Lexemes
            .AsNoTracking()
            .Include(l => l.Translations)
            .Include(l => l.LessonLinks)
            .Where(l => l.TargetLanguage == targetLanguage);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToUpperInvariant();
            q = q.Where(l =>
                l.Lemma.ToUpper().Contains(term) ||
                l.NormalizedLemma.ToUpper().Contains(term) ||
                l.Translations.Any(t => t.Translation.ToUpper().Contains(term)));
        }

        return await q
            .OrderBy(l => l.LevelCode)
            .ThenBy(l => l.Lemma)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task<Lexeme?> FindLexemeByIdAsync(Guid lexemeId, CancellationToken cancellationToken = default) =>
        dbContext.Lexemes
            .Include(l => l.Translations)
            .Include(l => l.LessonLinks)
            .SingleOrDefaultAsync(l => l.Id == lexemeId, cancellationToken);

    public Task<Lexeme?> FindLexemeByNormalizedAsync(
        LanguageCode targetLanguage,
        string normalizedLemma,
        string partOfSpeech,
        CancellationToken cancellationToken = default) =>
        dbContext.Lexemes
            .Include(l => l.Translations)
            .SingleOrDefaultAsync(
                l => l.TargetLanguage == targetLanguage &&
                     l.NormalizedLemma == normalizedLemma &&
                     l.PartOfSpeech == partOfSpeech,
                cancellationToken);

    public Task AddLexemeAsync(Lexeme lexeme, CancellationToken cancellationToken = default)
    {
        dbContext.Lexemes.Add(lexeme);
        return Task.CompletedTask;
    }

    public Task<bool> IsPublishedLessonAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
        (from l in dbContext.Lessons.AsNoTracking()
         join m in dbContext.Modules.AsNoTracking() on l.ModuleId equals m.Id
         join c in dbContext.Courses.AsNoTracking() on m.CourseId equals c.Id
         where l.Id == lessonId &&
               l.Status == PublicationStatus.Published &&
               m.Status == PublicationStatus.Published &&
               c.Status == PublicationStatus.Published
         select l.Id).AnyAsync(cancellationToken);

    public Task<bool> LessonExistsAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
        dbContext.Lessons.AsNoTracking().AnyAsync(l => l.Id == lessonId, cancellationToken);

    public async Task<IReadOnlyList<(LessonLexeme Link, Lexeme Lexeme)>> GetLessonLexemesAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var links = await dbContext.LessonLexemes
            .AsNoTracking()
            .Where(ll => ll.LessonId == lessonId)
            .OrderBy(ll => ll.Position)
            .ToListAsync(cancellationToken);

        if (links.Count == 0) return [];

        var lexemeIds = links.Select(l => l.LexemeId).Distinct().ToArray();
        var lexemes = await dbContext.Lexemes
            .AsNoTracking()
            .Include(l => l.Translations)
            .Where(l => lexemeIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, cancellationToken);

        return links
            .Where(link => lexemes.ContainsKey(link.LexemeId))
            .Select(link => (link, lexemes[link.LexemeId]))
            .ToArray();
    }

    public async Task<IReadOnlyDictionary<Guid, int>> GetLexemeCountsByLessonIdsAsync(
        IReadOnlyCollection<Guid> lessonIds,
        CancellationToken cancellationToken = default)
    {
        if (lessonIds.Count == 0) return new Dictionary<Guid, int>();

        return await dbContext.LessonLexemes
            .AsNoTracking()
            .Where(ll => lessonIds.Contains(ll.LessonId))
            .GroupBy(ll => ll.LessonId)
            .Select(g => new { LessonId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.LessonId, x => x.Count, cancellationToken);
    }

    public async Task ReplaceLessonLexemesAsync(
        Guid lessonId,
        IReadOnlyList<(Guid LexemeId, string ContextExample)> items,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.LessonLexemes
            .Where(ll => ll.LessonId == lessonId)
            .ToListAsync(cancellationToken);
        if (existing.Count > 0)
        {
            dbContext.LessonLexemes.RemoveRange(existing);
        }

        for (var i = 0; i < items.Count; i++)
        {
            dbContext.LessonLexemes.Add(LessonLexeme.Create(lessonId, items[i].LexemeId, i + 1, items[i].ContextExample));
        }
    }

    public async Task<IReadOnlyList<UserWord>> GetUserWordsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        await dbContext.UserWords
            .AsNoTracking()
            .Include(w => w.ReviewState)
            .Where(w => w.UserId == userId && w.TargetLanguage == targetLanguage)
            .OrderByDescending(w => w.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<UserWord?> FindUserWordByIdAsync(Guid userWordId, CancellationToken cancellationToken = default) =>
        dbContext.UserWords
            .Include(w => w.ReviewState)
            .SingleOrDefaultAsync(w => w.Id == userWordId, cancellationToken);

    public Task<UserWord?> FindUserWordByLexemeAsync(Guid userId, Guid lexemeId, CancellationToken cancellationToken = default) =>
        dbContext.UserWords
            .Include(w => w.ReviewState)
            .SingleOrDefaultAsync(w => w.UserId == userId && w.LexemeId == lexemeId, cancellationToken);

    public Task AddUserWordAsync(UserWord word, CancellationToken cancellationToken = default)
    {
        dbContext.UserWords.Add(word);
        return Task.CompletedTask;
    }

    public Task RemoveUserWordAsync(UserWord word, CancellationToken cancellationToken = default)
    {
        dbContext.UserWords.Remove(word);
        return Task.CompletedTask;
    }

    public Task<WordReviewEvent?> FindReviewEventByRequestIdAsync(
        Guid userId,
        string requestId,
        CancellationToken cancellationToken = default) =>
        dbContext.WordReviewEvents
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.UserId == userId && e.RequestId == requestId, cancellationToken);

    public Task AddReviewEventAsync(WordReviewEvent reviewEvent, CancellationToken cancellationToken = default)
    {
        dbContext.WordReviewEvents.Add(reviewEvent);
        return Task.CompletedTask;
    }

    public async Task<bool> TrySaveReviewAsync(CancellationToken ct)
    {
        try
        {
            await dbContext.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException) { }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number)
            && ex.Entries.Any(e => e.Entity is WordReviewEvent or UserWordReviewState or UserMistake)) { }

        dbContext.ChangeTracker.Clear();
        return false;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
