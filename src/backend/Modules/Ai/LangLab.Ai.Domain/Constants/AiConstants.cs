namespace LangLab.Ai.Domain.Constants;

public static class AiSchema
{
    public const string Name = "ai";
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";
}

public static class AgentGenerationLimits
{
    public const float MinTemperature = 0f;
    public const float MaxTemperature = 1.5f;
    public const float DefaultTemperature = 0.2f;
    public const int MinOutputTokens = 64;
    public const int MaxOutputTokens = 4096;
    public const int DefaultOutputTokens = 700;
}

public static class AiLearningDefaults
{
    public const string Level = "A2";
    public const string TutorMode = "practice";
    public const string WritingType = "essay";
    public const string ExerciseType = "Mixed";
    public const int ExerciseCount = 5;

    public static IReadOnlyList<string> TutorModes { get; } = [TutorMode, "grammar", "conversation", "correction"];
    public static IReadOnlyList<string> WritingTypes { get; } = [WritingType, "email", "message", "story"];
    public static IReadOnlyList<string> ExerciseTypes { get; } =
        [ExerciseType, "MultipleChoice", "FillInBlank", "TrueFalse", "Translation", "WordOrder"];
}

public static class AiAgentKeys
{
    public const string Translator = "translator";
    public const string Tutor = "tutor";
    public const string ExerciseGenerator = "exercise-generator";
    public const string Roleplay = "roleplay";
    public const string WritingCoach = "writing-coach";
    public const string StudyPlanner = "study-planner";
    public const string SpeakingCoach = "speaking-coach";
    public const string PlacementAssessor = "placement-assessor";
    public const string CourseArchitect = "course_architect";
    public const string LessonArchitect = "lesson_architect";
}

public static class AiStructuredOutputModes
{
    public const string NativeJsonSchema = "NativeJsonSchema";
    public const string TypedResponse = "TypedResponse";
    public const string JsonObject = "JsonObject";

    public static IReadOnlyList<string> All { get; } = [NativeJsonSchema, TypedResponse, JsonObject];
}

public static class AiCourseArchitectLimits
{
    public const int MaxSourceChars = 40_000;
    public const int MaxExistingHandbookChars = 4_000;
    public const int OutlineMaxOutputTokens = 8_192;
    public const int LessonMaxOutputTokens = 6_500;
    public const float OutlineTemperature = 0.3f;
    public const float LessonTemperature = 0.45f;
    public const int OutlineMaxAttempts = 2;
}

public static class AiErrorCodes
{
    public const string InvalidCachedResult = "ai.cache_invalid";
    public const string RequestConflict = "ai.request_conflict";
    public const string RequestClosed = "ai.request_closed";
    public const string GenerationExists = "ai.generation_exists";
    public const string ConcurrentQuotaUpdate = "ai.concurrent";
    public const string ReservationExpired = "ai.reservation_expired";
    public const string InvalidLanguagePair = "ai.invalid_language_pair";
    public const string TextRequired = "ai.text_required";
    public const string TextTooLong = "ai.text_too_long";
    public const string AgentNotConfigured = "ai.agent_not_configured";
    public const string UnresolvedPromptPlaceholder = "ai.unresolved_prompt_placeholder";
    public const string QuotaExceeded = "ai.quota_exceeded";
    public const string MonthlySpendCapExceeded = "ai.monthly_spend_cap_exceeded";
    public const string ContentModerated = "ai.content_moderated";
    public const string PromptInjectionBlocked = "ai.prompt_injection_blocked";
    public const string SchemaValidationFailed = "ai.schema_validation_failed";
    public const string ProviderTimeout = "ai.provider_timeout";
    public const string OutputTruncated = "ai.output_truncated";
    public const string Cancelled = "ai.cancelled";
    public const string RequestInProgress = "ai.request_in_progress";
    public const string ProviderRateLimited = "ai.provider_rate_limited";
    public const string ProviderUnavailable = "ai.provider_unavailable";
    public const string NonEuRegionRejected = "ai.non_eu_region_rejected";
    public const string TranslationUnavailable = "translation_unavailable";
    public const string ConversationNotFound = "ai.conversation_not_found";
    public const string ConversationForbidden = "ai.conversation_forbidden";
    public const string ConversationHistoryLimit = "ai.conversation_history_limit";
    public const string ExerciseSetNotFound = "ai.exercise_set_not_found";
    public const string ExerciseSetForbidden = "ai.exercise_set_forbidden";
    public const string ExerciseSetInvalidState = "ai.exercise_set_invalid_state";
    public const string RoleplayScenarioNotFound = "ai.roleplay_scenario_not_found";
    public const string RoleplaySessionNotFound = "ai.roleplay_session_not_found";
    public const string RoleplaySessionForbidden = "ai.roleplay_session_forbidden";
    public const string RoleplayAlreadyFinished = "ai.roleplay_already_finished";
    public const string WritingReviewNotFound = "ai.writing_review_not_found";
    public const string WritingReviewForbidden = "ai.writing_review_forbidden";
    public const string StudyPlanNotFound = "ai.study_plan_not_found";
    public const string StudyPlanForbidden = "ai.study_plan_forbidden";
    public const string StudyPlanInvalidState = "ai.study_plan_invalid_state";
    public const string SpeechAttemptNotFound = "ai.speech_attempt_not_found";
    public const string SpeechAttemptForbidden = "ai.speech_attempt_forbidden";
    public const string SpeechAudioInvalidFormat = "ai.speech_audio_invalid_format";
    public const string SpeechAudioTooLarge = "ai.speech_audio_too_large";
    public const string SpeechUnavailable = "ai.speech_unavailable";
    public const string SpeechConsentRequired = "ai.speech_consent_required";
    public const string SpeechAudioDeleted = "ai.speech_audio_deleted";
    public const string ReportValidationFailed = "ai.report_validation_failed";
    public const string AgentDisabled = "ai.agent_disabled";
    public const string AgentVersionNotFound = "ai.agent_version_not_found";
    public const string AgentVersionNotDraft = "ai.agent_version_not_draft";
    public const string EvalGateRequired = "ai.eval_gate_required";
    public const string RollbackUnavailable = "ai.rollback_unavailable";
    public const string SafetyReportNotFound = "ai.safety_report_not_found";
    public const string InvalidLanguageOverrides = "ai.invalid_language_overrides";
    public const string ModelValidationFailed = "ai.model_validation_failed";
    public const string ModelNotFound = "ai.model_not_found";
    public const string ModelInUse = "ai.model_in_use";
    public const string ModelOperationFailed = "ai.model_operation_failed";
    public const string ProviderNotConfigured = "ai.provider_not_configured";
    public const string ProviderNotActive = "ai.provider_not_active";
}

