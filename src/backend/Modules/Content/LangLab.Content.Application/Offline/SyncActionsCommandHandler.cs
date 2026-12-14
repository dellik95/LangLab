using System.Security.Cryptography;
using System.Text.Json;
using LangLab.Content.Domain.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Offline;
using static LangLab.Content.Application.Offline.OfflineSyncRules;

namespace LangLab.Content.Application.Offline;

public sealed class SyncActionsCommandHandler(
    IOfflineSyncRepository repository,
    IClock clock)
{
    public async Task<Outcome<OfflineSyncBatchResponse>> HandleAsync(
        Guid userId,
        bool hasAllLevelsEntitlement,
        OfflineSyncBatchRequest request,
        CancellationToken ct = default)
    {
        if (request.Actions is null || request.Actions.Count == 0)
        {
            return new OfflineSyncBatchResponse(0, 0, 0, []);
        }

        if (request.Actions.Count > ContentLimits.OfflineBatchMaxSize)
        {
            return (DomainFailure)ValidationFailure.ForField("actions", $"Maximum {ContentLimits.OfflineBatchMaxSize} offline sync actions per batch.");
        }

        var results = new List<OfflineSyncItemResultDto>(request.Actions.Count);
        foreach (var action in request.Actions)
        {
            var id = action?.ClientEventId?.Trim() ?? string.Empty;
            if (action is null || id.Length is < ContentLimits.OfflineEventIdMinLength or > ContentLimits.EventIdMaxLength ||
                action.Kind is not OfflineActionKinds.LessonProgress || action.OccurredAtUtc == default ||
                action.StateJson?.Length > ContentLimits.MaxProgressStateJsonLength ||
                action.LastSectionId?.Length > ContentLimits.LastSectionIdMaxLength)
            {
                results.Add(new(id, action?.LessonId ?? Guid.Empty, nameof(OfflineActionStatus.Invalid), "Invalid offline lesson action."));
                continue;
            }

            var result = await ApplyAsync(userId, hasAllLevelsEntitlement, action with { ClientEventId = id }, ct);
            if (result is null)
            {
                return (DomainFailure)new ConflictFailure(ContentErrorCodes.OfflineConcurrent, "Retry this batch with the same event ids.");
            }
            results.Add(result);
        }

        var applied = results.Count(r => r.Status == nameof(OfflineActionStatus.Applied));
        var duplicates = results.Count(r => r.Status == nameof(OfflineActionStatus.Duplicate));
        return new OfflineSyncBatchResponse(applied, duplicates, results.Count - applied - duplicates, results);
    }

    private async Task<OfflineSyncItemResultDto?> ApplyAsync(
        Guid userId, bool allLevels, OfflineSyncActionItem action, CancellationToken ct)
    {
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(action)));
        var id = action.ClientEventId;
        var lessonId = action.LessonId;
        for (var attempt = 0; attempt < ContentLimits.ProgressWriteAttempts; attempt++)
        {
            var existing = await repository.FindSyncEventAsync(userId, id, ct);
            if (existing is not null)
            {
                if (existing.LessonId != lessonId || existing.Kind != action.Kind ||
                    (existing.PayloadHash is not null && existing.PayloadHash != hash))
                {
                    return new(id, lessonId, nameof(OfflineActionStatus.Conflict), "Event id reused with a different payload.");
                }

                return new(id, lessonId, existing.Status == nameof(OfflineActionStatus.Applied) ? nameof(OfflineActionStatus.Duplicate) : existing.Status, existing.Reason);
            }

            var result = await StageAsync(userId, allLevels, action, ct);
            var receipt = OfflineSyncEvent.Create(userId, id, lessonId, action.Kind, result.Status, result.Reason, clock.UtcNow, hash);
            await repository.AddSyncEventAsync(receipt, ct);
            if (await repository.TrySaveAsync(ct)) return result;
        }

        return null;
    }

    private async Task<OfflineSyncItemResultDto> StageAsync(
        Guid userId, bool allLevels, OfflineSyncActionItem action, CancellationToken ct)
    {
        var id = action.ClientEventId;
        var lessonId = action.LessonId;
        var lesson = await repository.GetLessonCheckInfoAsync(lessonId, ct);
        if (lesson is null || !lesson.IsPublished)
            return new(id, lessonId, nameof(OfflineActionStatus.Invalid), "Lesson not found or unpublished.");
        if (!HasCourseLevelAccess(lesson.CourseLevelCode, allLevels))
            return new(id, lessonId, nameof(OfflineActionStatus.RevokedAccess), "Entitlement for this course level is no longer active.");
        if (action.ExpectedRevisionNumber != 0 && action.ExpectedRevisionNumber != lesson.CurrentRevisionNumber)
            return new(id, lessonId, nameof(OfflineActionStatus.StaleRevision), "Download the current lesson revision.");

        var failure = await repository.StageProgressAsync(userId, action, ct);
        return failure is { } error
            ? new(id, lessonId, nameof(OfflineActionStatus.Conflict), error.GetMessage())
            : new(id, lessonId, nameof(OfflineActionStatus.Applied), null);
    }
}
