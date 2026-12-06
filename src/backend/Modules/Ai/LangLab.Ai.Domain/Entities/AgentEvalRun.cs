using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

public sealed class AgentEvalRun : Entity<Guid>
{
    public Guid AgentVersionId { get; private set; }
    public string AgentKey { get; private set; } = string.Empty;
    public string TargetLanguage { get; private set; } = "es";
    public int TotalCases { get; private set; }
    public int PassedCases { get; private set; }
    public double PassRate { get; private set; }
    public double Threshold { get; private set; }
    public bool Passed { get; private set; }
    public string DetailsJson { get; private set; } = "[]";
    public Guid? ExecutedBy { get; private set; }
    public DateTimeOffset ExecutedAtUtc { get; private set; }

    private AgentEvalRun() { }

    public static AgentEvalRun Create(
        Guid agentVersionId,
        string agentKey,
        string targetLanguage,
        int totalCases,
        int passedCases,
        double threshold,
        string detailsJson,
        Guid? executedBy,
        DateTimeOffset executedAtUtc)
    {
        var safeTotal = Math.Max(0, totalCases);
        var safePassed = Math.Clamp(passedCases, 0, safeTotal);
        var passRate = safeTotal == 0 ? 0.0 : Math.Round((double)safePassed / safeTotal, 4);
        var safeThreshold = Math.Clamp(threshold, 0.5, 1.0);

        return new AgentEvalRun
        {
            Id = Guid.CreateVersion7(),
            AgentVersionId = agentVersionId,
            AgentKey = agentKey.Trim().ToLowerInvariant(),
            TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant(),
            TotalCases = safeTotal,
            PassedCases = safePassed,
            PassRate = passRate,
            Threshold = safeThreshold,
            Passed = safeTotal > 0 && passRate >= safeThreshold,
            DetailsJson = string.IsNullOrWhiteSpace(detailsJson) ? "[]" : detailsJson,
            ExecutedBy = executedBy,
            ExecutedAtUtc = executedAtUtc
        };
    }
}
