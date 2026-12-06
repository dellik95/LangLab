using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

public sealed class KnowledgeChunk : Entity<Guid>
{
    public Guid CourseId { get; private set; }
    public Guid LessonId { get; private set; }
    public Guid? RevisionId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public string InstructionLocale { get; private set; } = "uk";
    public string LevelCode { get; private set; } = "A1";
    public string Visibility { get; private set; } = "Public"; // Public | Premium
    public string Title { get; private set; } = string.Empty;
    public string ContentText { get; private set; } = string.Empty;
    public string TextHash { get; private set; } = string.Empty;
    public string EmbeddingModel { get; private set; } = "hybrid-tfidf-v1";
    public string TokensJson { get; private set; } = "[]";
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset IndexedAtUtc { get; private set; }

    private KnowledgeChunk() { }

    public static KnowledgeChunk Create(
        Guid courseId,
        Guid lessonId,
        Guid? revisionId,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        string visibility,
        string title,
        string contentText,
        string textHash,
        string tokensJson,
        DateTimeOffset nowUtc) => new()
        {
            Id = Guid.CreateVersion7(),
            CourseId = courseId,
            LessonId = lessonId,
            RevisionId = revisionId,
            TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant(),
            InstructionLocale = string.Equals(instructionLocale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk",
            LevelCode = string.IsNullOrWhiteSpace(levelCode) ? "A1" : levelCode.Trim().ToUpperInvariant(),
            Visibility = string.Equals(visibility, "Premium", StringComparison.OrdinalIgnoreCase) ? "Premium" : "Public",
            Title = title.Trim(),
            ContentText = contentText.Trim(),
            TextHash = textHash,
            EmbeddingModel = "hybrid-tfidf-v1",
            TokensJson = tokensJson,
            IsActive = true,
            IndexedAtUtc = nowUtc
        };

    public void Deactivate()
    {
        IsActive = false;
    }
}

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
