using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Progress;
using LangLab.Content.Application.Vocabulary.LearningPaths;
using LangLab.Content.Application.Vocabulary.Lexemes;
using LangLab.Content.Application.Vocabulary.PersonalDictionary;
using LangLab.Content.Application.Vocabulary.Reviews;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class VocabularyAndLearningPathTests
{
    [Fact]
    public async Task EnrollAsync_DoubleClickCreatesSingleEnrollment()
    {
        var course = CreatePublishedCourse();
        var repo = new InMemoryVocabularyRepo([course]);
        var handler = new EnrollInCourseCommandHandler(repo);
        var userId = Guid.CreateVersion7();

        var first = Assert.IsType<CourseEnrollmentDto>((await handler.HandleAsync(userId, course.Id)).Value);
        var second = Assert.IsType<CourseEnrollmentDto>((await handler.HandleAsync(userId, course.Id)).Value);

        Assert.True(first.NewlyEnrolled);
        Assert.False(second.NewlyEnrolled);
        Assert.Equal(first.EnrollmentId, second.EnrollmentId);
        Assert.Single(repo.Enrollments);
    }

    [Fact]
    public async Task VocabularyAndFsrs5_ExcludesFutureCardsIsIdempotentAndEnforcesOwnership()
    {
        var userA = Guid.CreateVersion7();
        var userB = Guid.CreateVersion7();
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(now);

        var repo = new InMemoryVocabularyRepo([]);
        var progressRepo = new StubProgressRepo();
        var saveWordCommand = new SaveWordCommandHandler(repo, clock);
        var patchWordCommand = new PatchWordCommandHandler(repo, clock);
        var deleteWordCommand = new DeleteWordCommandHandler(repo);
        var catalog = new CreateAdminLexemeCommandHandler(repo, LanguageNormalizerRegistry.CreateDefault());
        var getDueReviewsQuery = new GetDueReviewsQueryHandler(repo, clock);
        var rateCardCommand = new RateCardCommandHandler(repo, clock);
        var completeSrsSessionCommand = new CompleteSrsSessionCommandHandler(new StudentRewards(progressRepo, clock), progressRepo);

        // Admin lexeme creation prevents duplicates by (targetLanguage, normalizedLemma, partOfSpeech)
        var lex1 = Assert.IsType<AdminLexemeDto>((await catalog.HandleAsync(
            new CreateAdminLexemeRequest("es", "la ciudad", "noun", "A1", "місто", "city"))).Value);
        var dupLex = Assert.IsType<DomainFailure>((await catalog.HandleAsync(
            new CreateAdminLexemeRequest("es", "  LA   CIUDAD ", "noun", "A1", "місто", "city"))).Value);
        Assert.IsType<ConflictFailure>(dupLex.Value);

        // Save lexeme to User A's dictionary twice -> idempotent single UserWord
        var word1 = Assert.IsType<UserWordDto>((await saveWordCommand.HandleAsync(
            userA, new SaveUserWordRequest(LexemeId: lex1.Id), "es", "uk")).Value);
        var word1Again = Assert.IsType<UserWordDto>((await saveWordCommand.HandleAsync(
            userA, new SaveUserWordRequest(LexemeId: lex1.Id), "es", "uk")).Value);
        Assert.Equal(word1.Id, word1Again.Id);

        // User B cannot edit or delete User A's word
        var forbiddenPatch = Assert.IsType<DomainFailure>((await patchWordCommand.HandleAsync(
            userB, word1.Id, new PatchUserWordRequest(Translation: "hacked"))).Value);
        Assert.IsType<ForbiddenFailure>(forbiddenPatch.Value);

        var forbiddenDelete = Assert.IsType<DomainFailure>((await deleteWordCommand.HandleAsync(userB, word1.Id)).Value);
        Assert.IsType<ForbiddenFailure>(forbiddenDelete.Value);

        // Due queue contains word1 right now
        var dueBefore = await getDueReviewsQuery.HandleAsync(userA, "es");
        Assert.Single(dueBefore.Cards);

        var missingRequestId = await rateCardCommand.HandleAsync(userA, word1.Id, new RateReviewCardRequest(" ", SrsRating.Easy));
        Assert.IsType<ValidationFailure>(Assert.IsType<DomainFailure>(missingRequestId.Value).Value);

        // Rate word1 Easy -> moves DueAtUtc 7 days into the future
        var rated = Assert.IsType<RateReviewCardResponse>((await rateCardCommand.HandleAsync(
            userA, word1.Id, new RateReviewCardRequest("req-srs-1", SrsRating.Easy))).Value);
        Assert.False(rated.DuplicateRequest);
        Assert.True(rated.NewIntervalDays >= 7.0);

        // Duplicate requestId returns identical result without re-scheduling
        var ratedDup = Assert.IsType<RateReviewCardResponse>((await rateCardCommand.HandleAsync(
            userA, word1.Id, new RateReviewCardRequest("req-srs-1", SrsRating.Easy))).Value);
        var changed = await rateCardCommand.HandleAsync(userA, word1.Id, new RateReviewCardRequest("req-srs-1", SrsRating.Again));
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(changed.Value).Value);
        Assert.True(ratedDup.DuplicateRequest);
        Assert.Equal(SrsRating.Easy, ratedDup.Rating);

        // Future DueAt card no longer appears in today's due queue
        var dueAfter = await getDueReviewsQuery.HandleAsync(userA, "es");
        Assert.Empty(dueAfter.Cards);

        // Complete SRS session -> awards +10 XP idempotently
        var prefs = new StudentLearningPreferences("Europe/Kyiv", "es", 50);
        var srsDone = await completeSrsSessionCommand.HandleAsync(userA, new CompleteSrsSessionRequest("sess-1", 1, 45), prefs);
        Assert.Equal(XpRulesV1.SrsSessionCompletedXp, Assert.IsType<CompleteSrsSessionResponse>(srsDone.Value).XpAwarded);
    }

    [Fact]
    public async Task SaveWordAsync_AllowsEmptyTopicPartOfSpeechAndExample()
    {
        var userId = Guid.CreateVersion7();
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var clock = new FixedTimeProvider(now);
        var repo = new InMemoryVocabularyRepo([]);
        var dictionary = new SaveWordCommandHandler(repo, clock);

        var outcome = await dictionary.HandleAsync(
            userId,
            new SaveUserWordRequest(
                TargetLanguage: "es",
                Lemma: "¿Cómo está usted?",
                Translation: "Як ви себе почуваєте? (ввічливо)",
                Example: null,
                Topic: null,
                PartOfSpeech: null),
            "es",
            "uk");

        var saved = Assert.IsType<UserWordDto>(outcome.Value);
        Assert.Equal("¿Cómo está usted?", saved.Lemma);
        Assert.Equal("Як ви себе почуваєте? (ввічливо)", saved.Translation);
        Assert.Equal(string.Empty, saved.Topic);
        Assert.Equal(string.Empty, saved.PartOfSpeech);
        Assert.Equal(string.Empty, saved.Example);
    }

    private static Course CreatePublishedCourse()
    {
        var slug = Assert.IsType<Slug>(Slug.Create("spanish-starter-a1").Value);
        var lvl = Assert.IsType<Level>(Level.Create(DefaultLocales.CefrScale, "A1").Value);
        var course = Assert.IsType<Course>(Course.Create(slug, LanguageCode.FromTrusted("es"), "uk", lvl, "Spanish A1", "Intro").Value);
        course.Publish(hasPublishedLessonInPublishedModule: true, expectedVersion: 1);
        return course;
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class InMemoryVocabularyRepo(List<Course> courses) : IVocabularyReviewRepository, ILexemeCatalogRepository, IPersonalDictionaryRepository, ILearningPathRepository
    {
        public List<CourseEnrollment> Enrollments { get; } = [];
        public List<Lexeme> Lexemes { get; } = [];
        public List<UserWord> UserWords { get; } = [];
        public List<WordReviewEvent> ReviewEvents { get; } = [];

        public Task<Course?> FindPublishedCourseAsync(Guid courseId, CancellationToken ct = default) =>
            Task.FromResult(courses.SingleOrDefault(c => c.Id == courseId && c.Status == PublicationStatus.Published));
        public Task<IReadOnlyList<PathCourse>> GetPublishedPathsAsync(LanguageCode lang, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PathCourse>>(courses.Where(c => c.TargetLanguage == lang)
                .Select(c => new PathCourse(c.Id, c.Slug, c.Title, c.Summary, c.LevelCode,
                    c.Modules.Where(m => m.Status == PublicationStatus.Published)
                        .Select(m => new PathModule(m.Id, m.Title, m.Summary, m.Position,
                            m.Lessons.Where(l => l.Status == PublicationStatus.Published)
                                .Select(l => new PathLesson(l.Id, l.Slug, l.Title, l.Summary, l.Position)).ToList())).ToList())).ToList());
        public Task<IReadOnlyList<CourseEnrollment>> GetUserEnrollmentsAsync(Guid userId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CourseEnrollment>>(Enrollments.Where(e => e.UserId == userId).ToList());
        public Task<CourseEnrollment?> FindEnrollmentAsync(Guid userId, Guid courseId, CancellationToken ct = default) =>
            Task.FromResult(Enrollments.SingleOrDefault(e => e.UserId == userId && e.CourseId == courseId));
        public Task AddEnrollmentAsync(CourseEnrollment enrollment, CancellationToken ct = default) { Enrollments.Add(enrollment); return Task.CompletedTask; }
        public Task<IReadOnlyList<PathProgress>> GetUserLessonProgressesAsync(Guid userId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PathProgress>>([]);

        public Task<IReadOnlyList<Lexeme>> SearchLexemesAsync(LanguageCode lang, string? query, int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Lexeme>>(Lexemes.Where(l => l.TargetLanguage == lang).Take(limit).ToList());
        public Task<Lexeme?> FindLexemeByIdAsync(Guid lexemeId, CancellationToken ct = default) =>
            Task.FromResult(Lexemes.SingleOrDefault(l => l.Id == lexemeId));
        public Task<Lexeme?> FindLexemeByNormalizedAsync(LanguageCode lang, string normalizedLemma, string pos, CancellationToken ct = default) =>
            Task.FromResult(Lexemes.SingleOrDefault(l => l.TargetLanguage == lang && l.NormalizedLemma == normalizedLemma && l.PartOfSpeech == pos));
        public Task AddLexemeAsync(Lexeme lexeme, CancellationToken ct = default) { Lexemes.Add(lexeme); return Task.CompletedTask; }
        public Task<bool> IsPublishedLessonAsync(Guid lessonId, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> LessonExistsAsync(Guid lessonId, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<(LessonLexeme Link, Lexeme Lexeme)>> GetLessonLexemesAsync(Guid lessonId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<(LessonLexeme, Lexeme)>>([]);
        public Task<IReadOnlyDictionary<Guid, int>> GetLexemeCountsByLessonIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, int>>(new Dictionary<Guid, int>());
        public Task ReplaceLessonLexemesAsync(Guid lessonId, IReadOnlyList<(Guid LexemeId, string ContextExample)> items, CancellationToken ct = default) => Task.CompletedTask;

        public Task<IReadOnlyList<UserWord>> GetUserWordsAsync(Guid userId, LanguageCode lang, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<UserWord>>(UserWords.Where(w => w.UserId == userId && w.TargetLanguage == lang).ToList());
        public Task<UserWord?> FindUserWordByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(UserWords.SingleOrDefault(w => w.Id == id));
        public Task<UserWord?> FindUserWordByLexemeAsync(Guid userId, Guid lexemeId, CancellationToken ct = default) =>
            Task.FromResult(UserWords.SingleOrDefault(w => w.UserId == userId && w.LexemeId == lexemeId));
        public Task AddUserWordAsync(UserWord word, CancellationToken ct = default) { UserWords.Add(word); return Task.CompletedTask; }
        public Task RemoveUserWordAsync(UserWord word, CancellationToken ct = default) { UserWords.Remove(word); return Task.CompletedTask; }
        public Task<WordReviewEvent?> FindReviewEventByRequestIdAsync(Guid userId, string requestId, CancellationToken ct = default) =>
            Task.FromResult(ReviewEvents.SingleOrDefault(e => e.UserId == userId && e.RequestId == requestId));
        public Task AddReviewEventAsync(WordReviewEvent ev, CancellationToken ct = default) { ReviewEvents.Add(ev); return Task.CompletedTask; }
        public Task<bool> TrySaveReviewAsync(CancellationToken ct) => Task.FromResult(true);
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class StubProgressRepo : IStudentProgressRepository
    {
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
