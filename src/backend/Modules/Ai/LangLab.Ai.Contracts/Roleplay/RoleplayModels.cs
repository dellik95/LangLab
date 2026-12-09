namespace LangLab.Ai.Contracts;

public sealed record RoleplayMissionDto(
    string Id,
    string Label,
    bool Completed = false);

public sealed record RoleplayScenarioDto(
    string Id,
    int Version,
    string TargetLanguage,
    string LevelCode,
    string Title,
    string Description,
    string StudentRole,
    string AgentRole,
    string Goal,
    string OpeningLine,
    IReadOnlyList<RoleplayMissionDto> Missions);

public sealed record StartRoleplayRequest(
    string ScenarioId,
    string InstructionLocale = "uk");

public sealed record SendRoleplayMessageRequest(
    string Content,
    string ClientMessageId);

public sealed record RoleplaySummaryDto(
    int OverallScore,
    bool GoalAchieved,
    IReadOnlyList<string> StrongPhrases,
    IReadOnlyList<string> ImprovementTips,
    string NextStepHint,
    IReadOnlyList<string> CompletedMissionIds);

public sealed record RoleplaySessionSummaryDto(
    Guid Id,
    string ScenarioId,
    int ScenarioVersion,
    string ScenarioTitle,
    Guid ConversationId,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string Status,
    int CompletedMissionCount,
    int TotalMissionCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? FinishedAtUtc);

public sealed record RoleplaySessionDetailDto(
    Guid Id,
    RoleplayScenarioDto Scenario,
    Guid ConversationId,
    string Status,
    IReadOnlyList<RoleplayMissionDto> Missions,
    IReadOnlyList<AiMessageDto> Messages,
    RoleplaySummaryDto? Summary,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? FinishedAtUtc);

public sealed record SendRoleplayMessageResponse(
    RoleplaySessionDetailDto Session,
    AiMessageDto UserMessage,
    AiMessageDto AssistantMessage,
    bool FromIdempotentCache);
