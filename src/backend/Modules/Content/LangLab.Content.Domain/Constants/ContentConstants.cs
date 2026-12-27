using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Constants;

public static class ContentSchema
{
    public const string Name = "content";
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";
}

public static class CourseAccess
{
    public static bool IsFreeLevel(string level) =>
        string.Equals(level, "A1", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(level, "A2", StringComparison.OrdinalIgnoreCase);
}

public static class ContentLimits
{
    public const int ProgressWriteAttempts = 4;
    public const int OfflineBatchMaxSize = 100;
    public const int OfflineEventIdMinLength = 4;
    public const int LanguageCodeMaxLength = 16;
    public const int DefaultVariantMaxLength = 32;
    public const int NativeNameMaxLength = 64;
    public const int LevelScaleMaxLength = 32;
    public const int AccentColorMaxLength = 16;
    public const int VoiceNameMaxLength = 128;
    public const int SttLocaleMaxLength = 32;
    public const int NormalizationProfileMaxLength = 64;
    public const int CoverUrlMaxLength = 512;
    public const int SourceKeyMaxLength = 256;
    public const int SourceHashMaxLength = 128;
    public const int InitialPosition = 1;
    public const int MinProgressPercent = 0;
    public const int MaxProgressPercent = 100;
    public const int MaxProgressStateJsonLength = 65536;
    public const int LastSectionIdMaxLength = 128;
    public const int EventIdMaxLength = 128;
    public const int TimezoneMaxLength = 64;
    public const int MaxActiveIntervalSeconds = 300;
    public const int DefaultDashboardPeriodDays = 7;
    public const int MaxProgressPeriodDays = 90;
    public const int MaxStreakFreezes = 2;
    public const int WeeklyDaysForFreezeReward = 5;
}

public static class XpRulesV1
{
    public const int RuleVersion = 1;
    public const int LessonSectionXp = 3;
    public const int LessonExerciseXp = 5;
    public const int LessonQuizQuestionXp = 5;
    public const int LessonGameXp = 10;
    public const int LessonMissionXp = 15;
    public const int LessonCompletedXp = 25;
    public const int PracticeCompletedXp = 15;
    public const int SrsSessionCompletedXp = 10;
    public const int DailyGoalMetXp = 10;

