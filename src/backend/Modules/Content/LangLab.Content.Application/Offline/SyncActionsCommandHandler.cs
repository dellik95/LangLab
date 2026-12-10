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

        if (request.Actions.Count > 100)
        {
            return (DomainFailure)ValidationFailure.ForField("actions", "Maximum 100 offline sync actions per batch.");
        }

        var now = clock.UtcNow;
        var results = new List<OfflineSyncItemResultDto>(request.Actions.Count);
        var seenInBatch = new HashSet<string>(StringComparer.Ordinal);
        var applied = 0;
        var duplicates = 0;
        var rejected = 0;

        foreach (var action in request.Actions)
        {
            var eventId = (action.ClientEventId ?? string.Empty).Trim();
            if (eventId.Length < 4 || eventId.Length > 128)
            {
                rejected++;
                results.Add(new OfflineSyncItemResultDto(eventId, action.LessonId, "Invalid", "Invalid ClientEventId."));
                continue;
            }

            if (!seenInBatch.Add(eventId))
            {
                duplicates++;
                results.Add(new OfflineSyncItemResultDto(eventId, action.LessonId, "Duplicate", "Duplicate ClientEventId in same batch."));
                continue;
            }

            var existing = await repository.FindSyncEventAsync(userId, eventId, ct);
            if (existing is not null)
            {
                duplicates++;
                results.Add(new OfflineSyncItemResultDto(eventId, action.LessonId, "Duplicate", "Event already processed."));
                continue;
            }

            var lesson = await repository.GetLessonCheckInfoAsync(action.LessonId, ct);
            if (lesson is null || !lesson.IsPublished)
            {
                rejected++;
                var ev = OfflineSyncEvent.Create(userId, eventId, action.LessonId, action.Kind, "Invalid", "Lesson not found or unpublished.", now);
                await repository.AddSyncEventAsync(ev, ct);
                results.Add(new OfflineSyncItemResultDto(eventId, action.LessonId, "Invalid", "Lesson not found or unpublished."));
                continue;
            }

            if (!HasCourseLevelAccess(lesson.CourseLevelCode, hasAllLevelsEntitlement))
            {
                rejected++;
                var ev = OfflineSyncEvent.Create(userId, eventId, action.LessonId, action.Kind, "RevokedAccess", "Entitlement for this course level is no longer active.", now);
                await repository.AddSyncEventAsync(ev, ct);
                results.Add(new OfflineSyncItemResultDto(eventId, action.LessonId, "RevokedAccess", "Entitlement for this course level is no longer active."));
                continue;
            }

            if (action.ExpectedRevisionNumber > 0 && action.ExpectedRevisionNumber < lesson.CurrentRevisionNumber)
            {
                rejected++;
                var reason = $"Downloaded revision {action.ExpectedRevisionNumber} is older than current revision {lesson.CurrentRevisionNumber}.";
                var ev = OfflineSyncEvent.Create(userId, eventId, action.LessonId, action.Kind, "StaleRevision", reason, now);
                await repository.AddSyncEventAsync(ev, ct);
                results.Add(new OfflineSyncItemResultDto(eventId, action.LessonId, "StaleRevision", reason));
                continue;
            }

            var clampedPct = Math.Clamp(action.ProgressPercent, 0, 100);
            var clampedSec = Math.Clamp(action.ActiveDurationSec, 0, 7200);
            await repository.ApplyLessonProgressAsync(
                userId,
                action.LessonId,
                clampedPct,
                action.IsCompleted || clampedPct >= 100,
                clampedSec,
                now,
                action.StateJson,
                action.LastSectionId,
                action.ResetTrainer,
                ct);

            var appliedEvent = OfflineSyncEvent.Create(userId, eventId, action.LessonId, action.Kind, "Applied", null, now);
            await repository.AddSyncEventAsync(appliedEvent, ct);
            applied++;
            results.Add(new OfflineSyncItemResultDto(eventId, action.LessonId, "Applied", null));
        }

        await repository.SaveChangesAsync(ct);
        return new OfflineSyncBatchResponse(applied, duplicates, rejected, results);
    }
}
