using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Offline;

namespace LangLab.Content.Application.Features.Learning.Offline;

public interface IOfflineSyncRepository
{
    Task<OfflineCourseSourceData?> LoadCourseForManifestAsync(Guid courseId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, Guid>> LoadTrainerGenerationsAsync(Guid userId, Guid[] lessonIds, CancellationToken ct);
    Task<IReadOnlyList<OfflineSyncEvent>> LoadSyncEventsAsync(Guid userId, string[] eventIds, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, OfflineLessonCheckInfo>> LoadLessonChecksAsync(Guid[] lessonIds, CancellationToken ct);
    Task<DomainFailure?> StageProgressAsync(Guid userId, OfflineSyncActionItem action, CancellationToken ct);
    Task AddSyncEventAsync(OfflineSyncEvent syncEvent, CancellationToken ct);
    Task<bool> TrySaveAsync(CancellationToken ct);
}
