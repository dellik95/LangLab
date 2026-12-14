using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Exercises;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class ExerciseRepository(ContentDbContext dbContext) : IExerciseRepository
{
    public Task<Exercise?> FindByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Exercises
            .Include(e => e.Options)
            .Include(e => e.LessonLinks)
            .SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Exercise>> GetPublishedExercisesAsync(
        LanguageCode targetLanguage,
        Guid? lessonId = null,
        string? courseSlug = null,
        ExerciseType? type = null,
        string? levelCode = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Exercises
            .AsNoTracking()
            .Include(e => e.Options)
            .Where(e => e.TargetLanguage == targetLanguage && e.Status == PublicationStatus.Published);

        if (type.HasValue)
        {
            query = query.Where(e => e.Type == type.Value);
        }

        if (!string.IsNullOrWhiteSpace(levelCode))
        {
            var lvl = levelCode.Trim().ToUpperInvariant();
            query = query.Where(e => e.LevelCode == lvl);
        }

        if (lessonId.HasValue)
        {
            var linkedIds = await dbContext.LessonExercises
                .AsNoTracking()
                .Where(le => le.LessonId == lessonId.Value)
                .OrderBy(le => le.Position)
                .Select(le => le.ExerciseId)
                .ToListAsync(cancellationToken);

            if (linkedIds.Count == 0)
            {
                return [];
            }

            var matched = await query
                .Where(e => linkedIds.Contains(e.Id))
                .ToListAsync(cancellationToken);

            var orderMap = linkedIds
                .Select((id, idx) => (id, idx))
                .ToDictionary(x => x.id, x => x.idx);

            return matched.OrderBy(e => orderMap[e.Id]).ToArray();
        }

        if (!string.IsNullOrWhiteSpace(courseSlug))
        {
            var slug = courseSlug.Trim();
            var courseLessonIds = await (
                from lesson in dbContext.Lessons.AsNoTracking()
                join module in dbContext.Modules.AsNoTracking() on lesson.ModuleId equals module.Id
                join course in dbContext.Courses.AsNoTracking() on module.CourseId equals course.Id
                where course.Slug == slug &&
                      course.Status == PublicationStatus.Published &&
                      module.Status == PublicationStatus.Published &&
                      lesson.Status == PublicationStatus.Published
                select lesson.Id).ToListAsync(cancellationToken);

            if (courseLessonIds.Count > 0)
            {
                var courseExerciseIds = await dbContext.LessonExercises
                    .AsNoTracking()
                    .Where(le => courseLessonIds.Contains(le.LessonId))
                    .Select(le => le.ExerciseId)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                if (courseExerciseIds.Count > 0)
                {
                    query = query.Where(e => courseExerciseIds.Contains(e.Id));
                }
            }
        }

        return await query
            .OrderBy(e => e.LevelCode)
            .ThenBy(e => e.Topic)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Exercise>> GetByIdsWithDetailsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await dbContext.Exercises
            .Include(e => e.Options)
            .Include(e => e.LessonLinks)
            .Where(e => ids.Contains(e.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<Exercise> Items, int TotalCount)> SearchAdminAsync(
        AdminExerciseSearchQuery query,
        CancellationToken cancellationToken = default)
    {
        var q = dbContext.Exercises
            .AsNoTracking()
            .Include(e => e.Options)
            .Include(e => e.LessonLinks)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToUpperInvariant();
            q = q.Where(e =>
                e.Prompt.ToUpper().Contains(term) ||
                e.Topic.ToUpper().Contains(term) ||
                e.Explanation.ToUpper().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(query.TargetLanguage))
        {
            var lang = LanguageCode.FromTrusted(query.TargetLanguage.Trim().ToLowerInvariant());
            q = q.Where(e => e.TargetLanguage == lang);
        }

        if (!string.IsNullOrWhiteSpace(query.LevelCode))
        {
            var lvl = query.LevelCode.Trim().ToUpperInvariant();
            q = q.Where(e => e.LevelCode == lvl);
        }

        if (query.Type.HasValue)
        {
            q = q.Where(e => e.Type == query.Type.Value);
        }

        if (query.Status.HasValue)
        {
            q = q.Where(e => e.Status == query.Status.Value);
        }

        var totalCount = await q.CountAsync(cancellationToken);
        var skip = (query.Page - 1) * query.PageSize;
        var items = await q
            .OrderByDescending(e => e.UpdatedAtUtc)
            .ThenBy(e => e.LevelCode)
            .Skip(skip)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task AddExerciseAsync(Exercise exercise, CancellationToken cancellationToken = default)
    {
        dbContext.Exercises.Add(exercise);
        return Task.CompletedTask;
    }

    public Task<bool> LessonExistsAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
        dbContext.Lessons.AsNoTracking().AnyAsync(l => l.Id == lessonId, cancellationToken);

    public async Task ReplaceLessonLinksAsync(
        Guid lessonId,
        IReadOnlyList<Guid> exerciseIds,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.LessonExercises
            .Where(le => le.LessonId == lessonId)
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
        {
            dbContext.LessonExercises.RemoveRange(existing);
        }

        for (var i = 0; i < exerciseIds.Count; i++)
        {
            dbContext.LessonExercises.Add(LessonExercise.Create(lessonId, exerciseIds[i], i + 1));
        }
    }

    public async Task AddLessonLinksAsync(
        Guid exerciseId,
        IReadOnlyList<Guid> lessonIds,
        CancellationToken cancellationToken = default)
    {
        foreach (var lessonId in lessonIds.Distinct())
        {
            var alreadyLinked = await dbContext.LessonExercises
                .AnyAsync(le => le.LessonId == lessonId && le.ExerciseId == exerciseId, cancellationToken);
            if (!alreadyLinked)
            {
                var maxPos = await dbContext.LessonExercises
                    .Where(le => le.LessonId == lessonId)
                    .Select(le => (int?)le.Position)
                    .MaxAsync(cancellationToken) ?? 0;
                dbContext.LessonExercises.Add(LessonExercise.Create(lessonId, exerciseId, maxPos + 1));
            }
        }
    }

    public Task<ExerciseSession?> FindSessionByIdWithDetailsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default) =>
        dbContext.ExerciseSessions
            .Include(s => s.Items)
            .Include(s => s.Attempts)
            .SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken);

    public async Task<IReadOnlyList<ExerciseSession>> GetUserSessionsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        int limit,
        CancellationToken cancellationToken = default) =>
        await dbContext.ExerciseSessions
            .Include(s => s.Items)
            .Where(s => s.UserId == userId && s.TargetLanguage == targetLanguage)
            .OrderByDescending(s => s.LastActivityAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task<int> GetCompletedSessionsCountSinceAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken = default) =>
        dbContext.ExerciseSessions
            .AsNoTracking()
            .CountAsync(
                s => s.UserId == userId &&
                     s.TargetLanguage == targetLanguage &&
                     s.Status == ExerciseSessionStatus.Completed &&
                     s.CompletedAtUtc >= sinceUtc,
                cancellationToken);

    public Task AddSessionAsync(ExerciseSession session, CancellationToken cancellationToken = default)
    {
        dbContext.ExerciseSessions.Add(session);
        return Task.CompletedTask;
    }

    public Task<ExerciseAttempt?> FindAttemptByRequestIdAsync(
        Guid sessionId,
        string requestId,
        CancellationToken cancellationToken = default) =>
        dbContext.ExerciseAttempts
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.SessionId == sessionId && a.RequestId == requestId, cancellationToken);

    public Task AddAttemptAsync(ExerciseAttempt attempt, CancellationToken cancellationToken = default)
    {
        dbContext.ExerciseAttempts.Add(attempt);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public async Task CreatePrivateSessionOnceAsync(ExerciseSession session, CancellationToken ct)
    {
        await AddSessionAsync(session, ct);
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            dbContext.ChangeTracker.Clear();
            if ((await FindSessionByIdWithDetailsAsync(session.Id, ct))?.UserId != session.UserId) throw;
        }
    }
}
