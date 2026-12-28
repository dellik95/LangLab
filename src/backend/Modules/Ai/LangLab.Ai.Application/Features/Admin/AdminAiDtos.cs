using LangLab.Ai.Domain.Constants;

namespace LangLab.Ai.Application.Features.Admin;

public sealed record AdminAiAgentSummaryDto(
    string AgentKey,
    bool IsEnabled,
    Guid? ActiveVersionId,
    int ActiveVersion,
    string Provider,
    string Model,
    string PromptVersion,
    string SchemaVersion,
    float Temperature,
    int MaxOutputTokens,
    int TimeoutSeconds,
    string Status,
    string EvalStatus,
    double? EvalPassRate,
    DateTimeOffset? PublishedAtUtc,
    int TotalVersions,
    bool HasRollbackTarget,
    Guid? LatestDraftVersionId);

public sealed record AdminAgentVersionDto(
    Guid Id,
    string AgentKey,
    int Version,
    string Provider,
    string Model,
    string PromptVersion,
    string SchemaVersion,
    string SystemPromptTemplate,
    string EnabledToolsJson,
    string LanguageOverridesJson,
    float Temperature,
    int MaxOutputTokens,
    int TimeoutSeconds,
    decimal InputPricePer1kTokensUsd,
    decimal OutputPricePer1kTokensUsd,
    bool IsActive,
    bool IsEnabled,
    string Status,
    string? Notes,
    DateTimeOffset? PublishedAtUtc,
    Guid? PublishedBy,
    string EvalStatus,
    double? EvalPassRate,
    DateTimeOffset? EvalPassedAtUtc,
    string? EvalSummaryJson,
    DateTimeOffset CreatedAtUtc);

public sealed record AdminAgentEvalCaseDto(
    string CaseId,
    string TargetLanguage,
    string InstructionLocale,
    string InputPreview,
    bool Passed,
    string? FailureReason);

public sealed record AdminAgentEvalRunDto(
    Guid Id,
    Guid AgentVersionId,
    string AgentKey,
    string TargetLanguage,
    int TotalCases,
    int PassedCases,
    double PassRate,
    double Threshold,
    bool Passed,
    IReadOnlyList<AdminAgentEvalCaseDto> Cases,
    Guid? ExecutedBy,
    DateTimeOffset ExecutedAtUtc);

public sealed record AdminAgentDetailDto(
    string EffectiveProvider,
    string EffectiveModel,
    string AgentKey,
    bool IsEnabled,
    IReadOnlyList<AdminAgentVersionDto> Versions,
    IReadOnlyList<AdminAgentEvalRunDto> RecentEvalRuns)
{
    public float MinTemperature => AgentGenerationLimits.MinTemperature;
    public float MaxTemperature => AgentGenerationLimits.MaxTemperature;
    public float DefaultTemperature => AgentGenerationLimits.DefaultTemperature;
    public int MinOutputTokens => AgentGenerationLimits.MinOutputTokens;
    public int MaxOutputTokens => AgentGenerationLimits.MaxOutputTokens;
    public int DefaultOutputTokens => AgentGenerationLimits.DefaultOutputTokens;
}

public sealed record CreateAgentVersionRequest(
    string Provider,
    string Model,
    string PromptVersion,
    string SchemaVersion,
    string SystemPromptTemplate,
    string? EnabledToolsJson,
    string? LanguageOverridesJson,
    float Temperature,
    int MaxOutputTokens,
    int TimeoutSeconds,
    decimal InputPricePer1kTokensUsd,
    decimal OutputPricePer1kTokensUsd,
    string? Notes);

public sealed record ToggleAgentRequest(bool IsEnabled);

public sealed record RollbackAgentRequest(Guid? TargetVersionId);

public sealed record EvaluateAgentVersionRequest(
    string? TargetLanguage = "es",
    double? Threshold = null);

public sealed record PlaygroundRunRequest(
    string AgentKey,
    Guid? VersionId,
    string? SystemPromptTemplate,
    string? LanguageOverridesJson,
    string? Model,
    float? Temperature,
    int? MaxOutputTokens,
    string TargetLanguage,
    string? TargetVariant,
    string InstructionLocale,
    string LevelCode,
    string SampleInput,
    string? Provider = null);

