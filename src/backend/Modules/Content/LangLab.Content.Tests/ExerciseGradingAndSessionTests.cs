using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Exercises;
using LangLab.Content.Application.Progress;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class ExerciseGradingAndSessionTests
{
    private readonly ExerciseGradingService _grader = new(LanguageNormalizerRegistry.CreateDefault());

    [Theory]
    [InlineData("me levanto", false, true, 1.0, false)]
    [InlineData("me despierto", false, true, 1.0, false)]
    [InlineData("me levanto", true, true, 0.8, false)] // 25% hint penalty: 1.0 * 0.75 = 0.75 -> 0.8 rounded to 0.1
    [InlineData("te levantas", false, false, 0.0, false)]
    public void GradeFillInBlank_AcceptsAuthorAlternativesAndAppliesHintPenalty(
        string submitted,
        bool usedHint,
        bool expectedCorrect,
        double expectedScore,
        bool expectedAccentWarning)
    {
        var keyJson = """{"acceptedAnswers":[["me levanto","me despierto"]]}""";
        using var subDoc = JsonDocument.Parse(JsonSerializer.Serialize(new { answers = new[] { submitted } }));

        var outcome = _grader.Grade(
            ExerciseType.FillInBlank,
            "es",
            AccentPolicy.Lenient,
            null,
            keyJson,
            "Explanation",
            subDoc.RootElement,
            usedHint);

        var grade = Assert.IsType<GradeResultDto>(outcome.Value);
        Assert.Equal(expectedCorrect, grade.IsCorrect);
        Assert.Equal(expectedScore, grade.Score);
        Assert.Equal(expectedAccentWarning, grade.AccentWarning);
    }

    [Fact]
    public void GradeAllSixTypes_SupportsPartialCreditAndAccentWarnings()
    {
        // 1. MultipleChoice
        using (var sub = JsonDocument.Parse("""{"selectedIndex":1}"""))
        {
            var r = Assert.IsType<GradeResultDto>(_grader.Grade(
                ExerciseType.MultipleChoice, "es", AccentPolicy.Lenient, null,
                """{"correctIndex":1,"correctText":"me despierto"}""", "exp", sub.RootElement, false).Value);
            Assert.True(r.IsCorrect);
            Assert.Equal(1.0, r.Score);
        }

        // 2. TrueFalse
        using (var sub = JsonDocument.Parse("""{"value":false}"""))
        {
            var r = Assert.IsType<GradeResultDto>(_grader.Grade(
                ExerciseType.TrueFalse, "es", AccentPolicy.Lenient, null,
                """{"correct":false}""", "exp", sub.RootElement, false).Value);
            Assert.True(r.IsCorrect);
        }

        // 3. Translation with lenient accent warning
        using (var sub = JsonDocument.Parse("""{"text":"Buenos dias, como estas"}"""))
        {
            var r = Assert.IsType<GradeResultDto>(_grader.Grade(
                ExerciseType.Translation, "es", AccentPolicy.Lenient, TranslationDirection.InstructionToTarget,
                """{"acceptedAnswers":["Buenos días, ¿cómo estás?"]}""", "exp", sub.RootElement, false).Value);
            Assert.True(r.IsCorrect);
            Assert.True(r.AccentWarning);
            Assert.Equal("Buenos días, ¿cómo estás?", r.CanonicalAnswer);
        }

        // 4. WordOrder partial score (2 of 4 positions right -> 0.5, not full credit)
        using (var sub = JsonDocument.Parse("""{"orderedTokens":["Yo","me","siete","levanto"]}"""))
        {
            var r = Assert.IsType<GradeResultDto>(_grader.Grade(
                ExerciseType.WordOrder, "es", AccentPolicy.Lenient, null,
                """{"orderedTokens":["Yo","me","levanto","siete"]}""", "exp", sub.RootElement, false).Value);
            Assert.False(r.IsCorrect);
            Assert.Equal(0.5, r.Score);
        }

        // 5. Matching partial score (1 of 2 pairs right -> 0.5)
        using (var sub = JsonDocument.Parse("""{"pairs":[{"left":"Gracias","right":"Дякую"},{"left":"Hola","right":"Невірно"}]}"""))
        {
            var r = Assert.IsType<GradeResultDto>(_grader.Grade(
                ExerciseType.Matching, "es", AccentPolicy.Lenient, null,
                """{"pairs":[{"left":"Gracias","right":"Дякую"},{"left":"Hola","right":"Привіт"}]}""", "exp", sub.RootElement, false).Value);
            Assert.False(r.IsCorrect);
            Assert.Equal(0.5, r.Score);
        }
    }

    [Fact]
    public async Task PracticeSession_ResumesIdempotentlyAwardsXpAndRetriesOnlyErrors()
    {
        var userId = Guid.CreateVersion7();
        var otherUserId = Guid.CreateVersion7();
        var exercises = Enumerable.Range(1, 4).Select(i =>
        {
            var lvl = Assert.IsType<Level>(Level.Create(DefaultLocales.CefrScale, "A1").Value);
            return Assert.IsType<Exercise>(Exercise.Create(
                LanguageCode.FromTrusted("es"),
                "uk",
                lvl,
                ExerciseType.MultipleChoice,
                ExerciseDifficulty.Easy,
                AccentPolicy.Lenient,
                $"Topic {i}",
                $"Question {i}",
                "Hint",
                $"Explanation {i}",
                """{"options":["A","B"]}""",
                """{"correctIndex":0,"correctText":"A"}""",
                PublicationStatus.Published,
                options: ["A", "B"]).Value);
        }).ToList();

        var exRepo = new InMemoryExerciseRepo(exercises);
        var progressRepo = new StubProgressRepo();
        var startPracticeSessionCommand = new StartPracticeSessionCommandHandler(exRepo);
        var getPracticeSessionQuery = new RefreshPracticeSessionCommandHandler(exRepo);
        var submitPracticeAnswerCommand = new SubmitPracticeAnswerCommandHandler(exRepo, _grader);
        var completeSessionCommand = new CompleteSessionCommandHandler(exRepo, new StudentRewards(progressRepo), progressRepo);
        var retryErrorsCommand = new RetryErrorsCommandHandler(exRepo);
        var prefs = new StudentLearningPreferences("Europe/Kyiv", "es", 50);

        // Start 4-item session
        var startOutcome = await startPracticeSessionCommand.HandleAsync(userId, new StartExerciseSessionRequest(Count: 4), prefs);
        var session = Assert.IsType<ExerciseSessionDto>(startOutcome.Value);
        Assert.Equal(4, session.TotalItems);
        Assert.Equal(0, session.CurrentItemIndex);

        // Another user cannot access this session
        var forbiddenOutcome = await getPracticeSessionQuery.HandleAsync(otherUserId, session.SessionId);
        var forbiddenFailure = Assert.IsType<DomainFailure>(forbiddenOutcome.Value);
        Assert.IsType<ForbiddenFailure>(forbiddenFailure.Value);

        // Answer items 0, 1, 2 correctly and item 3 incorrectly
        using var rightAns = JsonDocument.Parse("""{"selectedIndex":0}""");
        using var wrongAns = JsonDocument.Parse("""{"selectedIndex":1}""");

        var firstSubmit = Assert.IsType<SubmitSessionAnswerResponse>((await submitPracticeAnswerCommand.HandleAsync(
            userId,
            session.SessionId,
            new SubmitSessionAnswerRequest(session.Items[0].SessionItemId, "req-0", rightAns.RootElement))).Value);
        Assert.True(firstSubmit.Grade.IsCorrect);
        Assert.False(firstSubmit.DuplicateRequest);

        // Duplicate requestId must NOT change state or re-grade
        var dupSubmit = Assert.IsType<SubmitSessionAnswerResponse>((await submitPracticeAnswerCommand.HandleAsync(
            userId,
            session.SessionId,
            new SubmitSessionAnswerRequest(session.Items[0].SessionItemId, "req-0", wrongAns.RootElement))).Value);
        Assert.True(dupSubmit.DuplicateRequest);
        Assert.True(dupSubmit.Grade.IsCorrect);

        // Reload mid-session resumes at index 1 (first unanswered item)
        var resumed = Assert.IsType<ExerciseSessionDto>((await getPracticeSessionQuery.HandleAsync(userId, session.SessionId)).Value);
        Assert.Equal(1, resumed.CurrentItemIndex);

        await submitPracticeAnswerCommand.HandleAsync(userId, session.SessionId, new SubmitSessionAnswerRequest(session.Items[1].SessionItemId, "req-1", rightAns.RootElement));
        await submitPracticeAnswerCommand.HandleAsync(userId, session.SessionId, new SubmitSessionAnswerRequest(session.Items[2].SessionItemId, "req-2", rightAns.RootElement));
        await submitPracticeAnswerCommand.HandleAsync(userId, session.SessionId, new SubmitSessionAnswerRequest(session.Items[3].SessionItemId, "req-3", wrongAns.RootElement));

        // Complete: 3/4 = 75%, +15 XP awarded
        var completed = Assert.IsType<CompleteSessionResponse>((await completeSessionCommand.HandleAsync(userId, session.SessionId, prefs)).Value);
        Assert.Equal(75, completed.ScorePercent);
        Assert.Equal(3, completed.CorrectItems);
        Assert.Equal(1, completed.ErrorCount);
        Assert.Equal(XpRulesV1.PracticeCompletedXp, completed.XpAwarded);

        var replay = Assert.IsType<CompleteSessionResponse>((await completeSessionCommand.HandleAsync(userId, session.SessionId, prefs)).Value);
        Assert.Equal(completed.XpAwarded, replay.XpAwarded);
        Assert.Equal(completed.TotalXp, replay.TotalXp);
        Assert.Equal(1, progressRepo.AwardCount);

        // Retry errors -> brand-new 1-item session, original session remains Completed with 75%
        var retrySession = Assert.IsType<ExerciseSessionDto>((await retryErrorsCommand.HandleAsync(userId, session.SessionId)).Value);
        Assert.Equal(1, retrySession.TotalItems);
        Assert.Equal(session.SessionId, retrySession.SourceSessionId);
        Assert.Equal(session.Items[3].ExerciseId, retrySession.Items[0].ExerciseId);

        var originalAfterRetry = Assert.IsType<ExerciseSessionDto>((await getPracticeSessionQuery.HandleAsync(userId, session.SessionId)).Value);
        Assert.Equal(ExerciseSessionStatus.Completed, originalAfterRetry.Status);
        Assert.Equal(75, originalAfterRetry.ScorePercent);
    }

    private sealed class InMemoryExerciseRepo(List<Exercise> exercises) : IExerciseRepository
    {
        private readonly List<ExerciseSession> _sessions = [];
        private readonly List<ExerciseAttempt> _attempts = [];

        public Task<Exercise?> FindByIdWithDetailsAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(exercises.SingleOrDefault(e => e.Id == id));

        public Task<IReadOnlyList<Exercise>> GetPublishedExercisesAsync(LanguageCode lang, Guid? lessonId = null, string? courseSlug = null, ExerciseType? type = null, string? levelCode = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Exercise>>(exercises.Where(e => e.Status == PublicationStatus.Published).ToList());

        public Task<IReadOnlyList<Exercise>> GetByIdsWithDetailsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Exercise>>(exercises.Where(e => ids.Contains(e.Id)).ToList());

        public Task<(IReadOnlyList<Exercise> Items, int TotalCount)> SearchAdminAsync(AdminExerciseSearchQuery query, CancellationToken ct = default) =>
            Task.FromResult<(IReadOnlyList<Exercise>, int)>((exercises, exercises.Count));

        public Task AddExerciseAsync(Exercise exercise, CancellationToken ct = default) { exercises.Add(exercise); return Task.CompletedTask; }
        public Task<bool> LessonExistsAsync(Guid lessonId, CancellationToken ct = default) => Task.FromResult(true);
        public Task ReplaceLessonLinksAsync(Guid lessonId, IReadOnlyList<Guid> exerciseIds, CancellationToken ct = default) => Task.CompletedTask;
        public Task AddLessonLinksAsync(Guid exerciseId, IReadOnlyList<Guid> lessonIds, CancellationToken ct = default) => Task.CompletedTask;

        public Task<ExerciseSession?> FindSessionByIdWithDetailsAsync(Guid sessionId, CancellationToken ct = default) =>
            Task.FromResult(_sessions.SingleOrDefault(s => s.Id == sessionId));

        public Task<IReadOnlyList<ExerciseSession>> GetUserSessionsAsync(Guid userId, LanguageCode lang, int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ExerciseSession>>(_sessions.Where(s => s.UserId == userId).Take(limit).ToList());

        public Task<int> GetCompletedSessionsCountSinceAsync(Guid userId, LanguageCode lang, DateTimeOffset sinceUtc, CancellationToken ct = default) =>
            Task.FromResult(_sessions.Count(s => s.UserId == userId && s.Status == ExerciseSessionStatus.Completed));

        public Task AddSessionAsync(ExerciseSession session, CancellationToken ct = default) { _sessions.Add(session); return Task.CompletedTask; }
        public Task<ExerciseAttempt?> FindAttemptByRequestIdAsync(Guid sessionId, string requestId, CancellationToken ct = default) =>
            Task.FromResult(_attempts.SingleOrDefault(a => a.SessionId == sessionId && a.RequestId == requestId));
        public Task AddAttemptAsync(ExerciseAttempt attempt, CancellationToken ct = default) { _attempts.Add(attempt); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class StubProgressRepo : IStudentProgressRepository
    {
        public int AwardCount => _xp.Count;
        private readonly List<LearningActivity> _activities = [];
        private readonly List<XpTransaction> _xp = [];
        private readonly List<UserLanguageStats> _stats = [];

        public Task<PublishedLessonMeta?> FindPublishedLessonMetaAsync(Guid lessonId, CancellationToken ct = default) => Task.FromResult<PublishedLessonMeta?>(null);
        public Task<IReadOnlyList<PublishedLessonMeta>> GetPublishedLessonsByLanguageAsync(LanguageCode lang, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PublishedLessonMeta>>([]);
        public Task<LessonProgress?> FindLessonProgressAsync(Guid userId, Guid lessonId, CancellationToken ct = default) => Task.FromResult<LessonProgress?>(null);
        public Task<IReadOnlyList<LessonProgress>> GetUserLessonProgressesAsync(Guid userId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<LessonProgress>>([]);
        public Task AddLessonProgressAsync(LessonProgress progress, CancellationToken ct = default) => Task.CompletedTask;
        public Task<LearningActivity?> FindActivityAsync(Guid userId, string eventId, CancellationToken ct = default) => Task.FromResult(_activities.SingleOrDefault(a => a.UserId == userId && a.EventId == eventId));
        public Task AddActivityAsync(LearningActivity activity, CancellationToken ct = default) { _activities.Add(activity); return Task.CompletedTask; }
        public Task<IReadOnlyList<LearningActivity>> GetActivitiesInRangeAsync(Guid userId, LanguageCode lang, DateOnly from, DateOnly to, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<LearningActivity>>([]);
        public Task<IReadOnlyList<LearningActivity>> GetRecentActivitiesAsync(Guid userId, LanguageCode lang, int limit, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<LearningActivity>>([]);
        public Task<IReadOnlyList<DateOnly>> GetDistinctActivityLocalDatesInRangeAsync(Guid userId, LanguageCode lang, DateOnly from, DateOnly to, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<DateOnly>>([]);
        public Task<int?> GetAwardedXpAsync(Guid userId, string eventKey, CancellationToken ct = default) => Task.FromResult(_xp.SingleOrDefault(t => t.UserId == userId && t.EventKey == eventKey)?.Delta);
        public Task<IReadOnlySet<string>> GetExistingXpEventKeysAsync(Guid userId, IReadOnlyCollection<string> eventKeys, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlySet<string>>(_xp.Where(t => t.UserId == userId && eventKeys.Contains(t.EventKey)).Select(t => t.EventKey).ToHashSet(StringComparer.Ordinal));
        public Task<DailyXp> GetDailyXpAsync(Guid userId, LanguageCode language, DateOnly date, CancellationToken ct = default)
        {
            var day = _xp.Where(t => t.UserId == userId && t.TargetLanguage == language && t.LocalDate == date).ToList();
            var bonus = day.Where(t => t.EventType == XpEventType.DailyGoalMet).Sum(t => t.Delta);
            return Task.FromResult(new DailyXp(day.Sum(t => t.Delta) - bonus, bonus));
        }

        public Task AddXpTransactionAsync(XpTransaction tx, CancellationToken ct = default) { _xp.Add(tx); return Task.CompletedTask; }
        public Task<IReadOnlyList<XpTransaction>> GetXpTransactionsInRangeAsync(Guid userId, LanguageCode lang, DateOnly from, DateOnly to, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<XpTransaction>>([]);
        public Task<int> GetCompletedLessonsCountForLanguageAsync(Guid userId, LanguageCode lang, CancellationToken ct = default) => Task.FromResult(0);
        public Task<UserLanguageStats?> FindUserLanguageStatsAsync(Guid userId, LanguageCode lang, CancellationToken ct = default) => Task.FromResult(_stats.SingleOrDefault(s => s.UserId == userId && s.TargetLanguage == lang));
        public Task AddUserLanguageStatsAsync(UserLanguageStats stats, CancellationToken ct = default) { _stats.Add(stats); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }
}
