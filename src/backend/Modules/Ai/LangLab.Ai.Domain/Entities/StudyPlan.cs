using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Domain.Entities;

/// <summary>
/// Personalized multi-day AI study plan per target language (#43 [A06]).
/// New regenerations create a Draft version without overwriting the Active plan until accepted.
/// </summary>
public sealed class StudyPlan
{
    public Guid Id { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public string InstructionLocale { get; private set; } = "uk";
    public string LevelCode { get; private set; } = "A2";
    public int Version { get; private set; } = 1;
    public int DailyMinutesBudget { get; private set; } = 15;
    public DateOnly FromDate { get; private set; }
    public DateOnly ToDate { get; private set; }
    public StudyPlanState State { get; private set; }
    public string Rationale { get; private set; } = string.Empty;
    public string SourceSnapshotJson { get; private set; } = "{}";
    public string PromptVersion { get; private set; } = string.Empty;
    public string Model { get; private set; } = string.Empty;
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? AcceptedAtUtc { get; private set; }

    public List<StudyPlanItem> Items { get; private set; } = [];

    private StudyPlan() { }

    public static StudyPlan CreateDraft(
        Guid ownerUserId,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        int version,
        int dailyMinutesBudget,
        DateOnly fromDate,
        DateOnly toDate,
        string rationale,
        string sourceSnapshotJson,
        string promptVersion,
        string model,
        string traceId,
        DateTimeOffset nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OwnerUserId = ownerUserId,
            TargetLanguage = targetLanguage.Trim().ToLowerInvariant(),
            InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
            LevelCode = levelCode.Trim().ToUpperInvariant(),
            Version = Math.Max(1, version),
            DailyMinutesBudget = Math.Clamp(dailyMinutesBudget, 5, 180),
            FromDate = fromDate,
            ToDate = toDate,
            State = StudyPlanState.Draft,
            Rationale = rationale.Trim(),
            SourceSnapshotJson = string.IsNullOrWhiteSpace(sourceSnapshotJson) ? "{}" : sourceSnapshotJson,
            PromptVersion = promptVersion,
            Model = model,
            TraceId = traceId,
            CreatedAtUtc = nowUtc
        };

    public void Accept(DateTimeOffset nowUtc)
    {
        State = StudyPlanState.Active;
        AcceptedAtUtc = nowUtc;
    }

    public void Supersede()
    {
        State = StudyPlanState.Superseded;
    }
}
