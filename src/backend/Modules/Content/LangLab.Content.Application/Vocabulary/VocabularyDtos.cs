using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Vocabulary;

public sealed record LexemeLookupDto(
    string Term,
    string Lemma,
    string TargetLanguage,
    string Translation,
    string PartOfSpeech,
    string LevelCode,
    string? PronunciationIpa,
    string? GrammarNote,
    string ContextExample,
    string Source,
    Guid? LexemeId,
    Guid? SavedUserWordId);

// --- Learning Path & Enrollments (#21 [L02]) ---

public sealed record EnrollCourseRequest(Guid CourseId);

public sealed record CourseEnrollmentDto(
    Guid EnrollmentId,
    Guid CourseId,
    string CourseSlug,
    string CourseTitle,
    string TargetLanguage,
    string LevelCode,
    DateTimeOffset StartedAtUtc,
    bool NewlyEnrolled);

public sealed record LearningPathLessonItemDto(
    Guid LessonId,
    string Slug,
    string Title,
    string Summary,
    int Position,
    bool IsCompleted,
    int ProgressPercent,
    int LexemeCount);

public sealed record LearningPathModuleDto(
    Guid ModuleId,
    string Title,
    string Summary,
    int Position,
    string Status, // Completed | Active | Locked
    int TotalLessons,
    int CompletedLessons,
    int ProgressPercent,
    Guid? NextLessonId,
    IReadOnlyList<LearningPathLessonItemDto> Lessons);

public sealed record CefrLevelNodeDto(
    string LevelCode,
    string? CourseSlug,
    Guid? CourseId,
    string? CourseTitle,
    string Status, // Completed | Active | Available | Upcoming
    int ProgressPercent);

public sealed record LearningPathDto(
    string TargetLanguage,
    Guid? ActiveCourseId,
    string? ActiveCourseSlug,
    string? ActiveCourseTitle,
    string? ActiveCourseSummary,
    string? ActiveCourseLevelCode,
    bool IsEnrolled,
    int OverallProgressPercent,
    int CompletedModulesCount,
    int InProgressModulesCount,
    int RemainingModulesCount,
    Guid? NextLessonId,
    string? NextLessonTitle,
    string? NextModuleTitle,
    IReadOnlyList<CefrLevelNodeDto> Levels,
    IReadOnlyList<LearningPathModuleDto> Modules);

// --- Lexeme & Lesson Vocabulary (#113 [L02a], #21 [L02]) ---

public sealed record LessonLexemeItemDto(
    Guid LexemeId,
    string Lemma,
    string PartOfSpeech,
    string LevelCode,
    string? PronunciationIpa,
    string GrammarAttributesJson,
    string Translation,
    string? Notes,
    string ContextExample,
    int Position,
    Guid? SavedUserWordId);

public sealed record AdminLexemeDto(
    Guid Id,
    string TargetLanguage,
    string Lemma,
    string NormalizedLemma,
    string PartOfSpeech,
    string LevelCode,
    string GrammarAttributesJson,
    string? PronunciationIpa,
    IReadOnlyDictionary<string, string> Translations);

public sealed record CreateAdminLexemeRequest(
    string TargetLanguage,
    string Lemma,
    string PartOfSpeech,
    string LevelCode,
    string TranslationUk,
    string TranslationEn,
    string? Notes = null,
    string? GrammarAttributesJson = null,
    string? PronunciationIpa = null);

public sealed record LessonLexemeBindingItem(
    Guid LexemeId,
    string ContextExample);

public sealed record ReplaceLessonLexemesRequest(
    IReadOnlyList<LessonLexemeBindingItem> Items);

// --- Personal Dictionary & FSRS-5 Reviews (#34 [V01], #35 [V02]) ---

public sealed record UserWordDto(
    Guid Id,
    string TargetLanguage,
    Guid? LexemeId,
    string Lemma,
    string Translation,
    string Example,
    string Topic,
    string LevelCode,
    string PartOfSpeech,
    string? PronunciationIpa,
    WordSourceType SourceType,
    string? SourceId,
    bool IsFavorite,
    SrsCardState SrsState,
    DateTimeOffset DueAtUtc,
    double IntervalDays,
    int Repetitions,
    bool IsDue,
    bool IsMastered,
    DateTimeOffset CreatedAtUtc);

public sealed record DictionarySummaryDto(
    int TotalWords,
    int DueCount,
    int MasteredCount,
    int AddedThisWeek);

public sealed record DictionaryResponseDto(
    string TargetLanguage,
    DictionarySummaryDto Summary,
    IReadOnlyList<string> Topics,
    IReadOnlyList<UserWordDto> Items);

public sealed record SaveUserWordRequest(
    Guid? LexemeId = null,
    string? TargetLanguage = null,
    string? Lemma = null,
    string? Translation = null,
    string? Example = null,
    string? Topic = null,
    string? LevelCode = null,
    string? PartOfSpeech = null,
    string? PronunciationIpa = null,
    WordSourceType SourceType = WordSourceType.Manual,
    string? SourceId = null);

public sealed record PatchUserWordRequest(
    string? Translation = null,
    string? Example = null,
    string? Topic = null,
    string? LevelCode = null,
    bool? IsFavorite = null);

public sealed record SrsIntervalPreviewDto(
    double AgainMinutes,
    double HardDays,
    double GoodDays,
    double EasyDays);

public sealed record DueReviewCardDto(
    Guid UserWordId,
    string TargetLanguage,
    string Lemma,
    string Translation,
    string Example,
    string ClozeSentence,
    string Topic,
    string LevelCode,
    string PartOfSpeech,
    string? PronunciationIpa,
    bool IsFavorite,
    SrsCardState State,
    int Repetitions,
    int Lapses,
    DateTimeOffset DueAtUtc,
    SrsIntervalPreviewDto Intervals);

public sealed record DueReviewsQueueDto(
    string TargetLanguage,
    string AlgorithmVersion,
    int TotalDueCount,
    int TotalWordsCount,
    IReadOnlyList<DueReviewCardDto> Cards);

public sealed record RateReviewCardRequest(
    string RequestId,
    SrsRating Rating);

public sealed record RateReviewCardResponse(
    Guid UserWordId,
    SrsRating Rating,
    string AlgorithmVersion,
    SrsCardState NextState,
    DateTimeOffset PreviousDueAtUtc,
    DateTimeOffset NextDueAtUtc,
    double NewIntervalDays,
    bool DuplicateRequest);

public sealed record CompleteSrsSessionRequest(
    string SessionKey,
    int ReviewedCount,
    int DurationSeconds = 60);

public sealed record CompleteSrsSessionResponse(
    int ReviewedCount,
    int XpAwarded,
    int DailyGoalBonusXp,
    int TotalXp,
    int CurrentStreak);
