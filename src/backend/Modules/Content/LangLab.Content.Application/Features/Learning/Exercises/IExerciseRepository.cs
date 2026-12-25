using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public interface IExerciseRepository
{
    Task<Exercise?> FindByIdWithDetailsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Exercise>> GetPublishedExercisesAsync(
        LanguageCode targetLanguage,
        Guid? lessonId = null,
        string? courseSlug = null,
        ExerciseType? type = null,
        string? levelCode = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Exercise>> GetByIdsWithDetailsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<Exercise> Items, int TotalCount)> SearchAdminAsync(
        AdminExerciseSearchQuery query,
        CancellationToken cancellationToken = default);

    Task AddExerciseAsync(Exercise exercise, CancellationToken cancellationToken = default);
    Task<bool> LessonExistsAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task ReplaceLessonLinksAsync(Guid lessonId, IReadOnlyList<Guid> exerciseIds, CancellationToken cancellationToken = default);
    Task AddLessonLinksAsync(Guid exerciseId, IReadOnlyList<Guid> lessonIds, CancellationToken cancellationToken = default);

    Task<ExerciseSession?> FindSessionByIdWithDetailsAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ExerciseSession>> GetUserSessionsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        int limit,
        CancellationToken cancellationToken = default);

    Task<int> GetCompletedSessionsCountSinceAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken = default);

    async Task CreatePrivateSessionOnceAsync(ExerciseSession session, CancellationToken ct)
    {
        await AddSessionAsync(session, ct);
        await SaveChangesAsync(ct);
    }

    Task AddSessionAsync(ExerciseSession session, CancellationToken cancellationToken = default);
    Task<ExerciseAttempt?> FindAttemptByRequestIdAsync(Guid sessionId, string requestId, CancellationToken cancellationToken = default);
    Task AddAttemptAsync(ExerciseAttempt attempt, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
