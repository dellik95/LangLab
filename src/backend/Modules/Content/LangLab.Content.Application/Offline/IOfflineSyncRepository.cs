using LangLab.Content.Domain.Offline;

namespace LangLab.Content.Application.Offline;

public interface IOfflineSyncRepository
{
    Task<OfflineCourseSourceData?> LoadCourseForManifestAsync(Guid courseId, CancellationToken ct);
    Task<OfflineSyncEvent?> FindSyncEventAsync(Guid userId, string clientEventId, CancellationToken ct);
    Task<OfflineLessonCheckInfo?> GetLessonCheckInfoAsync(Guid lessonId, CancellationToken ct);
    Task ApplyLessonProgressAsync(Guid userId, Guid lessonId, int progressPercent, bool isCompleted, int activeDurationSec, DateTimeOffset nowUtc, string? stateJson, string? lastSectionId, bool resetTrainer, CancellationToken ct);
    Task AddSyncEventAsync(OfflineSyncEvent syncEvent, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