public static class AiProviderNames
{
    public const string Ollama = "Ollama";
    public const string AzureAI = "AzureAI";
    public const string OpenAI = "OpenAI";
}

public static class AiProviderManagementModes
{
    public const string OllamaPull = "ollama_pull";
    public const string AzureDeployment = "azure_deployment";
}

public static class AiModelKinds
{
    public const string Chat = "chat";
    public const string Embedding = "embedding";
}

public static class AiModelManagementLimits
{
    public const int MinAzureSkuCapacity = 1;
    public const int MaxAzureSkuCapacity = 10_000;
    public const int DefaultAzureSkuCapacity = 10;
    public const string DefaultAzureSkuName = "GlobalStandard";
    public const string DefaultAzureModelFormat = "OpenAI";
    public const int ModelOperationTimeoutMinutes = 15;

    public static IReadOnlyList<string> AllowedAzureSkuNames { get; } =
        [DefaultAzureSkuName, "DataZoneStandard", "Standard", "ProvisionedManaged"];
}

public static class AiLimits
{
    public const int GenerationPromptTokens = 1_200;
    public const int GenerationTokensPerExercise = 250;
    public const int GenerationMaxOutputTokens = 2_000;
    public const int CostDecimalPlaces = 6;
    public const decimal MicroDollarsPerDollar = 1_000_000m;
    public const int ProviderRetrySeconds = 30;
    public const int SpendCapRetrySeconds = 3_600;
    public const int TokenLimitRetrySeconds = 60;
    public const int ReservationCleanupBatch = 20;
    public static readonly TimeSpan ReservationRetention = TimeSpan.FromDays(30);
    public static readonly TimeSpan ReservationLifetime = TimeSpan.FromHours(1);
    public const int AgentKeyMaxLength = 64;
    public const int ProviderMaxLength = 64;
    public const int ModelMaxLength = 128;
    public const int VersionMaxLength = 32;
    public const int RequestIdMaxLength = 128;
    public const int BucketMaxLength = 32;
    public const int TraceIdMaxLength = 128;
    public const int LanguageCodeMaxLength = 16;
    public const int LevelCodeMaxLength = 16;
    public const int CurrencyMaxLength = 8;
    public const int ErrorCodeMaxLength = 64;
    public const int TranslationOutputMaxLength = 12000;
    public const int TutorMessageMaxLength = 1200;
    public const int TutorTitleMaxLength = 160;
    public const int TutorModeMaxLength = 32;
    public const int TutorMaxMessagesPerConversation = 100;
    public const int TutorHistoryContextWindow = 10;
    public const int ExerciseTopicMaxLength = 160;
    public const int ExerciseMinCount = 1;
    public const int ExerciseMaxCount = 10;
    public const int WritingTextMinLength = 5;
    public const int WritingTextMaxLength = 4000;
    public const int WritingTypeMaxLength = 32;
    public const int ScenarioIdMaxLength = 64;
    public const int SpeechTranscriptMaxLength = 1000;
    public const int SpeechMaxAudioBytes = 5 * 1024 * 1024; // 5 MB
    public const int SpeechRetentionDays = 30;
    public const int ReportReasonMaxLength = 500;
    public const int ReportSnippetMaxLength = 500;
    public const decimal DefaultMonthlySpendCapUsd = 5.00m;
    public const int DefaultTimeoutSeconds = 30;
}
