using LangLab.Content.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Progress;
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

    [Fact]
    public async Task A_reset_rejects_online_writes_without_the_generation_and_keeps_earned_xp()
    {
        var lesson = BuildLessonMeta(Guid.NewGuid(), "Trainer", 1, 1);
        var user = Guid.NewGuid();
        var now = new FixedTimeProvider(new DateTimeOffset(2026, 5, 10, 12, 0, 0, TimeSpan.Zero));
        var repo = new InMemoryStudentProgressRepository([lesson]);
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo, now), new LessonTestContext());
        var reader = new StudentProgressReader(repo, now);
        var completed = new LessonChange(lesson.LessonId, 100, true, 60, "end", "{}", "done");
        Assert.IsType<LessonWriteResult>((await writer.SaveAsync(user, completed, default)).Value);
        var generation = Guid.NewGuid();
        var reset = new LessonChange(lesson.LessonId, 20, false, 0, "quiz", "{}", generation.ToString(),
            Reset: true, ExpectedGeneration: Guid.Empty);
        Assert.IsType<LessonWriteResult>((await writer.SaveAsync(user, reset, default)).Value);
        Assert.IsType<LessonWriteResult>((await writer.SaveAsync(user, reset, default)).Value);

        var late = await writer.SaveAsync(user, completed with { EventId = "late" }, default);
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(late.Value).Value);
        var position = await new RecordPositionCommandHandler(writer).HandleAsync(user, lesson.LessonId,
            new RecordLessonPositionRequest("late", 80, EventId: "late-position"));
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(position.Value).Value);
        var stored = Assert.Single(repo.Progresses);
        Assert.Equal(20, stored.ProgressPercent);
        Assert.Equal(60, stored.ActiveDurationSec);
        Assert.Equal(generation, stored.TrainerGeneration);

        var summary = await new GetRewardsSummaryQueryHandler(reader).HandleAsync(user, DefaultPrefs);
        var dashboard = await new GetDashboardQueryHandler(reader).HandleAsync(user, DefaultPrefs);
        var overview = await new GetProgressOverviewQueryHandler(reader).HandleAsync(user, 1, DefaultPrefs);
        Assert.Equal(summary, dashboard.Rewards);
        Assert.Equal(summary, overview.Rewards);
        Assert.Equal(0, summary.CompletedLessonsCount);
        Assert.Equal(0, overview.OverallProgressPercent);
        Assert.Equal(1, overview.CompletedLessonsInPeriod);
        Assert.Equal(XpRulesV1.LessonCompletedXp, summary.TotalXp);

        var finish = completed with { EventId = "finish-again", ExpectedGeneration = generation };
        var saved = Assert.IsType<LessonWriteResult>((await writer.SaveAsync(user, finish, default)).Value);
        Assert.True(saved.Progress.IsCompleted);
        Assert.Equal(0, saved.Completion.XpAwarded);
        Assert.Single(repo.XpTransactions);
        Assert.Equal(1, (await new GetRewardsSummaryQueryHandler(reader).HandleAsync(user, DefaultPrefs)).CompletedLessonsCount);
    }

    [Fact]
    public async Task Reset_cannot_create_a_completion_or_an_award()
    {
        var lesson = BuildLessonMeta(Guid.NewGuid(), "Trainer", 1, 1);
        var repo = new InMemoryStudentProgressRepository([lesson]);
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo), new LessonTestContext());
        var change = new LessonChange(lesson.LessonId, 100, false, 30, "end", "{}", Guid.NewGuid().ToString(),
            Reset: true, ExpectedGeneration: Guid.Empty);

        var result = await writer.SaveAsync(Guid.NewGuid(), change, default);

        Assert.IsType<ValidationFailure>(Assert.IsType<DomainFailure>(result.Value).Value);
        Assert.Empty(repo.Progresses);
        Assert.Empty(repo.Activities);
        Assert.Empty(repo.XpTransactions);
    }

    [Fact]
    public async Task Skills_count_only_relevant_lessons_and_handle_malformed_sections()
    {
        var user = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var grammar = BuildLessonMeta(Guid.NewGuid(), "Grammar", 1, 1) with
        {
            ContentJson = """{"sections":[null,{"blocks":[{"kind":"grammar-table"},{"kind":"grammar-table"}]}]}"""
        };
        var words = BuildLessonMeta(Guid.NewGuid(), "Words", 1, 2) with
        {
            ContentJson = """{"sections":[{"blocks":[{"kind":"vocabulary"}]}],"practice":{"gaps":[{}]}}"""
        };
        var broken = BuildLessonMeta(Guid.NewGuid(), "Invalid", 1, 3) with { ContentJson = "{" };
        var repo = new InMemoryStudentProgressRepository([grammar, words, broken]);
        repo.Progresses.Add(LessonProgress.Create(user, grammar.LessonId, 100, true, "{}", now));
        repo.Progresses.Add(LessonProgress.Create(user, words.LessonId, 25, false, "{}", now));
        repo.Progresses.Add(LessonProgress.Create(Guid.NewGuid(), words.LessonId, 100, true, "{}", now));
        var handler = new GetProgressOverviewQueryHandler(new StudentProgressReader(repo));

        var overview = await handler.HandleAsync(user, 7, DefaultPrefs);
        var skills = overview.Skills.ToDictionary(skill => skill.SkillKey);
        Assert.Equal(new SkillProgressDto("grammar", 100, 1, 1), skills["grammar"]);
        Assert.Equal(new SkillProgressDto("vocabulary", 25, 0, 1), skills["vocabulary"]);
        Assert.Equal(new SkillProgressDto("practice", 25, 0, 1), skills["practice"]);
        Assert.Equal(new SkillProgressDto("listening", 0, 0, 0), skills["listening"]);
        Assert.Equal(33, overview.OverallProgressPercent);
    }

    [Fact]
    public async Task Repeated_exercise_indices_do_not_displace_valid_answers_or_earn_extra_xp()
    {
        var user = Guid.NewGuid();
        var lesson = BuildLessonMeta(Guid.NewGuid(), "Lesson", 1, 1) with
        {
            ContentJson = """{"sections":[{}],"practice":{"gaps":[{},{}],"translations":[{},{}]}}"""
        };
        var repo = new InMemoryStudentProgressRepository([lesson]);
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo), new LessonTestContext());
        const string state = """{"gapSolved":[0,0,-1,1,2],"translationSolved":[1,1,1,0]}""";
        var change = new LessonChange(lesson.LessonId, 20, false, 0, "practice", state, "first");
        var saved = Assert.IsType<LessonWriteResult>((await writer.SaveAsync(user, change, default)).Value);
        var again = Assert.IsType<LessonWriteResult>((await writer.SaveAsync(user, change with { EventId = "again" }, default)).Value);

        Assert.Equal(4 * XpRulesV1.LessonExerciseXp, saved.Completion.XpAwarded);
        Assert.Equal(0, again.Completion.XpAwarded);
        Assert.Equal(4, repo.XpTransactions.Count);
        var dashboard = await new GetDashboardQueryHandler(new StudentProgressReader(repo)).HandleAsync(user, DefaultPrefs);
        Assert.Equal(1, dashboard.Rewards.WeeklyActiveDays);
        Assert.Single(dashboard.RecentActivity);
    }

    [Fact]
    public async Task One_day_chart_keeps_weekly_activity_and_sums_seconds_before_rounding()
    {
        var user = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 5, 10, 12, 0, 0, TimeSpan.Zero);
        var repo = new InMemoryStudentProgressRepository([]);
        var language = LanguageCode.FromTrusted(DefaultPrefs.ActiveTargetLanguage);
        foreach (var offset in new[] { -7, -1, 0 })
        {
            var time = now.AddDays(offset);
            repo.Activities.Add(LearningActivity.Create(user, null, language, LearningActivityKind.LessonStudy,
                time, DateOnly.FromDateTime(time.UtcDateTime), DefaultPrefs.Timezone, 35, Guid.NewGuid().ToString()));
        }
        var handler = new GetProgressOverviewQueryHandler(new StudentProgressReader(repo, new FixedTimeProvider(now)));
        var daily = await handler.HandleAsync(user, 1, DefaultPrefs);
        var weekly = await handler.HandleAsync(user, 7, DefaultPrefs);

        Assert.Single(daily.ActivitySeries);
        Assert.Equal(2, daily.Rewards.WeeklyActiveDays);
        Assert.Equal(0, daily.StudyMinutesInPeriod);
        Assert.Equal(1, weekly.StudyMinutesInPeriod);
        Assert.Equal(daily.Rewards, weekly.Rewards);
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
        var getDashboardQuery = new GetDashboardQueryHandler(new StudentProgressReader(fakeRepo, clock));
        var getProgressOverviewQuery = new GetProgressOverviewQueryHandler(new StudentProgressReader(fakeRepo, clock));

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
        var getDashboardQuery = new GetDashboardQueryHandler(new StudentProgressReader(fakeRepo, clock));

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

    [Fact]
    public async Task PageBuilderV2_InteractiveBlocks_AwardIdempotentXp_And_PassiveTimeDoesNotAdvanceStreak()
    {
        var lessonId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();
        var v2Meta = BuildLessonMeta(lessonId, "Page Builder V2", 1, 1) with
        {
            ContentJson = """
            {
              "schema": "langlab.lesson.v2",
              "sections": [
                {
                  "id": "sec-1",
                  "blocks": [
                    { "kind": "practice", "practice": { "gaps": [{}], "translations": [{}] } },
                    { "kind": "quiz", "quiz": [{ "options": ["a", "b"] }] },
                    { "kind": "true-false", "trueFalse": [{ "statement": "Hola", "isTrue": true }] },
                    { "kind": "categorize", "categorize": { "categories": ["A"], "items": [{ "text": "x", "categoryIndex": 0 }] } },
                    { "kind": "listening", "listening": { "transcript": "Hola", "questions": [{ "options": ["x", "y"] }] } },
                    { "kind": "mission", "mission": { "criteria": ["c1"] } }
                  ]
                }
              ]
            }
            """
        };

        var repo = new InMemoryStudentProgressRepository([v2Meta]);
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 5, 11, 12, 0, 0, TimeSpan.Zero));
        var writer = new LessonProgressWriter(repo, new StudentRewards(repo, clock), new LessonTestContext(dailyGoalPoints: 40));

        // 1. Passive time-only heartbeat (0 tasks completed) must NOT advance streak or award XP
        var passive = Assert.IsType<LessonWriteResult>((await writer.SaveAsync(
            userId, new LessonChange(lessonId, 0, false, 90, null, "{}", "passive-1"), default)).Value);
        Assert.Equal(0, passive.Completion.XpAwarded);
        Assert.Equal(0, passive.Completion.CurrentStreak);
        Assert.Equal(0, passive.Position.TodayPoints);
        Assert.Equal(LearningActivityKind.ProgressSaved, Assert.Single(repo.Activities).Kind);

        // 2. Completing v2 interactive blocks awards exact idempotent XP, advances streak, and triggers daily point goal bonus
        const string solvedState = """
        {
          "gapSolved": [0],
          "translationSolved": [0],
          "quizAnswers": { "0": 1 },
          "trueFalseAnswers": { "0": true },
          "categorizeSolved": [0],
          "listeningAnswers": { "0": 0 },
          "missionCriteria": [0]
        }
        """;
        var solved = Assert.IsType<LessonWriteResult>((await writer.SaveAsync(
            userId, new LessonChange(lessonId, 80, false, 30, "handbook-mission", solvedState, "solve-1"), default)).Value);
        var expectedXp = XpRulesV1.LessonExerciseXp * 3 + XpRulesV1.LessonQuizQuestionXp * 2 + XpRulesV1.LessonGameXp + XpRulesV1.LessonMissionXp;
        Assert.Equal(expectedXp, solved.Completion.XpAwarded);
        Assert.Equal(XpRulesV1.DailyGoalMetXp, solved.Completion.DailyGoalBonusXp);
        Assert.Equal(1, solved.Completion.CurrentStreak);
        Assert.True(solved.Position.DailyGoalMetToday);
        Assert.Equal(expectedXp + XpRulesV1.DailyGoalMetXp, solved.Position.TodayPoints);

        // 3. Re-saving the same state never double-awards XP
        var replay = Assert.IsType<LessonWriteResult>((await writer.SaveAsync(
            userId, new LessonChange(lessonId, 80, false, 15, "handbook-mission", solvedState, "solve-2"), default)).Value);
        Assert.Equal(0, replay.Completion.XpAwarded);
        Assert.Equal(0, replay.Completion.DailyGoalBonusXp);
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
}
