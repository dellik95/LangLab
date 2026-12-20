using LangLab.Content.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Progress;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Identity.Contracts;
using Xunit;

namespace LangLab.Content.Tests;

internal sealed class LessonTestContext(int dailyGoalPoints = 50) : IUserLearningContextReader
{
    public Task<UserLearningContext> GetAsync(Guid userId, string? targetLanguageOverride = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new UserLearningContext("Europe/Kyiv", targetLanguageOverride ?? "en", dailyGoalPoints));
}

public sealed class StudentProgressHandlerTests
{
    private static readonly StudentLearningPreferences DefaultPrefs =
        new("Europe/Kyiv", "es", DailyGoalPoints: 50);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(60, 60)]
    [InlineData(299, 299)]
    [InlineData(300, 300)]
    [InlineData(301, 300)]
    [InlineData(900, 300)]
    public async Task Completion_replay_is_scoped_to_learner_and_preserves_all_three_totals(int duration, int expected)
    {
        var lesson = Guid.NewGuid();
        var repo = new InMemoryStudentProgressRepository([BuildLessonMeta(lesson, "Lesson", 1, 1)]);
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo), new LessonTestContext());
        var change = new LessonChange(lesson, 100, true, duration, "quiz", "{}", "event-1");
        foreach (var user in new[] { Guid.NewGuid(), Guid.NewGuid() })
        {
            for (var i = 0; i < 2; i++)
            {
                var result = await writer.SaveAsync(user, change, default);
                Assert.IsType<LessonWriteResult>(result.Value);
            }

            var conflict = await writer.SaveAsync(user, change with { Section = "other" }, default);
            Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(conflict.Value).Value);
            Assert.Equal(expected, repo.Progresses.Single(p => p.UserId == user).ActiveDurationSec);
            Assert.Equal(expected, repo.Stats.Single(p => p.UserId == user).TotalStudySeconds);
            Assert.Equal(expected, repo.Activities.Single(p => p.UserId == user).DurationSec);
            await writer.SaveAsync(user, change with { EventId = "event-2" }, default);
            Assert.Equal(expected * 2, repo.Progresses.Single(p => p.UserId == user).ActiveDurationSec);
            Assert.Equal(expected * 2, repo.Stats.Single(p => p.UserId == user).TotalStudySeconds);
        }
    }

    [Fact]
    public async Task Older_offline_actions_cannot_reopen_or_complete_a_new_attempt()
    {
        var now = DateTimeOffset.UtcNow;
        var lesson = Guid.NewGuid();
        var user = Guid.NewGuid();
        var repo = new InMemoryStudentProgressRepository([BuildLessonMeta(lesson, "Lesson", 1, 1)]);
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo), new LessonTestContext());
        var action = new LessonChange(lesson, 100, true, 60, "quiz", "{}", "event-1", false, now.AddMinutes(-3));
        await writer.SaveAsync(user, action, default);
        var reset = action with { EventId = "reset", Complete = false, Percent = 0, Reset = true, Duration = 0 };
        var stale = await writer.SaveAsync(user, reset with { OccurredAtUtc = now.AddMinutes(-4) }, default);
        Assert.IsType<DomainFailure>(stale.Value);
        Assert.True(repo.Progresses.Single().IsCompleted);
        await writer.SaveAsync(user, reset with { OccurredAtUtc = now }, default);
        var late = await writer.SaveAsync(user, action with { EventId = "event-2" }, default);
        Assert.IsType<DomainFailure>(late.Value);
        Assert.False(repo.Progresses.Single().IsCompleted);
    }

    [Fact]
    public async Task CompleteLessonAsync_IsIdempotentAndAwardsXpOnlyOnce()
    {
        var lessonId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();
        var fakeRepo = new InMemoryStudentProgressRepository([BuildLessonMeta(lessonId, "Saludos", 1, 1)]);
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 5, 10, 12, 0, 0, TimeSpan.Zero));
        var handler = new CompleteLessonCommandHandler(new LessonProgressWriter(fakeRepo, new StudentRewards(fakeRepo, clock), new LessonTestContext()));

        var firstOutcome = await handler.HandleAsync(
            userId,
            lessonId,
            new CompleteLessonRequest(ActiveDurationSec: 120, LastSectionId: "sec-quiz"));
        var first = Assert.IsType<LessonCompletionResultDto>(firstOutcome.Value);

        Assert.True(first.IsCompleted);
        Assert.True(first.NewlyCompleted);
        Assert.Equal(XpRulesV1.LessonCompletedXp, first.XpAwarded);
        Assert.Equal(XpRulesV1.LessonCompletedXp, first.TotalXp);
        Assert.Equal(1, first.CurrentStreak);

        // Second completion of the same lesson must NOT double-award XP or increment completed count
        var secondOutcome = await handler.HandleAsync(
            userId,
            lessonId,
            new CompleteLessonRequest(ActiveDurationSec: 30, LastSectionId: "sec-quiz"));
        var second = Assert.IsType<LessonCompletionResultDto>(secondOutcome.Value);

        Assert.True(second.IsCompleted);
        Assert.False(second.NewlyCompleted);
        Assert.Equal(0, second.XpAwarded);
        Assert.Equal(XpRulesV1.LessonCompletedXp, second.TotalXp);
        Assert.Single(fakeRepo.XpTransactions);
        Assert.Equal(120, Assert.Single(fakeRepo.Progresses).ActiveDurationSec);
        Assert.Equal(120, Assert.Single(fakeRepo.Activities).DurationSec);
        Assert.Equal(120, Assert.Single(fakeRepo.Stats).TotalStudySeconds);
    }

    [Fact]
    public async Task Heartbeat_and_completion_from_an_old_tab_cannot_overwrite_a_reset()
    {
        var lesson = Guid.NewGuid();
        var user = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var meta = BuildLessonMeta(lesson, "Lesson", 1, 1);
        var repo = new InMemoryStudentProgressRepository([meta]);
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo, new FixedTimeProvider(now)), new LessonTestContext());
        var generation = Guid.NewGuid();
        var reset = new LessonChange(lesson, 0, false, 0, "start", "{}", generation.ToString(),
            Reset: true, OccurredAtUtc: now.AddSeconds(-1), ExpectedGeneration: Guid.Empty);
        Assert.IsType<LessonWriteResult>((await writer.SaveAsync(user, reset, default)).Value);

        var heartbeat = new RecordPositionCommandHandler(writer);
        var position = new RecordLessonPositionRequest("end", 30, 95, "position", now, Guid.Empty);
        var rejected = await heartbeat.HandleAsync(user, lesson, position);
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(rejected.Value).Value);
        var completed = await new CompleteLessonCommandHandler(writer).HandleAsync(user, lesson,
            new CompleteLessonRequest(30, "end", "{}", "finish", now, Guid.Empty));
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(completed.Value).Value);
        Assert.Empty(repo.XpTransactions);
        Assert.Empty(repo.Stats);
        Assert.Equal("start", Assert.Single(repo.Progresses).LastSectionId);

        var current = position with { ExpectedGeneration = generation };
        var obsolete = await heartbeat.HandleAsync(user, lesson,
            current with { ExpectedLessonVersion = meta.LessonVersion + 1 });
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(obsolete.Value).Value);
        for (var i = 0; i < 2; i++)
            Assert.IsType<LessonPositionResultDto>((await heartbeat.HandleAsync(user, lesson, current)).Value);
        Assert.Equal(30, Assert.Single(repo.Stats).TotalStudySeconds);
        Assert.Equal(30, Assert.Single(repo.Progresses).ActiveDurationSec);
    }

    [Theory]
    [InlineData("""{"sections":[{}]}""", 0)]
    [InlineData("""
        {"sections":[{"letters":[{"word":"A","translation":"a"},{"word":"B","translation":"b"},
            {"word":"C","translation":"c"},{"word":"D","translation":"d"}]}],
         "practice":{"translations":[{"prompt":"First","solution":"One two three"},{"prompt":"Second","solution":"Four five six"}]}}
        """, 0)]
    [InlineData("""
        {"sections":[{}],"localizations":{"en":{"reviewLists":[{"items":[
            {"term":"One two three","meaning":"First"},{"term":"Four","meaning":"Next"},{"term":"Five","meaning":"Last"}]}]}}}
        """, 2)]
    public async Task Trainer_rewards_require_a_complete_game_in_a_published_variant(string content, int completedGames)
    {
        var lesson = BuildLessonMeta(Guid.NewGuid(), "Trainers", 1, 1) with { ContentJson = content };
        var repo = new InMemoryStudentProgressRepository([lesson]);
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo), new LessonTestContext());
        const string state = """
            {"matchGameDone":true,"matchAttempt":{"answers":{"1":1,"2":2,"3":3}},
             "sentenceGameDone":true,"sentenceAttempt":{"answers":{"0":{"solved":true}}}}
            """;
        var result = await writer.SaveAsync(Guid.NewGuid(),
            new LessonChange(lesson.LessonId, 50, false, 0, "handbook-games", state, "game"), default);

        Assert.Equal(completedGames * XpRulesV1.LessonGameXp, Assert.IsType<LessonWriteResult>(result.Value).Completion.XpAwarded);
    }

    [Fact]
    public async Task RecordPositionAsync_CapsIdleSpikesDeduplicatesEventIdAndAwardsDailyGoalByPoints()
    {
        var lessonId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();
        var lesson = BuildLessonMeta(lessonId, "Alfabeto", 1, 1) with
        {
            ContentJson = """
                {"sections":[{"id":"sec-1","blocks":[{"examples":[
                    {"target":"Buenos días","translation":"Good morning"},{"target":"Hola","translation":"Hello"},
                    {"target":"Hasta la vista","translation":"See you"}]}]}],
                 "practice":{"gaps":[{},{}]},"quiz":[{"options":["a","b"]}]}
                """
        };
        var fakeRepo = new InMemoryStudentProgressRepository([lesson]);
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 5, 10, 14, 0, 0, TimeSpan.Zero));
        var writer = new LessonProgressWriter(fakeRepo, new StudentRewards(fakeRepo, clock), new LessonTestContext(dailyGoalPoints: 30));
        var handler = new RecordPositionCommandHandler(writer);

        // Pass 999 seconds (idle spike) -> clamped to MaxActiveIntervalSeconds (300s), 0 points earned yet -> goal NOT met
        var firstOutcome = await handler.HandleAsync(
            userId,
            lessonId,
            new RecordLessonPositionRequest("sec-theory", ActiveDurationSec: 999, ProgressPercent: 60, EventId: "evt-1"));
        var first = Assert.IsType<LessonPositionResultDto>(firstOutcome.Value);

        Assert.Equal(ContentLimits.MaxActiveIntervalSeconds, first.ActiveDurationSec);
        Assert.Equal(60, first.ProgressPercent);
        Assert.Equal("sec-theory", first.LastSectionId);
        Assert.False(first.DailyGoalMetToday);
        Assert.Equal(0, first.DailyGoalBonusXp);

        // Exact replay must not change progress, seconds or XP.
        var duplicateOutcome = await handler.HandleAsync(
            userId,
            lessonId,
            new RecordLessonPositionRequest("sec-theory", ActiveDurationSec: 999, ProgressPercent: 60, EventId: "evt-1"));
        var duplicate = Assert.IsType<LessonPositionResultDto>(duplicateOutcome.Value);

        Assert.Equal(ContentLimits.MaxActiveIntervalSeconds, duplicate.ActiveDurationSec);
        Assert.Equal(60, duplicate.ProgressPercent);
        Assert.Equal(0, duplicate.DailyGoalBonusXp);

        const string invented = """{"matchGameDone":true,"sentenceGameDone":true,"completedSections":["unknown"],"gapSolved":[7],"quizAnswers":{"0":99,"2":0},"missionText":"not in this lesson"}""";
        var invalidItems = await writer.SaveAsync(userId,
            new LessonChange(lessonId, 60, false, 0, "handbook-theory", invented, "evt-invalid"), CancellationToken.None);
        Assert.Equal(0, Assert.IsType<LessonWriteResult>(invalidItems.Value).Completion.XpAwarded);

        // Completing exercises inside the lesson awards per-exercise XP and triggers the daily points goal once (>= 30 pts)
        const string stateJson = """
            {"matchGameDone":true,"matchAttempt":{"answers":{"1":1,"2":2,"3":3}},
             "sentenceGameDone":true,"sentenceAttempt":{"answers":{"0":{"solved":true}}},
             "gapSolved":[0,1],"quizAnswers":{"0":0}}
            """;
        // 10 + 10 + 5 + 5 + 5 = 35 points >= 30 goal -> +10 daily bonus
        var exerciseOutcome = await writer.SaveAsync(
            userId,
            new LessonChange(lessonId, 75, false, 20, "handbook-quiz-1", stateJson, "evt-ex-1"),
            CancellationToken.None);
        var exerciseResult = Assert.IsType<LessonWriteResult>(exerciseOutcome.Value);
        Assert.False(exerciseResult.Completion.NewlyCompleted);
        Assert.Equal(35, exerciseResult.Completion.XpAwarded);
        Assert.Equal(XpRulesV1.DailyGoalMetXp, exerciseResult.Completion.DailyGoalBonusXp);
        Assert.True(exerciseResult.Position.DailyGoalMetToday);
        Assert.Equal(45, exerciseResult.Position.TodayPoints);

        // Re-saving same exercises does NOT double-award XP or daily bonus
        var repeatOutcome = await writer.SaveAsync(
            userId,
            new LessonChange(lessonId, 80, false, 5, "handbook-quiz-1", stateJson, "evt-ex-2"),
            CancellationToken.None);
        var repeatResult = Assert.IsType<LessonWriteResult>(repeatOutcome.Value);
        Assert.Equal(0, repeatResult.Completion.XpAwarded);
        Assert.Equal(0, repeatResult.Completion.DailyGoalBonusXp);
    }

    [Fact]
    public async Task DashboardAndProgressOverview_AreZeroDivisionSafeWhenNoPublishedLessonsExist()
    {
        var userId = Guid.CreateVersion7();
        var fakeRepo = new InMemoryStudentProgressRepository([]);
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 5, 10, 10, 0, 0, TimeSpan.Zero));
        var getDashboardQuery = new GetDashboardQueryHandler(fakeRepo, new StudentRewards(fakeRepo, clock));
        var getProgressOverviewQuery = new GetProgressOverviewQueryHandler(fakeRepo, new StudentRewards(fakeRepo, clock));

        var dashboard = await getDashboardQuery.HandleAsync(userId, DefaultPrefs);
        Assert.Null(dashboard.ContinueLearning);
        Assert.Empty(dashboard.ActiveCourses);
        Assert.Equal(7, dashboard.WeeklyActivity.Count);
        Assert.All(dashboard.WeeklyActivity, d => Assert.Equal(0, d.XpEarned));

        var overview = await getProgressOverviewQuery.HandleAsync(userId, 30, DefaultPrefs);
        Assert.Equal(0, overview.OverallProgressPercent);
        Assert.Equal(0, overview.TotalPublishedLessons);
        Assert.Equal(30, overview.ActivitySeries.Count);
        Assert.Equal(6, overview.Skills.Count);
        Assert.All(overview.Skills, s => Assert.Equal(0, s.Percent));
    }

    [Fact]
    public async Task GetDashboardAsync_RecommendsNextUnfinishedLessonAfterCompletingFirst()
    {
        var lesson1Id = Guid.CreateVersion7();
        var lesson2Id = Guid.CreateVersion7();
        var courseId = Guid.CreateVersion7();
        var moduleId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();

        var fakeRepo = new InMemoryStudentProgressRepository([
            BuildLessonMeta(lesson1Id, "Урок 1", 1, 1, courseId, moduleId),
            BuildLessonMeta(lesson2Id, "Урок 2", 1, 2, courseId, moduleId)
        ]);
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 5, 10, 12, 0, 0, TimeSpan.Zero));
        var completeLessonCommand = new CompleteLessonCommandHandler(new LessonProgressWriter(fakeRepo, new StudentRewards(fakeRepo, clock), new LessonTestContext()));
        var getDashboardQuery = new GetDashboardQueryHandler(fakeRepo, new StudentRewards(fakeRepo, clock));

        await completeLessonCommand.HandleAsync(userId, lesson1Id, new CompleteLessonRequest(120));
        var dashboard = await getDashboardQuery.HandleAsync(userId, DefaultPrefs);

        Assert.NotNull(dashboard.ContinueLearning);
        Assert.Equal(lesson2Id, dashboard.ContinueLearning!.LessonId);
        Assert.Equal(50, dashboard.ContinueLearning.CourseProgressPercent);
        Assert.Equal(1, dashboard.ContinueLearning.CourseCompletedLessons);
        Assert.Equal(2, dashboard.ContinueLearning.CourseTotalLessons);
        Assert.Equal(XpRulesV1.LessonCompletedXp, dashboard.Rewards.TotalXp);
        Assert.Equal(1, dashboard.Rewards.CurrentStreak);
    }

    internal static PublishedLessonMeta BuildLessonMeta(
        Guid lessonId,
        string title,
        int modulePosition,
        int lessonPosition,
        Guid? courseId = null,
        Guid? moduleId = null) =>
        new(
            lessonId,
            title,
            moduleId ?? Guid.CreateVersion7(),
            "Модуль 1",
            modulePosition,
            lessonPosition,
            courseId ?? Guid.CreateVersion7(),
            "spanish-starter-a1",
            "Іспанська A1",
            "A1",
            null,
            "es",
            """
            {"sections":[{"id":"sec-1","type":"grammar"},{"type":"vocabulary"},{"type":"quiz"}],
             "practice":{"gaps":[{},{}]},"quiz":[{"options":["a","b"]}]}
            """);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    internal sealed class InMemoryStudentProgressRepository(IReadOnlyList<PublishedLessonMeta> lessons)
        : IStudentProgressRepository
    {
        public List<LessonProgress> Progresses { get; } = [];
        public List<LearningActivity> Activities { get; } = [];
        public List<XpTransaction> XpTransactions { get; } = [];
        public List<UserLanguageStats> Stats { get; } = [];

        public Task<PublishedLessonMeta?> FindPublishedLessonMetaAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
            Task.FromResult(lessons.SingleOrDefault(l => l.LessonId == lessonId));

        public Task<IReadOnlyList<PublishedLessonMeta>> GetPublishedLessonsByLanguageAsync(LanguageCode targetLanguage, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PublishedLessonMeta>>(
                lessons.Where(l => string.Equals(l.TargetLanguage, targetLanguage.Value, StringComparison.OrdinalIgnoreCase)).ToList());

        public Task<LessonProgress?> FindLessonProgressAsync(Guid userId, Guid lessonId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Progresses.SingleOrDefault(p => p.UserId == userId && p.LessonId == lessonId));

        public Task<IReadOnlyList<LessonProgress>> GetUserLessonProgressesAsync(Guid userId, IReadOnlyCollection<Guid> lessonIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LessonProgress>>(
                Progresses.Where(p => p.UserId == userId && lessonIds.Contains(p.LessonId)).ToList());

        public Task AddLessonProgressAsync(LessonProgress progress, CancellationToken cancellationToken = default)
        {
            Progresses.Add(progress);
            return Task.CompletedTask;
        }

        public Task<LearningActivity?> FindActivityAsync(Guid userId, string eventId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Activities.SingleOrDefault(a => a.UserId == userId && a.EventId == eventId));

        public Task AddActivityAsync(LearningActivity activity, CancellationToken cancellationToken = default)
        {
            Activities.Add(activity);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<LearningActivity>> GetActivitiesInRangeAsync(
            Guid userId,
            LanguageCode targetLanguage,
            DateOnly fromLocalDateInclusive,
            DateOnly toLocalDateInclusive,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LearningActivity>>(
                Activities.Where(a =>
                    a.UserId == userId &&
                    a.TargetLanguage == targetLanguage &&
                    a.LocalDate >= fromLocalDateInclusive &&
                    a.LocalDate <= toLocalDateInclusive).ToList());

        public Task<IReadOnlyList<LearningActivity>> GetRecentActivitiesAsync(
            Guid userId,
            LanguageCode targetLanguage,
            int limit,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LearningActivity>>(
                Activities
                    .Where(a => a.UserId == userId && a.TargetLanguage == targetLanguage)
                    .OrderByDescending(a => a.OccurredAtUtc)
                    .Take(limit)
                    .ToList());

        public Task<IReadOnlyList<DateOnly>> GetDistinctActivityLocalDatesInRangeAsync(
            Guid userId,
            LanguageCode targetLanguage,
            DateOnly fromLocalDateInclusive,
            DateOnly toLocalDateInclusive,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DateOnly>>(
                Activities
                    .Where(a =>
                        a.UserId == userId &&
                        a.TargetLanguage == targetLanguage &&
                        a.LocalDate >= fromLocalDateInclusive &&
                        a.LocalDate <= toLocalDateInclusive)
                    .Select(a => a.LocalDate)
                    .Distinct()
                    .ToList());

        public Task<int?> GetAwardedXpAsync(Guid userId, string eventKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(XpTransactions.SingleOrDefault(t => t.UserId == userId && t.EventKey == eventKey)?.Delta);

        public Task<IReadOnlySet<string>> GetExistingXpEventKeysAsync(
            Guid userId,
            IReadOnlyCollection<string> eventKeys,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlySet<string>>(
                XpTransactions
                    .Where(t => t.UserId == userId && eventKeys.Contains(t.EventKey))
                    .Select(t => t.EventKey)
                    .ToHashSet(StringComparer.Ordinal));

        public Task<DailyXp> GetDailyXpAsync(Guid userId, LanguageCode language, DateOnly date, CancellationToken ct = default)
        {
            var day = XpTransactions.Where(t => t.UserId == userId && t.TargetLanguage == language && t.LocalDate == date).ToList();
            var bonus = day.Where(t => t.EventType == XpEventType.DailyGoalMet).Sum(t => t.Delta);
            return Task.FromResult(new DailyXp(day.Sum(t => t.Delta) - bonus, bonus));
        }

        public Task AddXpTransactionAsync(XpTransaction transaction, CancellationToken cancellationToken = default)
        {
            XpTransactions.Add(transaction);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<XpTransaction>> GetXpTransactionsInRangeAsync(
            Guid userId,
            LanguageCode targetLanguage,
            DateOnly fromLocalDateInclusive,
            DateOnly toLocalDateInclusive,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<XpTransaction>>(
                XpTransactions.Where(t =>
                    t.UserId == userId &&
                    t.TargetLanguage == targetLanguage &&
                    t.LocalDate >= fromLocalDateInclusive &&
                    t.LocalDate <= toLocalDateInclusive).ToList());

        public Task<int> GetCompletedLessonsCountForLanguageAsync(
            Guid userId,
            LanguageCode targetLanguage,
            CancellationToken cancellationToken = default)
        {
            var langLessonIds = lessons
                .Where(l => string.Equals(l.TargetLanguage, targetLanguage.Value, StringComparison.OrdinalIgnoreCase))
                .Select(l => l.LessonId)
                .ToHashSet();
            return Task.FromResult(Progresses.Count(p => p.UserId == userId && p.IsCompleted && langLessonIds.Contains(p.LessonId)));
        }

        public Task<UserLanguageStats?> FindUserLanguageStatsAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default) =>
            Task.FromResult(Stats.SingleOrDefault(s => s.UserId == userId && s.TargetLanguage == targetLanguage));

        public Task AddUserLanguageStatsAsync(UserLanguageStats stats, CancellationToken cancellationToken = default)
        {
            Stats.Add(stats);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
