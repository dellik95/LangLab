using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Offline;

namespace LangLab.Content.Application.Offline;

public sealed record OfflineLessonPackageDto(
    Guid LessonId,
    Guid ModuleId,
    string ModuleTitle,
    int ModulePosition,
    int LessonPosition,
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    string? ContentJson,
    int RevisionNumber);

public sealed record OfflineCourseManifestDto(
    Guid CourseId,
    string CourseSlug,
    string CourseTitle,
    string TargetLanguage,
    string LevelCode,
    int ManifestVersion,
    string ChecksumSha256,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<OfflineLessonPackageDto> Lessons,
    string Summary = "",
    string? CoverUrl = null,
    string InstructionLocale = "uk",
    string LevelScale = "CEFR",
    string? Program = null);

public sealed record OfflineSyncActionItem(
    string ClientEventId,
    Guid LessonId,
    string Kind, // lesson_progress | exercise_attempt
    int ProgressPercent,
    bool IsCompleted,
    int ActiveDurationSec,
    int ExpectedRevisionNumber,
    DateTimeOffset OccurredAtUtc,
    string? StateJson = null,
    string? LastSectionId = null);

public sealed record OfflineSyncBatchRequest(
    IReadOnlyList<OfflineSyncActionItem> Actions);

public sealed record OfflineSyncItemResultDto(
    string ClientEventId,
    Guid LessonId,
    string Status, // Applied | Duplicate | RevokedAccess | StaleRevision | Invalid
    string? Reason);

public sealed record OfflineSyncBatchResponse(
    int AppliedCount,
    int DuplicateCount,
    int RejectedCount,
    IReadOnlyList<OfflineSyncItemResultDto> Results);

public sealed record OfflineCourseSourceData(
    Guid CourseId,
    string Slug,
    string Title,
    string TargetLanguage,
    string LevelCode,
    bool IsPublished,
    IReadOnlyList<OfflineLessonPackageDto> PublishedLessons,
    string Summary = "",
    string? CoverUrl = null,
    string InstructionLocale = "uk",
    string LevelScale = "CEFR",
    string? Program = null);

public sealed record OfflineLessonCheckInfo(
    Guid LessonId,
    Guid CourseId,
    string CourseLevelCode,
    bool IsPublished,
    int CurrentRevisionNumber);

public interface IOfflineSyncRepository
{
    Task<OfflineCourseSourceData?> LoadCourseForManifestAsync(Guid courseId, CancellationToken ct);
    Task<OfflineSyncEvent?> FindSyncEventAsync(Guid userId, string clientEventId, CancellationToken ct);
    Task<OfflineLessonCheckInfo?> GetLessonCheckInfoAsync(Guid lessonId, CancellationToken ct);
    Task ApplyLessonProgressAsync(Guid userId, Guid lessonId, int progressPercent, bool isCompleted, int activeDurationSec, DateTimeOffset nowUtc, string? stateJson, string? lastSectionId, CancellationToken ct);
    Task AddSyncEventAsync(OfflineSyncEvent syncEvent, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}

public sealed class OfflineSyncHandler(IOfflineSyncRepository repository, IClock clock)
{
    public async Task<Outcome<OfflineCourseManifestDto>> GetCourseManifestAsync(
        Guid userId,
        Guid courseId,
        bool hasAllLevelsEntitlement,
        CancellationToken ct = default)
    {
        var source = await repository.LoadCourseForManifestAsync(courseId, ct);
        if (source is null || !source.IsPublished)
        {
            return (DomainFailure)new NotFoundFailure("Course", courseId.ToString());
        }

        if (!HasCourseLevelAccess(source.LevelCode, hasAllLevelsEntitlement))
        {
            return (DomainFailure)new ForbiddenFailure("OFFLINE_ACCESS_DENIED", $"Active subscription required to download level {source.LevelCode} courses offline.");
        }

        var now = clock.UtcNow;
        var manifestVersion = source.PublishedLessons.Count == 0
            ? 1
            : source.PublishedLessons.Sum(l => Math.Max(1, l.RevisionNumber));

        var canonicalPayload = JsonSerializer.Serialize(new
        {
            source.CourseId,
            source.Slug,
            source.LevelCode,
            manifestVersion,
            lessons = source.PublishedLessons.Select(l => new { l.LessonId, l.RevisionNumber, l.Title, l.ContentJson })
        });
        var checksum = ComputeSha256(canonicalPayload);

        return new OfflineCourseManifestDto(
            source.CourseId,
            source.Slug,
            source.Title,
            source.TargetLanguage,
            source.LevelCode,
            manifestVersion,
            checksum,
            now,
            source.PublishedLessons,
            source.Summary,
            source.CoverUrl,
            source.InstructionLocale,
            source.LevelScale,
            source.Program);
    }

    public async Task<Outcome<OfflineSyncBatchResponse>> SyncActionsAsync(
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
                ct);

            var appliedEvent = OfflineSyncEvent.Create(userId, eventId, action.LessonId, action.Kind, "Applied", null, now);
            await repository.AddSyncEventAsync(appliedEvent, ct);
            applied++;
            results.Add(new OfflineSyncItemResultDto(eventId, action.LessonId, "Applied", null));
        }

        await repository.SaveChangesAsync(ct);
        return new OfflineSyncBatchResponse(applied, duplicates, rejected, results);
    }

    public static bool HasCourseLevelAccess(string levelCode, bool hasAllLevelsEntitlement) =>
        hasAllLevelsEntitlement || string.Equals(levelCode, "A1", StringComparison.OrdinalIgnoreCase) || string.Equals(levelCode, "A2", StringComparison.OrdinalIgnoreCase);

    public static string ComputeSha256(string text)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
