using System.Data.Common;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Exercises;
using LangLab.Content.Application.Features.Learning.Offline;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Application.Features.Learning.Vocabulary.Reviews;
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

    private sealed class LearningContext(int dailyGoalPoints = 50) : IUserLearningContextReader
    {
        public Task<UserLearningContext> GetAsync(Guid userId, string? targetLanguageOverride = null,
            CancellationToken cancellationToken = default) => Task.FromResult(new UserLearningContext("UTC", targetLanguageOverride ?? "en", targetLanguageOverride == "es" ? dailyGoalPoints : 100));
    }

    private sealed class OfflineReadCounter : DbCommandInterceptor
    {
        public int Reads { get; set; }
        public bool ReadLessonBody { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
            {
                Reads++;
                ReadLessonBody |= command.CommandText.Contains("[ContentJson]", StringComparison.Ordinal) ||
                    command.CommandText.Contains("[StateJson]", StringComparison.Ordinal);
            }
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
        var writer = new LessonProgressWriter(progress, new StudentRewards(progress), new LearningContext());
        var sync = new SyncActionsCommandHandler(new OfflineSyncRepository(db, writer), clock);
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
    public async Task Lesson_exercises_reach_the_daily_goal_once_without_completing_the_lesson()
    {
        await using var db = new ContentDbContext(LearningOptions());
        await db.Database.MigrateAsync();
        var user = Guid.NewGuid();
        var language = LanguageCode.FromTrusted("es");
        var course = Assert.IsType<Course>(Course.Create(Slug.FromTrusted("xp-test"), language,
            "en", Level.FromTrusted("CEFR", "A1"), "Course", "Test").Value);
        course.Publish(true, course.Version);
        var module = Assert.IsType<CourseModule>(CourseModule.Create(course.Id, "Module", "", 1).Value);
        module.Update("Module", "", PublicationStatus.Published, module.Version);
        const string handbook = """{"sections":[{"id":"intro"}],"practice":{"gaps":[{},{},{},{},{},{}]}}""";
        var lesson = Assert.IsType<Lesson>(Lesson.Create(module.Id, Slug.FromTrusted("points"), "Lesson",
            "", "Theory", "Example", 1, contentJson: handbook).Value);
        lesson.Update("Lesson", "", "Theory", "Example", 1, PublicationStatus.Published, lesson.Version);
        db.AddRange(course, module, lesson);
        await db.SaveChangesAsync();

        const int goal = 30;
        var repo = new StudentProgressRepository(db);
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo), new LearningContext(goal));
        var change = new LessonChange(lesson.Id, 50, false, 0, "practice",
            """{"gapSolved":[0,1,2,3,4,5,5,99]}""", "first");
        var first = Assert.IsType<LessonWriteResult>((await writer.SaveAsync(user, change, default)).Value);
        Assert.False(first.Completion.NewlyCompleted);
        Assert.Equal(goal, first.Completion.XpAwarded);
        Assert.Equal(XpRulesV1.DailyGoalMetXp, first.Completion.DailyGoalBonusXp);

        db.ChangeTracker.Clear();
        var repeat = Assert.IsType<LessonWriteResult>((await writer.SaveAsync(user, change with { EventId = "repeat" }, default)).Value);
        Assert.Equal(0, repeat.Completion.XpAwarded);
        Assert.Equal(0, repeat.Completion.DailyGoalBonusXp);
        Assert.True(repeat.Position.DailyGoalMetToday);
        Assert.Equal(goal + XpRulesV1.DailyGoalMetXp, repeat.Position.TodayPoints);
        Assert.Single(await db.XpTransactions.Where(t => t.UserId == user && t.EventType == XpEventType.DailyGoalMet).ToListAsync());
    }

    [Fact]
    public async Task Dashboard_projects_only_progress_and_aggregates_activity_without_duplicating_xp()
    {
        var counter = new OfflineReadCounter();
        var options = new DbContextOptionsBuilder<ContentDbContext>(LearningOptions()).AddInterceptors(counter).Options;
        await using var db = new ContentDbContext(options);
        await db.Database.MigrateAsync();
        var user = Guid.NewGuid();
        var language = LanguageCode.FromTrusted("es");
        var course = Assert.IsType<Course>(Course.Create(Slug.FromTrusted("reports"), language,
            "en", Level.FromTrusted("CEFR", "A1"), "Course", "Test").Value);
        course.Publish(true, course.Version);
        var module = Assert.IsType<CourseModule>(CourseModule.Create(course.Id, "Module", "", 1).Value);
        module.Update("Module", "", PublicationStatus.Published, module.Version);
        const string handbook = """{"sections":[{"id":"intro","blocks":[{"kind":"vocabulary"}]}],"practice":{"gaps":[{},{}]}}""";
        var lesson = Assert.IsType<Lesson>(Lesson.Create(module.Id, Slug.FromTrusted("report-lesson"), "Lesson",
            "", "Theory", "Example", 1, contentJson: handbook).Value);
        lesson.Update("Lesson", "", "Theory", "Example", 1, PublicationStatus.Published, lesson.Version);
        db.AddRange(course, module, lesson);
        await db.SaveChangesAsync();

        const int goal = 30;
        var preferences = new StudentLearningPreferences("UTC", "es", goal);
        var repo = new StudentProgressRepository(db);
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo), new LearningContext(goal));
        var change = new LessonChange(lesson.Id, 100, true, 90, "practice", """{"gapSolved":[0,1]}""", "study");
        var saved = Assert.IsType<LessonWriteResult>((await writer.SaveAsync(user, change, default)).Value);
        var expected = saved.Completion.TotalXp;
        Assert.True(expected >= goal);
        var foreignUser = Guid.NewGuid();
        var other = change with { Percent = 10, Complete = false, Duration = 120 };
        Assert.IsType<LessonWriteResult>((await writer.SaveAsync(foreignUser, other, default)).Value);

        db.ChangeTracker.Clear();
        var reader = new StudentProgressReader(repo);
        counter.Reads = 0;
        counter.ReadLessonBody = false;
        var dashboard = await new GetDashboardQueryHandler(reader).HandleAsync(user, preferences);
        Assert.Equal(4, counter.Reads);
        Assert.False(counter.ReadLessonBody);
        var today = dashboard.WeeklyActivity[^1];
        Assert.Equal(expected, today.XpEarned);
        Assert.Equal(1, today.LessonsCompleted);
        Assert.Equal(1, today.StudyMinutes);
        Assert.True(today.GoalMet);
        Assert.Single(dashboard.ActiveCourses);
        Assert.Equal(1, dashboard.Rewards.CompletedLessonsCount);

        var overview = await new GetProgressOverviewQueryHandler(reader).HandleAsync(user, 1, preferences);
        Assert.Equal(dashboard.Rewards, overview.Rewards);
        Assert.Equal(expected, overview.XpInPeriod);
        Assert.Equal(100, overview.Skills.Single(s => s.SkillKey == "vocabulary").Percent);
        var second = await new GetDashboardQueryHandler(reader).HandleAsync(foreignUser, preferences);
        Assert.Equal(0, second.Rewards.CompletedLessonsCount);
        Assert.Equal(10, second.ContinueLearning!.LessonProgressPercent);
        var empty = await new GetDashboardQueryHandler(reader).HandleAsync(user, preferences with { ActiveTargetLanguage = "fr" });
        Assert.Empty(empty.ActiveCourses);
        Assert.All(empty.WeeklyActivity, d => Assert.Equal(0, d.XpEarned));

        // A reset has to remain replayable without counting as study or earning a streak freeze.
        var idleUser = Guid.NewGuid();
        var reset = new LessonChange(lesson.Id, 0, false, 0, "intro", "{}", Guid.NewGuid().ToString(),
            Reset: true, ExpectedGeneration: Guid.Empty);
        for (var attempt = 0; attempt < 2; attempt++)
            Assert.IsType<LessonWriteResult>((await writer.SaveAsync(idleUser, reset, default)).Value);
        Assert.Single(await db.LearningActivities.Where(a => a.UserId == idleUser).ToListAsync());
        var idle = await new GetDashboardQueryHandler(reader).HandleAsync(idleUser, preferences);
        Assert.Empty(idle.RecentActivity);
        Assert.Equal(0, idle.Rewards.WeeklyActiveDays);
        Assert.Empty(await repo.GetDistinctActivityLocalDatesInRangeAsync(idleUser, language,
            idle.WeeklyActivity[0].Date, idle.WeeklyActivity[^1].Date));

        var archived = await db.Modules.SingleAsync(m => m.Id == module.Id);
        archived.Archive();
        await db.SaveChangesAsync();
        var after = await new GetRewardsSummaryQueryHandler(reader).HandleAsync(user, preferences);
        Assert.Equal(0, after.CompletedLessonsCount);
        Assert.Equal(expected, after.TotalXp);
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
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo), new LearningContext());
        var offline = new OfflineSyncRepository(db, writer);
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

        // A direct edit can advance the entity version without a new CMS revision.
        var original = Assert.Single(own.Lessons);
        var edited = await db.Lessons.SingleAsync(x => x.Id == lesson.Id);
        edited.Update("Changed", "", "Theory", "Example", 1, PublicationStatus.Published, edited.Version);
        await db.SaveChangesAsync();
        var updated = Assert.IsType<OfflineCourseManifestDto>((await manifest.HandleAsync(user, course.Id, true)).Value);
        Assert.NotEqual(own.ChecksumSha256, updated.ChecksumSha256);
        Assert.Equal(original.RevisionNumber, Assert.Single(updated.Lessons).RevisionNumber);
        Assert.NotEqual(original.LessonVersion, Assert.Single(updated.Lessons).LessonVersion);
        var obsolete = current with { ClientEventId = Guid.NewGuid().ToString(),
            ExpectedLessonVersion = original.LessonVersion, OccurredAtUtc = timestamp.AddSeconds(6) };
        var rejected = Assert.IsType<OfflineSyncBatchResponse>((await sync.HandleAsync(user, true, new([obsolete]))).Value);
        Assert.Equal("StaleRevision", Assert.Single(rejected.Results).Status);
        var direct = await writer.SaveAsync(user, new LessonChange(lesson.Id, 100, true, 30, "end", "{}",
            Guid.NewGuid().ToString(), ExpectedLessonVersion: original.LessonVersion), default);
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(direct.Value).Value);
        Assert.Equal(18, (await db.LessonProgresses.AsNoTracking().SingleAsync()).ActiveDurationSec);
    }

    [Fact]
    public async Task Srs_session_retries_share_one_reward_and_reject_key_reuse()
    {
        var options = LearningOptions();
        await using var db = new ContentDbContext(options);
        await db.Database.MigrateAsync();
        var user = Guid.NewGuid();
        var preferences = new StudentLearningPreferences("UTC", "es", 50);
        var request = new CompleteSrsSessionRequest("review-session", 2, 45);

        async Task<Outcome<CompleteSrsSessionResponse>> Complete(CompleteSrsSessionRequest item)
        {
            await using var scope = new ContentDbContext(options);
            var repository = new StudentProgressRepository(scope);
            var handler = new CompleteSrsSessionCommandHandler(new StudentRewards(repository), repository);
            return await handler.HandleAsync(user, item, preferences);
        }

        foreach (var item in new[] { request with { SessionKey = " " },
            request with { SessionKey = new string('s', ContentLimits.EventIdMaxLength) },
            request with { ReviewedCount = 0 } })
            Assert.IsType<ValidationFailure>(Assert.IsType<DomainFailure>((await Complete(item)).Value).Value);
        Assert.Empty(await db.UserLanguageStats.ToListAsync());

        var pair = await Task.WhenAll(Complete(request), Complete(request));
        var responses = pair.Select(x => Assert.IsType<CompleteSrsSessionResponse>(x.Value)).ToArray();
        Assert.Equal(XpRulesV1.SrsSessionCompletedXp, responses.Sum(r => r.XpAwarded));
        Assert.All(responses, r => Assert.Equal(XpRulesV1.SrsSessionCompletedXp, r.TotalXp));
        var conflict = await Complete(request with { ReviewedCount = 3 });
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(conflict.Value).Value);
        Assert.Equal(45, (await db.UserLanguageStats.SingleAsync()).TotalStudySeconds);
        Assert.Equal(45, (await db.LearningActivities.SingleAsync()).DurationSec);
        Assert.Equal(XpRulesV1.SrsSessionCompletedXp, (await db.XpTransactions.SingleAsync()).Delta);
    }

    [Fact]
    public async Task Practice_completion_rolls_back_rewards_and_reloads_after_a_concurrent_completion()
    {
        var options = LearningOptions();
        await using var db = new ContentDbContext(options);
        await db.Database.MigrateAsync();
        var user = Guid.NewGuid();
        var session = ExerciseSession.Create(user, LanguageCode.FromTrusted("es"), "mixed", DateTimeOffset.UtcNow.AddMinutes(-1));
        db.ExerciseSessions.Add(session);
        await db.SaveChangesAsync();

        async Task<CompleteSessionResponse> Complete(ContentDbContext context)
        {
            var progress = new StudentProgressRepository(context);
            var handler = new CompleteSessionCommandHandler(new ExerciseRepository(context), new StudentRewards(progress), progress);
            var outcome = await handler.HandleAsync(user, session.Id, new StudentLearningPreferences("UTC", "es", 50));
            return Assert.IsType<CompleteSessionResponse>(outcome.Value);
        }

        await using var failed = new ContentDbContext(new DbContextOptionsBuilder<ContentDbContext>(options)
            .AddInterceptors(new ReviewFailure()).Options);
        await Assert.ThrowsAsync<IOException>(() => Complete(failed));
        Assert.False(await db.XpTransactions.AnyAsync(x => x.UserId == user));
        Assert.Equal(ExerciseSessionStatus.InProgress,
            (await db.ExerciseSessions.AsNoTracking().SingleAsync(s => s.Id == session.Id)).Status);

        await using var other = new ContentDbContext(options);
        await other.ExerciseSessions.Where(x => x.Id == session.Id).LoadAsync();
        var results = await Task.WhenAll(Complete(db), Complete(other));
        Assert.Equal(results[0].CompletedAtUtc, results[1].CompletedAtUtc);
        Assert.All(results, result => Assert.Equal(XpRulesV1.PracticeCompletedXp, result.XpAwarded));
        Assert.Equal(XpRulesV1.PracticeCompletedXp, (await db.UserLanguageStats.AsNoTracking().SingleAsync(x => x.UserId == user)).TotalXp);
        Assert.Single(await db.XpTransactions.Where(x => x.UserId == user).ToListAsync());
        Assert.Single(await db.LearningActivities.Where(x => x.UserId == user).ToListAsync());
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
