using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Abstractions;

public sealed record AgentRuntimeOverride(
    string? Model,
    string? SystemPromptTemplate,
    IReadOnlyList<string>? EnabledTools,
    float? Temperature,
    int? MaxOutputTokens);

public interface IAiGatewayOptions
{
    string Provider { get; }
    string Region { get; }
    bool EnforceEuResidency { get; }
    int DefaultMonthlyTokenLimit { get; }
    decimal DefaultMonthlySpendCapUsd { get; }
    string DefaultModel { get; }
    AgentRuntimeOverride? GetAgentOverride(string agentKey);
}

public sealed record AiProviderRequest(
    string AgentKey,
    string Model,
    string SystemPrompt,
    string UserPrompt,
    string CorrelationId,
    string InstructionLocale,
    IReadOnlyList<string> EnabledTools,
    float Temperature,
    int MaxOutputTokens,
    bool RequireJsonObject);

public sealed record AiProviderResponse<TOutput>(
    TOutput? TypedOutput,
    string RawContent,
    int InputTokens,
    int OutputTokens,
    string ProviderName,
    string ModelName)
    where TOutput : notnull;

public enum AiProviderErrorKind
{
    TimedOut = 0,
    RateLimited = 1,
    Unavailable = 2,
    Cancelled = 3
}

public sealed class AiProviderException(
    AiProviderErrorKind kind,
    string message,
    int? retryAfterSeconds = null,
    Exception? innerException = null) : Exception(message, innerException)
{
    public AiProviderErrorKind Kind { get; } = kind;
    public int? RetryAfterSeconds { get; } = retryAfterSeconds;
}

public interface IAiChatProvider
{
    string ProviderName { get; }
    Task<AiProviderResponse<TOutput>> CompleteStructuredAsync<TOutput>(
        AiProviderRequest request,
        CancellationToken cancellationToken = default)
        where TOutput : notnull;
}

public sealed record ModerationDecision(
    bool IsAllowed,
    string? Category,
    string? UserFriendlyMessage);

public interface IAiContentModerator
{
    Task<ModerationDecision> ModerateInputAsync(string text, string instructionLocale, CancellationToken cancellationToken = default);
    Task<ModerationDecision> ModerateOutputAsync(string text, string instructionLocale, CancellationToken cancellationToken = default);
}

public sealed record BudgetReservationResult(
    BudgetReservationStatus Status,
    UsageReservation? Reservation,
    string? CachedResultJson,
    int RetryAfterSeconds = 60);

public enum BudgetReservationStatus
{
    Reserved = 0,
    IdempotentReplay = 1,
    InProgressDuplicate = 2,
    TokenQuotaExceeded = 3,
    SpendCapExceeded = 4
}

