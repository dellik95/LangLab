using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Domain.Entities;

/// <summary>
/// Persisted roleplay session anchored to a versioned scenario and backing AiConversation (#88 [AI1]).
/// </summary>
public sealed class RoleplaySession
{
    public Guid Id { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public string ScenarioId { get; private set; } = string.Empty;
    public int ScenarioVersion { get; private set; }
    public Guid ConversationId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public string InstructionLocale { get; private set; } = "uk";
    public string LevelCode { get; private set; } = "A2";
    public RoleplaySessionStatus Status { get; private set; }
    public string CompletedMissionsJson { get; private set; } = "[]";
    public string? SummaryJson { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public DateTimeOffset? FinishedAtUtc { get; private set; }

    private RoleplaySession() { }

    public static RoleplaySession Start(
        Guid ownerUserId,
        string scenarioId,
        int scenarioVersion,
        Guid conversationId,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        DateTimeOffset nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OwnerUserId = ownerUserId,
            ScenarioId = scenarioId.Trim(),
            ScenarioVersion = scenarioVersion,
            ConversationId = conversationId,
            TargetLanguage = targetLanguage.Trim().ToLowerInvariant(),
            InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
            LevelCode = levelCode.Trim().ToUpperInvariant(),
            Status = RoleplaySessionStatus.Active,
            CompletedMissionsJson = "[]",
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

    public void UpdateCompletedMissions(string completedMissionsJson, DateTimeOffset nowUtc)
    {
        CompletedMissionsJson = string.IsNullOrWhiteSpace(completedMissionsJson) ? "[]" : completedMissionsJson;
        UpdatedAtUtc = nowUtc;
    }

    public void Complete(string completedMissionsJson, string summaryJson, DateTimeOffset nowUtc)
    {
        CompletedMissionsJson = string.IsNullOrWhiteSpace(completedMissionsJson) ? "[]" : completedMissionsJson;
        SummaryJson = summaryJson;
        Status = RoleplaySessionStatus.Completed;
        FinishedAtUtc ??= nowUtc;
        UpdatedAtUtc = nowUtc;
    }
}