    public static int ActivityXp(LearningActivityKind kind) => kind switch
    {
        LearningActivityKind.LessonCompleted => LessonCompletedXp,
        LearningActivityKind.PracticeCompleted => PracticeCompletedXp,
        LearningActivityKind.SrsSessionCompleted => SrsSessionCompletedXp,
        LearningActivityKind.DailyGoalMet => DailyGoalMetXp,
        _ => 0
    };
}

public static class SpanishLanguageSeed
{
    public const string Code = "es";
    public const string DefaultVariant = "es-ES";
    public const string NativeName = "Español";
    public const string DisplayNamesJson = """{"uk":"Іспанська","en":"Spanish"}""";
    public const string LevelScale = "CEFR";
    public const string AccentColor = "#F5A623";
    public const string SpecialCharsJson = """["ñ","á","é","í","ó","ú","ü","¿","¡"]""";
    public const string TtsVoice = "es-ES-ElviraNeural";
    public const string SttLocale = "es-ES";
    public const string NormalizationProfile = "es-default";
}

public static class ContentErrorCodes
{
    public const string TranslationTargetMissing = "content.translation_target_missing";
    public const string ProgressConcurrent = "progress.concurrent";
    public const string ProgressEventReused = "progress.event_reused";
    public const string ProgressStale = "progress.stale";
    public const string OfflineConcurrent = "offline.concurrent";
    public const string ReviewStale = "review.stale";
    public const string ReviewRequestConflict = "review.request_conflict";
    public const string LanguageNotFound = "content.language.not_found";
    public const string LanguageDisabled = "content.language.disabled";
    public const string CourseNotFound = "content.course.not_found";
    public const string CourseDuplicateSlug = "content.course.duplicate_slug";
    public const string CourseCannotPublishWithoutVisibleLesson = "content.course.no_visible_lesson";
    public const string CourseVersionConflict = "content.course.version_conflict";
    public const string ModuleNotFound = "content.module.not_found";
    public const string ModuleVersionConflict = "content.module.version_conflict";
    public const string LessonNotFound = "content.lesson.not_found";
    public const string LessonDuplicateSlug = "content.lesson.duplicate_slug";
    public const string LessonVersionConflict = "content.lesson.version_conflict";
    public const string ExerciseNotFound = "content.exercise.not_found";
    public const string ExerciseInvalidPayload = "content.exercise.invalid_payload";
    public const string ExerciseVersionConflict = "content.exercise.version_conflict";
    public const string SessionNotFound = "content.session.not_found";
    public const string SessionForbidden = "content.session.forbidden";
    public const string SessionAlreadyCompleted = "content.session.already_completed";
    public const string SessionNoExercisesAvailable = "content.session.no_exercises";
    public const string SessionNoErrorsToRetry = "content.session.no_errors_to_retry";
    public const string LexemeNotFound = "content.lexeme.not_found";
    public const string LexemeDuplicate = "content.lexeme.duplicate";
    public const string UserWordNotFound = "content.vocabulary.word_not_found";
    public const string UserWordForbidden = "content.vocabulary.word_forbidden";
    public const string VocabularyDeckNotFound = "content.vocabulary.deck_not_found";
    public const string VocabularyDeckForbidden = "content.vocabulary.deck_forbidden";
    public const string VocabularyDeckLimitReached = "content.vocabulary.deck_limit_reached";
    public const string MistakesNoActiveItems = "content.mistakes.no_active_items";
    public const string GrammarTopicNotFound = "content.grammar.topic_not_found";
    public const string GrammarTopicDuplicateSlug = "content.grammar.duplicate_slug";
    public const string AchievementNotFound = "content.gamification.achievement_not_found";
    public const string AudioAssetNotFound = "content.speech.audio_not_found";
    public const string LessonCrossLanguageMoveForbidden = "content.lesson.cross_language_move_forbidden";
    public const string LessonRevisionNotFound = "content.lesson.revision_not_found";
    public const string LessonInvalidBlocks = "content.lesson.invalid_blocks";
    public const string LessonReviewWorkflowInvalid = "content.lesson.review_workflow_invalid";
    public const string MediaAssetReferenced = "content.media.referenced";
    public const string MediaAssetNotFound = "content.media.not_found";
    public const string MediaInvalidFile = "content.media.invalid_file";
    public const string MediaVirusScanFailed = "content.media.scan_failed";
    public const string ContentImportInvalid = "content.import.invalid_package";
    public const string ContentIssueNotFound = "content.issue.not_found";
}

public static class MistakeLimits
{
    public const int PromptPreviewMaxLength = 400;
    public const int AnswerPreviewMaxLength = 300;
    public const int MasteryRequiredConsecutiveCorrect = 2;
    public const int DashboardRecommendationThreshold = 3;
    public const int MicroSessionMinItems = 5;
    public const int MicroSessionMaxItems = 8;
}

public static class VocabularyLimits
{
    public const int LemmaMaxLength = 160;
    public const int PartOfSpeechMaxLength = 40;
    public const int PronunciationMaxLength = 120;
    public const int TranslationMaxLength = 300;
    public const int NotesMaxLength = 500;
    public const int ExampleMaxLength = 600;
    public const int TopicMaxLength = 100;
    public const int SourceIdMaxLength = 128;
    public const int AlgorithmVersionMaxLength = 32;
    public const int DefaultDueQueueLimit = 20;
    public const int MaxDueQueueLimit = 50;
    public const int DeckTitleMaxLength = 120;
    public const int DeckDescriptionMaxLength = 400;
    public const int DeckIconMaxLength = 32;
    public const int DeckColorMaxLength = 24;
    public const int MaxDecksPerLanguage = 50;
    public const string Fsrs5AlgorithmVersion = "FSRS-5";
}

public static class ExerciseLimits
{
    public const int MinOptionsCount = 2;
    public const int MaxOptionsCount = 8;
    public const int PromptMaxLength = 1000;
    public const int HintMaxLength = 500;
    public const int ExplanationMaxLength = 2000;
    public const int TopicMaxLength = 128;
    public const int OptionTextMaxLength = 300;
    public const int RequestIdMaxLength = 128;
    public const int ModeMaxLength = 64;
    public const int DefaultSessionSize = 8;
    public const int MaxSessionSize = 25;
    public const int SessionAbandonDays = 7;
    public const double HintScoreMultiplier = 0.75;
    public const int WeeklyPracticeGoalSessions = 5;
}