public sealed record PlaygroundRunResultDto(
    string AgentKey,
    string Model,
    string Provider,
    string LanguageOverrideKey,
    string RenderedSystemPrompt,
    string RawOutput,
    int InputTokens,
    int OutputTokens,
    decimal CostUsd,
    decimal CostEur,
    int DurationMs,
    bool InputModerationAllowed,
    bool OutputModerationAllowed,
    bool PromptInjectionDetected,
    string? ModerationMessage,
    string TraceId);

public sealed record AdminAiBreakdownItemDto(
    string Key,
    int Requests,
    int Errors,
    long InputTokens,
    long OutputTokens,
    decimal CostUsd,
    decimal CostEur,
    int AvgDurationMs);

public sealed record AdminAiDailyUsageDto(
    string Date,
    int Requests,
    int Errors,
    long Tokens,
    decimal CostUsd,
    decimal CostEur);

public sealed record AdminAiUsageSummaryDto(
    string Period,
    string? AgentKey,
    string? TargetLanguage,
    int TotalRequests,
    int SucceededRequests,
    int ErrorRequests,
    double ErrorRatePercent,
    long TotalInputTokens,
    long TotalOutputTokens,
    decimal TotalCostUsd,
    decimal TotalCostEur,
    int AvgDurationMs,
    int P95DurationMs,
    IReadOnlyList<AdminAiBreakdownItemDto> ByAgent,
    IReadOnlyList<AdminAiBreakdownItemDto> ByLanguage,
    IReadOnlyList<AdminAiBreakdownItemDto> ByModel,
    IReadOnlyList<AdminAiDailyUsageDto> DailySeries);

public sealed record AdminAiExecutionLogDto(
    Guid Id,
    string AnonymizedUserHash,
    string AgentKey,
    string Provider,
    string Model,
    string PromptVersion,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    int InputTokens,
    int OutputTokens,
    decimal CostUsd,
    decimal CostEur,
    int DurationMs,
    string Status,
    string? ErrorCode,
    string TraceId,
    DateTimeOffset CreatedAtUtc);

public sealed record AdminAiExecutionLogsPageDto(
    IReadOnlyList<AdminAiExecutionLogDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record AdminAiSafetyReportDto(
    Guid Id,
    string AnonymizedUserHash,
    string AgentKey,
    string TraceId,
    string Reason,
    string? Snippet,
    string Status,
    string? ResolutionNote,
    Guid? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc,
    DateTimeOffset CreatedAtUtc);

public sealed record AdminAiSafetyReportsPageDto(
    IReadOnlyList<AdminAiSafetyReportDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record UpdateAiSafetyReportStatusRequest(
    string Status,
    string? ResolutionNote);

public sealed record AdminAiProviderStatusDto(
    string Name,
    bool IsActive,
    bool IsConfigured,
    bool IsLocal,
    string DefaultModel,
    string? Region,
    bool EndpointConfigured,
    bool? Reachable,
    bool CanManageModels = false,
    string? ManagementMode = null);

public sealed record AdminAiModelOptionDto(
    string Provider,
    string Model,
    string Label,
    decimal InputPricePer1kTokensUsd,
    decimal OutputPricePer1kTokensUsd,
    bool IsInstalledLocally,
    bool IsConfiguredDefault,
    bool IsRecommended,
    string? SizeLabel = null,
    string? Details = null,
    bool CanActivate = false,
    bool CanDelete = false,
    string ModelKind = AiModelKinds.Chat,
    bool IsConfiguredEmbedding = false);

public sealed record PullOllamaModelRequest(
    string Model,
    bool SetAsDefault = false);

public sealed record CreateAzureDeploymentRequest(
    string DeploymentName,
    string ModelName,
    string? ModelVersion = null,
    string SkuName = AiModelManagementLimits.DefaultAzureSkuName,
    int SkuCapacity = AiModelManagementLimits.DefaultAzureSkuCapacity,
    bool SetAsDefault = false);

public sealed record SetDefaultAiModelRequest(
    string Provider,
    string Model);

public sealed record AdminAiModelActionResultDto(
    string Provider,
    string Model,
    bool Activated,
    string Status,
    string Message);

public sealed record AdminAiRuntimeDto(
    string ActiveProvider,
    string DefaultModel,
    string Region,
    bool EnforceEuResidency,
    bool AllowRequestModelOverride,
    bool IsLocalInference,
    int TimeoutSeconds,
    decimal DefaultMonthlySpendCapUsd,
    string EmbeddingProvider,
    string EmbeddingModel,
    IReadOnlyList<AdminAiProviderStatusDto> Providers,
    IReadOnlyList<AdminAiModelOptionDto> Models);
