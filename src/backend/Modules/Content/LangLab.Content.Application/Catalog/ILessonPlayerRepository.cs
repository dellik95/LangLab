using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Catalog;

public interface ILessonPlayerRepository
{
    Task<Course?> FindPublishedCourseContainingLessonAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<Course?> FindPublishedCourseBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task<LessonProgress?> FindLessonProgressAsync(Guid userId, Guid lessonId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> FindCompletedLessonIdsForCourseAsync(Guid userId, Guid courseId, CancellationToken cancellationToken = default);
    Task<LessonProgress> UpsertLessonProgressAsync(
        Guid userId,
        Guid lessonId,
        int progressPercent,
        bool isCompleted,
        string stateJson,
        DateTimeOffset nowUtc,
        string? lastSectionId = null,
        bool resetTrainer = false,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<(string EntityType, Guid EntityId, string Field), string>> FindLocalizedTextsAsync(
        IReadOnlyCollection<Guid> entityIds,
        string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<(string EntityType, Guid EntityId, string Field), string>>(
            new Dictionary<(string EntityType, Guid EntityId, string Field), string>());
}
