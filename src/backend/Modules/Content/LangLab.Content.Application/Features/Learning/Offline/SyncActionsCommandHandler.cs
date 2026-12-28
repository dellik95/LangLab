using System.Security.Cryptography;
using System.Text.Json;
using LangLab.Content.Domain.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Offline;
using static LangLab.Content.Application.Features.Learning.Offline.OfflineSyncRules;

namespace LangLab.Content.Application.Features.Learning.Offline;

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

        var actions = request.Actions.Select(action => action is null ? null :
            action with { ClientEventId = action.ClientEventId?.Trim() ?? string.Empty }).ToArray();
        var valid = actions.OfType<OfflineSyncActionItem>().Where(IsValid).ToArray();
        var ids = valid.Select(a => a.ClientEventId).Distinct(StringComparer.Ordinal).ToArray();
        var receipts = new Dictionary<string, OfflineSyncEvent>(StringComparer.Ordinal);
        if (ids.Length > 0)
        {
            foreach (var receipt in await repository.LoadSyncEventsAsync(userId, ids, ct))
                receipts.Add(receipt.ClientEventId, receipt);
        }

        var lessonIds = valid.Where(a => !receipts.ContainsKey(a.ClientEventId))
            .Select(a => a.LessonId).Distinct().ToArray();
        var lessons = lessonIds.Length == 0 ? null : await repository.LoadLessonChecksAsync(lessonIds, ct);

        var results = new List<OfflineSyncItemResultDto>(actions.Length);
        foreach (var action in actions)
        {
            if (action is null || !IsValid(action))
            {
                results.Add(new(action?.ClientEventId ?? string.Empty, action?.LessonId ?? Guid.Empty,
                    nameof(OfflineActionStatus.Invalid), "Invalid offline lesson action."));
                continue;
            }

            var result = await ApplyAsync(userId, hasAllLevelsEntitlement, action, receipts,
                lessons?.GetValueOrDefault(action.LessonId), ct);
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

    private static bool IsValid(OfflineSyncActionItem action) =>
        action.ClientEventId.Length is >= ContentLimits.OfflineEventIdMinLength and <= ContentLimits.EventIdMaxLength &&
        action.Kind is OfflineActionKinds.LessonProgress && action.OccurredAtUtc != default &&
        action.StateJson?.Length is not > ContentLimits.MaxProgressStateJsonLength &&
        action.LastSectionId?.Length is not > ContentLimits.LastSectionIdMaxLength;

    private async Task<OfflineSyncItemResultDto?> ApplyAsync(
        Guid userId, bool allLevels, OfflineSyncActionItem action,
        Dictionary<string, OfflineSyncEvent> receipts, OfflineLessonCheckInfo? lesson, CancellationToken ct)
    {
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(action)));
        var id = action.ClientEventId;
        var lessonId = action.LessonId;
        for (var attempt = 0; attempt < ContentLimits.ProgressWriteAttempts; attempt++)
        {
            if (attempt > 0)
            {
                // A competing request may have committed after the batch snapshot.
                var winner = (await repository.LoadSyncEventsAsync(userId, [id], ct)).SingleOrDefault();
                if (winner is not null) receipts[id] = winner;
                else lesson = (await repository.LoadLessonChecksAsync([lessonId], ct)).GetValueOrDefault(lessonId);
            }

            var existing = receipts.GetValueOrDefault(id);
            if (existing is not null)
            {
                if (existing.LessonId != lessonId || existing.Kind != action.Kind ||
                    (existing.PayloadHash is not null && existing.PayloadHash != hash))
                {
                    return new(id, lessonId, nameof(OfflineActionStatus.Conflict), "Event id reused with a different payload.");
                }

                return new(id, lessonId, existing.Status == nameof(OfflineActionStatus.Applied) ? nameof(OfflineActionStatus.Duplicate) : existing.Status, existing.Reason);
            }

            var result = await StageAsync(userId, allLevels, action, lesson, ct);
            var receipt = OfflineSyncEvent.Create(userId, id, lessonId, action.Kind, result.Status, result.Reason, clock.UtcNow, hash);
            await repository.AddSyncEventAsync(receipt, ct);
            if (await repository.TrySaveAsync(ct))
            {
                receipts[id] = receipt;
                return result;
            }
        }

        return null;
    }

    private async Task<OfflineSyncItemResultDto> StageAsync(
        Guid userId, bool allLevels, OfflineSyncActionItem action, OfflineLessonCheckInfo? lesson, CancellationToken ct)
    {
        var id = action.ClientEventId;
        var lessonId = action.LessonId;
        if (lesson is null || !lesson.IsPublished)
            return new(id, lessonId, nameof(OfflineActionStatus.Invalid), "Lesson not found or unpublished.");
        if (!HasCourseLevelAccess(lesson.CourseLevelCode, allLevels))
            return new(id, lessonId, nameof(OfflineActionStatus.RevokedAccess), "Entitlement for this course level is no longer active.");
        if ((action.ExpectedRevisionNumber != 0 && action.ExpectedRevisionNumber != lesson.CurrentRevisionNumber) ||
            (action.ExpectedLessonVersion is { } version && version != lesson.LessonVersion))
            return new(id, lessonId, nameof(OfflineActionStatus.StaleRevision), "Download the current lesson revision.");

        var failure = await repository.StageProgressAsync(userId, action, ct);
        return failure is { } error
            ? new(id, lessonId, nameof(OfflineActionStatus.Conflict), error.GetMessage())
            : new(id, lessonId, nameof(OfflineActionStatus.Applied), null);
    }
}
