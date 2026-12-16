using System.Data.Common;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Offline;
using LangLab.Content.Application.Progress;
using LangLab.Content.Application.Vocabulary.Reviews;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Offline;
using LangLab.Content.Infrastructure.Offline;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Repositories;
using LangLab.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class MigrationsIntegrationTests
{
    private DbContextOptions<ContentDbContext> LearningOptions() =>
        new DbContextOptionsBuilder<ContentDbContext>().UseSqlServer(_sqlContainer.GetConnectionString(),
            sql => sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name)).Options;

    private sealed class LearningContext : IUserLearningContextReader
    {
        public Task<UserLearningContext> GetAsync(Guid userId, string? targetLanguageOverride = null,
            CancellationToken cancellationToken = default) => Task.FromResult(new UserLearningContext("UTC", "es", 15));
    }

    private sealed class OfflineReadCounter : DbCommandInterceptor
    {
        public int Reads { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
                Reads++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task Offline_lookup_reads_are_bounded_and_replay_skips_lesson_queries()
    {
        var counter = new OfflineReadCounter();
        var options = new DbContextOptionsBuilder<ContentDbContext>(LearningOptions()).AddInterceptors(counter).Options;
        await using var db = new ContentDbContext(options);
        await db.Database.MigrateAsync();
        var clock = new TestClock();
        var progress = new StudentProgressRepository(db);
        var writer = new LessonProgressWriter(progress, new StudentRewards(progress));
        var sync = new SyncActionsCommandHandler(new EfOfflineSyncRepository(db, writer, new LearningContext()), clock);
        var user = Guid.NewGuid();

        foreach (var size in new[] { 1, 10, ContentLimits.OfflineBatchMaxSize })
        {
            // Missing lessons isolate the batch reads from writes to progress, stats and rewards.
            var actions = Enumerable.Range(0, size).Select(_ => new OfflineSyncActionItem(
                Guid.NewGuid().ToString(), Guid.NewGuid(), OfflineActionKinds.LessonProgress,
                0, false, 0, 1, clock.UtcNow)).ToArray();
            var batch = new OfflineSyncBatchRequest(actions);
            counter.Reads = 0;
            var first = Assert.IsType<OfflineSyncBatchResponse>((await sync.HandleAsync(user, true, batch)).Value);
            Assert.Equal(actions.Select(a => a.ClientEventId), first.Results.Select(r => r.ClientEventId));
            Assert.All(first.Results, r => Assert.Equal(nameof(OfflineActionStatus.Invalid), r.Status));
            Assert.Equal(2, counter.Reads);

            db.ChangeTracker.Clear();
            counter.Reads = 0;
            var replay = Assert.IsType<OfflineSyncBatchResponse>((await sync.HandleAsync(user, true, batch)).Value);
            Assert.Equal(first.Results.ToArray(), replay.Results.ToArray());
            Assert.Equal(1, counter.Reads);
        }
    }

    [Fact]
    public async Task Offline_reset_fences_later_actions_from_another_device_and_preserves_receipts()
    {
        await using var db = new ContentDbContext(LearningOptions());
        await db.Database.MigrateAsync();
        var user = Guid.NewGuid();
        var course = Assert.IsType<Course>(Course.Create(Slug.FromTrusted("offline-test"), LanguageCode.FromTrusted("es"),
            "en", Level.FromTrusted("CEFR", "A1"), "Course", "Test").Value);
        course.Publish(true, course.Version);
        var module = Assert.IsType<CourseModule>(CourseModule.Create(course.Id, "Module", "", 1).Value);
        module.Update("Module", "", PublicationStatus.Published, module.Version);
        var lesson = Assert.IsType<Lesson>(Lesson.Create(module.Id, Slug.FromTrusted("lesson"), "Lesson", "", "Theory", "Example", 1).Value);
        lesson.Update("Lesson", "", "Theory", "Example", 1, PublicationStatus.Published, lesson.Version);
        db.AddRange(course, module, lesson);
        await db.SaveChangesAsync();

        var clock = new TestClock();
        var repo = new StudentProgressRepository(db);
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo));
        var offline = new EfOfflineSyncRepository(db, writer, new LearningContext());
        var sync = new SyncActionsCommandHandler(offline, clock);
        var generation = Guid.NewGuid();
        var timestamp = clock.UtcNow.AddMinutes(-1);
        var reset = new OfflineSyncActionItem(generation.ToString(), lesson.Id, OfflineActionKinds.LessonProgress,
            0, false, 0, 1, timestamp, "{}", ResetTrainer: true, ExpectedGeneration: Guid.Empty);
        var stale = reset with { ClientEventId = Guid.NewGuid().ToString(), ProgressPercent = 100,
            OccurredAtUtc = timestamp.AddSeconds(5), ActiveDurationSec = 80, ResetTrainer = false };
        var current = stale with { ClientEventId = Guid.NewGuid().ToString(), ProgressPercent = 35, ActiveDurationSec = 18,
            ExpectedGeneration = generation, OccurredAtUtc = timestamp.AddSeconds(2) };
        var batch = new OfflineSyncBatchRequest([reset, stale, current]);
        var first = Assert.IsType<OfflineSyncBatchResponse>((await sync.HandleAsync(user, true, batch)).Value);
        Assert.Equal(["Applied", "Conflict", "Applied"], first.Results.Select(r => r.Status));
        db.ChangeTracker.Clear();
        var retry = Assert.IsType<OfflineSyncBatchResponse>((await sync.HandleAsync(user, true, batch)).Value);
        Assert.Equal(["Duplicate", "Conflict", "Duplicate"], retry.Results.Select(r => r.Status));
        var old = stale with { ClientEventId = Guid.NewGuid().ToString(), ExpectedGeneration = null };
        var future = current with { ClientEventId = Guid.NewGuid().ToString(), ExpectedRevisionNumber = 2 };
        var blocked = Assert.IsType<OfflineSyncBatchResponse>((await sync.HandleAsync(user, true, new([old, future]))).Value);
        Assert.Equal(["Conflict", "StaleRevision"], blocked.Results.Select(r => r.Status));
        var progress = await db.LessonProgresses.AsNoTracking().SingleAsync();
        Assert.Equal(35, progress.ProgressPercent);
        Assert.Equal(18, progress.ActiveDurationSec);
        Assert.Equal(generation, progress.TrainerGeneration);
        var manifest = new GetCourseManifestQueryHandler(offline, clock);
        var own = Assert.IsType<OfflineCourseManifestDto>((await manifest.HandleAsync(user, course.Id, true)).Value);
        var other = Assert.IsType<OfflineCourseManifestDto>((await manifest.HandleAsync(Guid.NewGuid(), course.Id, true)).Value);
        Assert.Equal(generation, own.TrainerGenerations![lesson.Id]);
        Assert.Empty(other.TrainerGenerations!);
        Assert.Equal(own.ChecksumSha256, other.ChecksumSha256);
    }

    private sealed class ReviewFailure : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw new IOException("Forced review failure.");
    }

    [Fact]
    public async Task Review_version_fences_two_replicas_and_replays_original_transition_after_more_reviews()
    {
        var options = LearningOptions();
        await using var db = new ContentDbContext(options);
        await db.Database.MigrateAsync();
        var user = Guid.NewGuid();
        var word = Assert.IsType<UserWord>(UserWord.Create(user, LanguageCode.FromTrusted("es"), "viaje", "travel",
            null, null, null, null, null, WordSourceType.Manual, null, null, DateTimeOffset.UtcNow).Value);
        db.UserWords.Add(word);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        async Task<Outcome<RateReviewCardResponse>> Rate(string key, SrsRating rating, int version, bool fail = false)
        {
            await using var session = new ContentDbContext(fail
                ? new DbContextOptionsBuilder<ContentDbContext>(options).AddInterceptors(new ReviewFailure()).Options
                : options);
            var handler = new RateCardCommandHandler(new VocabularyReviewRepository(session), mistakeRepository: new MistakeRepository(session));
            return await handler.HandleAsync(user, word.Id, new RateReviewCardRequest(key, rating, version));
        }

        foreach (var rating in Enum.GetValues<SrsRating>())
            await Assert.ThrowsAsync<IOException>(() => Rate("abort", rating, 0, fail: true));
        Assert.False(await db.WordReviewEvents.AnyAsync());
        Assert.False(await db.UserMistakes.AnyAsync());
        Assert.Equal(0, (await db.UserWordReviewStates.AsNoTracking().SingleAsync()).Version);
        var pair = await Task.WhenAll(Rate("first", SrsRating.Again, 0), Rate("first", SrsRating.Again, 0));
        var results = pair.Select(x => Assert.IsType<RateReviewCardResponse>(x.Value)).ToArray();
        var initial = Assert.Single(results, x => !x.DuplicateRequest);
        Assert.Single(results, x => x.DuplicateRequest);
        Assert.Equal(1, initial.Version);
        Assert.Equal(1, (await db.UserMistakes.AsNoTracking().SingleAsync()).WrongCount);
        var stale = await Rate("device-2", SrsRating.Easy, 0);
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(stale.Value).Value);
        await Assert.ThrowsAsync<IOException>(() => Rate("abort-correct", SrsRating.Good, 1, fail: true));
        Assert.Equal(0, (await db.UserMistakes.AsNoTracking().SingleAsync()).ConsecutiveCorrectCount);
        var second = Assert.IsType<RateReviewCardResponse>((await Rate("next", SrsRating.Good, 1)).Value);
        Assert.Equal(2, second.Version);
        Assert.Equal(1, (await db.UserMistakes.AsNoTracking().SingleAsync()).ConsecutiveCorrectCount);
        var duplicate = Assert.IsType<RateReviewCardResponse>((await Rate("first", SrsRating.Again, 0)).Value);
        Assert.Equal(initial with { DuplicateRequest = true }, duplicate);
        Assert.Equal(2, await db.WordReviewEvents.CountAsync());
    }
}
