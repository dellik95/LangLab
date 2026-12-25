using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Features.Learning.Offline;
using LangLab.Content.Domain.Offline;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class OfflineProgressSyncTests
{
    private sealed class FakeClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class InMemoryOfflineRepo : IOfflineSyncRepository
    {
        public Dictionary<Guid, OfflineCourseSourceData> Courses { get; } = [];
        public Dictionary<Guid, OfflineLessonCheckInfo> Lessons { get; } = [];
        public List<OfflineSyncEvent> Events { get; } = [];
        public int AppliedMutationCount { get; private set; }
        public string? LastStateJson { get; private set; }
        public string? LastSectionId { get; private set; }

        public Task<IReadOnlyDictionary<Guid, Guid>> LoadTrainerGenerationsAsync(Guid userId, Guid[] lessonIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Guid>>(new Dictionary<Guid, Guid>());

        public Task<OfflineCourseSourceData?> LoadCourseForManifestAsync(Guid courseId, CancellationToken ct) =>
            Task.FromResult(Courses.GetValueOrDefault(courseId));

        public Task<IReadOnlyList<OfflineSyncEvent>> LoadSyncEventsAsync(Guid userId, string[] eventIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<OfflineSyncEvent>>(
                Events.Where(e => e.UserId == userId && eventIds.Contains(e.ClientEventId)).ToList());

        public Task<IReadOnlyDictionary<Guid, OfflineLessonCheckInfo>> LoadLessonChecksAsync(Guid[] lessonIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, OfflineLessonCheckInfo>>(
                Lessons.Where(pair => lessonIds.Contains(pair.Key)).ToDictionary());

        public Task<DomainFailure?> StageProgressAsync(Guid userId, OfflineSyncActionItem action, CancellationToken ct)
        {
            AppliedMutationCount++;
            LastStateJson = action.StateJson;
            LastSectionId = action.LastSectionId;
            return Task.FromResult<DomainFailure?>(null);
        }

        public Task AddSyncEventAsync(OfflineSyncEvent syncEvent, CancellationToken ct) { Events.Add(syncEvent); return Task.CompletedTask; }
        public Task<bool> TrySaveAsync(CancellationToken ct) => Task.FromResult(true);
    }

    [Fact]
    public async Task OfflineSync_EnforcesIdempotency_StaleRevision_AndRevokedAccess()
    {
        var now = new DateTimeOffset(2026, 12, 6, 15, 0, 0, TimeSpan.Zero);
        var repo = new InMemoryOfflineRepo();
        var getCourseManifestQuery = new GetCourseManifestQueryHandler(repo, new FakeClock(now));
        var syncActionsCommand = new SyncActionsCommandHandler(repo, new FakeClock(now));
        var userId = Guid.CreateVersion7();
        var courseA1 = Guid.CreateVersion7();
        var lessonA1 = Guid.CreateVersion7();
        var lessonB2 = Guid.CreateVersion7();

        repo.Courses[courseA1] = new OfflineCourseSourceData(
            courseA1,
            "es-a1",
            "Spanish A1",
            "es",
            "A1",
            true,
            [new OfflineLessonPackageDto(lessonA1, Guid.CreateVersion7(), "M1", 1, 1, "l1", "L1", "S1", "T1", "E1", null, 2)],
            Summary: "Starter Spanish summary",
            CoverUrl: "/images/course-cover-spain.jpg",
            InstructionLocale: "uk",
            LevelScale: "CEFR");

        repo.Lessons[lessonA1] = new OfflineLessonCheckInfo(lessonA1, courseA1, "A1", true, CurrentRevisionNumber: 2);
        repo.Lessons[lessonB2] = new OfflineLessonCheckInfo(lessonB2, Guid.CreateVersion7(), "B2", true, CurrentRevisionNumber: 1);

        // 1. Manifest checksum is deterministic SHA-256 and preserves course metadata
        var manifest = (OfflineCourseManifestDto)(await getCourseManifestQuery.HandleAsync(userId, courseA1, hasAllLevelsEntitlement: false)).Value!;
        Assert.Equal(64, manifest.ChecksumSha256.Length);
        Assert.Equal("Starter Spanish summary", manifest.Summary);
        Assert.Equal("/images/course-cover-spain.jpg", manifest.CoverUrl);
        Assert.Single(manifest.Lessons);
        var original = repo.Courses[courseA1];
        var later = new GetCourseManifestQueryHandler(repo, new FakeClock(now.AddHours(1)));
        async Task<OfflineCourseManifestDto> ManifestAsync() =>
            Assert.IsType<OfflineCourseManifestDto>((await later.HandleAsync(userId, courseA1, false)).Value);
        Assert.Equal(manifest.ChecksumSha256, (await ManifestAsync()).ChecksumSha256);
        foreach (var changed in new[] { original with { CoverUrl = "changed" }, original with { Program = "new" },
            original with { InstructionLocale = "es" }, original with { PublishedLessons = [] } })
        {
            repo.Courses[courseA1] = changed;
            Assert.NotEqual(manifest.ChecksumSha256, (await ManifestAsync()).ChecksumSha256);
        }
        repo.Courses[courseA1] = original;

        // 2. First sync applies valid A1 lesson (with stateJson/lastSectionId), rejects stale revision, and rejects revoked B2 access
        var batch = new OfflineSyncBatchRequest(
        [
            new OfflineSyncActionItem("evt-001", lessonA1, "lesson_progress", 100, true, 120, ExpectedRevisionNumber: 2, now, StateJson: "{\"completedSections\":[\"s1\"]}", LastSectionId: "handbook-s1"),
            new OfflineSyncActionItem("evt-stale", lessonA1, "lesson_progress", 100, true, 60, ExpectedRevisionNumber: 1, now),
            new OfflineSyncActionItem("evt-revoked", lessonB2, "lesson_progress", 50, false, 45, ExpectedRevisionNumber: 1, now),
        ]);

        var res1 = (OfflineSyncBatchResponse)(await syncActionsCommand.HandleAsync(userId, hasAllLevelsEntitlement: false, batch)).Value!;
        Assert.Equal(1, res1.AppliedCount);
        Assert.Equal(2, res1.RejectedCount);
        Assert.Equal("Applied", res1.Results[0].Status);
        Assert.Equal("StaleRevision", res1.Results[1].Status);
        Assert.Equal("RevokedAccess", res1.Results[2].Status);
        Assert.Equal(1, repo.AppliedMutationCount);
        Assert.Equal("{\"completedSections\":[\"s1\"]}", repo.LastStateJson);
        Assert.Equal("handbook-s1", repo.LastSectionId);

        // 3. Replaying evt-001 returns Duplicate without mutating progress again
        var res2 = (OfflineSyncBatchResponse)(await syncActionsCommand.HandleAsync(
            userId,
            hasAllLevelsEntitlement: false,
            new OfflineSyncBatchRequest([batch.Actions[0]]))).Value!;
        Assert.Equal(0, res2.AppliedCount);
        Assert.Equal(1, res2.DuplicateCount);
        Assert.Equal("Duplicate", res2.Results[0].Status);
        var replay = await syncActionsCommand.HandleAsync(userId, false, new OfflineSyncBatchRequest([
            batch.Actions[0] with { ProgressPercent = 20 },
            batch.Actions[1],
            batch.Actions[0] with { ClientEventId = "unknown", Kind = "new_kind" },
            batch.Actions[0] with { ClientEventId = "short", LastSectionId = new string('s', 1024) }
        ]));
        Assert.Equal(["Conflict", "StaleRevision", "Invalid", "Invalid"],
            Assert.IsType<OfflineSyncBatchResponse>(replay.Value).Results.Select(r => r.Status));
        Assert.Equal(1, repo.AppliedMutationCount);
    }
}
