using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Offline;

namespace LangLab.Content.Application.Offline;

public interface IOfflineSyncRepository
{
    Task<OfflineCourseSourceData?> LoadCourseForManifestAsync(Guid courseId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, Guid>> LoadTrainerGenerationsAsync(Guid userId, Guid[] lessonIds, CancellationToken ct);
    Task<OfflineSyncEvent?> FindSyncEventAsync(Guid userId, string clientEventId, CancellationToken ct);
    Task<OfflineLessonCheckInfo?> GetLessonCheckInfoAsync(Guid lessonId, CancellationToken ct);
    Task<DomainFailure?> StageProgressAsync(Guid userId, OfflineSyncActionItem action, CancellationToken ct);
    Task AddSyncEventAsync(OfflineSyncEvent syncEvent, CancellationToken ct);
    Task<bool> TrySaveAsync(CancellationToken ct);
}