public interface IAiRepository
{
    Task<AgentVersion?> GetActiveAgentVersionAsync(string agentKey, CancellationToken cancellationToken = default);
    Task<AiQuota> GetOrCreateQuotaAsync(
        Guid userId,
        string agentKey,
        string periodKey,
        int defaultTokenLimit,
        decimal defaultSpendCapUsd,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task<BudgetReservationResult> TryReserveBudgetAsync(
        Guid userId,
        string requestId,
        string agentKey,
        string periodKey,
        int estimatedTokens,
        decimal estimatedCostUsd,
        int defaultTokenLimit,
        decimal defaultSpendCapUsd,
        string traceId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task CommitReservationAsync(
        Guid reservationId,
        int actualTokens,
        decimal actualCostUsd,
        string serializedResultJson,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task ReleaseReservationAsync(
        Guid reservationId,
        ReservationState terminalState,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task AddExecutionLogAsync(AiExecutionLog log, CancellationToken cancellationToken = default);
    Task<TranslationEntry?> GetTranslationByRequestIdAsync(Guid userId, string requestId, CancellationToken cancellationToken = default);
    Task AddTranslationEntryAsync(TranslationEntry entry, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TranslationEntry>> GetUserTranslationsAsync(Guid userId, int limit, CancellationToken cancellationToken = default);
    Task<bool> DeleteUserTranslationAsync(Guid userId, Guid entryId, CancellationToken cancellationToken = default);
    Task AddSafetyReportAsync(AiSafetyReport report, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AiSafetyReport>> GetRecentSafetyReportsAsync(int limit, CancellationToken cancellationToken = default);
}

public interface IAiTutorRepository
{
    Task<IReadOnlyList<AiConversation>> GetUserConversationsAsync(Guid ownerId, int limit, CancellationToken cancellationToken = default);
    Task<AiConversation?> FindConversationByIdAsync(Guid conversationId, bool includeMessages, CancellationToken cancellationToken = default);
    Task AddConversationAsync(AiConversation conversation, CancellationToken cancellationToken = default);
    Task<AiMessage?> FindMessageByClientIdAsync(Guid conversationId, string clientMessageId, CancellationToken cancellationToken = default);
    Task<AiMessage?> FindAssistantReplyAfterAsync(Guid conversationId, int userSequence, CancellationToken cancellationToken = default);
    Task<int> GetNextSequenceAsync(Guid conversationId, CancellationToken cancellationToken = default);
    Task AddMessageAsync(AiMessage message, CancellationToken cancellationToken = default);
    Task<bool> DeleteConversationAsync(Guid ownerId, Guid conversationId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IExerciseGeneratorRepository
{
    Task<IReadOnlyList<GenerationJob>> GetUserJobsAsync(Guid userId, int limit, CancellationToken cancellationToken = default);
    Task<GenerationJob?> FindJobByIdAsync(Guid jobId, bool includeExercises, CancellationToken cancellationToken = default);
    Task<GenerationJob?> FindJobByRequestIdAsync(Guid userId, string requestId, CancellationToken cancellationToken = default);
    Task AddJobAsync(GenerationJob job, CancellationToken cancellationToken = default);
    Task AddExercisesAsync(IEnumerable<GeneratedExercise> exercises, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IRoleplayRepository
{
    Task<IReadOnlyList<RoleplaySession>> GetUserSessionsAsync(Guid ownerId, int limit, CancellationToken cancellationToken = default);
    Task<RoleplaySession?> FindSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task AddSessionAsync(RoleplaySession session, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IWritingReviewRepository
{
    Task<IReadOnlyList<WritingReview>> GetUserReviewsAsync(Guid ownerId, int limit, CancellationToken cancellationToken = default);
    Task<WritingReview?> FindReviewByIdAsync(Guid reviewId, CancellationToken cancellationToken = default);
    Task AddReviewAsync(WritingReview review, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IStudyPlanRepository
{
    Task<StudyPlan?> GetActivePlanAsync(Guid ownerId, string targetLanguage, CancellationToken cancellationToken = default);
    Task<StudyPlan?> GetLatestDraftPlanAsync(Guid ownerId, string targetLanguage, CancellationToken cancellationToken = default);
    Task<StudyPlan?> FindPlanByIdAsync(Guid planId, bool includeItems, CancellationToken cancellationToken = default);
    Task<(StudyPlan Plan, StudyPlanItem Item)?> FindPlanItemByIdAsync(Guid itemId, CancellationToken cancellationToken = default);
    Task<int> GetLatestVersionAsync(Guid ownerId, string targetLanguage, CancellationToken cancellationToken = default);
    Task AddPlanAsync(StudyPlan plan, CancellationToken cancellationToken = default);
    Task AddItemsAsync(IEnumerable<StudyPlanItem> items, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface ISpeechAttemptRepository
{
    Task<IReadOnlyList<SpeechAttempt>> GetUserAttemptsAsync(Guid ownerId, int limit, CancellationToken cancellationToken = default);
    Task<SpeechAttempt?> FindAttemptByIdAsync(Guid attemptId, CancellationToken cancellationToken = default);
    Task AddAttemptAsync(SpeechAttempt attempt, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IAdminAiRepository
{
    Task<IReadOnlyList<AgentVersion>> GetAllAgentVersionsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AgentVersion>> GetAgentVersionsByKeyAsync(string agentKey, bool track = false, CancellationToken cancellationToken = default);
    Task<AgentVersion?> FindAgentVersionByIdAsync(Guid versionId, CancellationToken cancellationToken = default);
    Task AddAgentVersionAsync(AgentVersion version, CancellationToken cancellationToken = default);
    Task AddEvalRunAsync(AgentEvalRun evalRun, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AgentEvalRun>> GetEvalRunsByAgentKeyAsync(string agentKey, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AgentEvalRun>> GetEvalRunsForVersionAsync(Guid versionId, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AiExecutionLog>> GetExecutionLogsSinceAsync(
        DateTimeOffset fromUtc,
        string? agentKey,
        string? targetLanguage,
        CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<AiExecutionLog> Items, int TotalCount)> QueryExecutionLogsAsync(
        DateTimeOffset? fromUtc,
        string? agentKey,
        string? targetLanguage,
        AiExecutionStatus? status,
        string? traceId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<AiSafetyReport> Items, int TotalCount)> QuerySafetyReportsAsync(
        AiSafetyReportStatus? status,
        string? agentKey,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<AiSafetyReport?> FindSafetyReportByIdAsync(Guid reportId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
