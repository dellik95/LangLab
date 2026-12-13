using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

public sealed class AgentWorkflowRun : Entity<Guid>
{
    public Guid? ParentRunId { get; private set; }
    public Guid UserId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public string WorkflowKind { get; private set; } = "explain_and_practice";
    public string TargetLanguage { get; private set; } = "es";
    public string Status { get; private set; } = "Running"; // Running | Completed | PartialSuccess | Failed | Cancelled
    public string StepsJson { get; private set; } = "[]";
    public int TotalTokens { get; private set; }
    public int BudgetLimitTokens { get; private set; }
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    private AgentWorkflowRun() { }

    public static AgentWorkflowRun Start(
        Guid userId,
        string requestId,
        string workflowKind,
        string targetLanguage,
        int budgetLimitTokens,
        string traceId,
        DateTimeOffset nowUtc,
        Guid? parentRunId = null) => new()
        {
            Id = Guid.CreateVersion7(),
            ParentRunId = parentRunId,
            UserId = userId,
            RequestId = requestId,
            WorkflowKind = workflowKind,
            TargetLanguage = targetLanguage.Trim().ToLowerInvariant(),
            Status = "Running",
            StepsJson = "[]",
            TotalTokens = 0,
            BudgetLimitTokens = Math.Max(500, budgetLimitTokens),
            TraceId = traceId,
            CreatedAtUtc = nowUtc
        };

    public void Complete(string status, string stepsJson, int totalTokens, DateTimeOffset completedAtUtc)
    {
        Status = status;
        StepsJson = stepsJson;
        TotalTokens = Math.Max(0, totalTokens);
        CompletedAtUtc = completedAtUtc;
    }
}
