using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

public sealed class AgentVersion : Entity<Guid>
{
    public string AgentKey { get; private set; } = string.Empty;
    public int Version { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string Model { get; private set; } = string.Empty;
    public string PromptVersion { get; private set; } = string.Empty;
    public string SchemaVersion { get; private set; } = string.Empty;
    public string SystemPromptTemplate { get; private set; } = string.Empty;
    public string EnabledToolsJson { get; private set; } = "[]";
    public string LanguageOverridesJson { get; private set; } = "{}";
    public float Temperature { get; private set; } = AgentGenerationLimits.DefaultTemperature;
    public int MaxOutputTokens { get; private set; } = AgentGenerationLimits.DefaultOutputTokens;
    public int TimeoutSeconds { get; private set; }
    public decimal InputPricePer1kTokensUsd { get; private set; }
    public decimal OutputPricePer1kTokensUsd { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsEnabled { get; private set; } = true;
    public AgentVersionStatus Status { get; private set; } = AgentVersionStatus.Draft;
    public string? Notes { get; private set; }
    public DateTimeOffset? PublishedAtUtc { get; private set; }
    public Guid? PublishedBy { get; private set; }
    public AgentEvalStatus EvalStatus { get; private set; } = AgentEvalStatus.NotRun;
    public double? EvalPassRate { get; private set; }
    public DateTimeOffset? EvalPassedAtUtc { get; private set; }
    public string? EvalSummaryJson { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private AgentVersion() { }

    public static AgentVersion Create(
        string agentKey,
        int version,
        string provider,
        string model,
        string promptVersion,
        string schemaVersion,
        string systemPromptTemplate,
        int timeoutSeconds,
        decimal inputPricePer1kTokensUsd,
        decimal outputPricePer1kTokensUsd,
        bool isActive,
        DateTimeOffset createdAtUtc,
        string enabledToolsJson = "[]",
        float temperature = AgentGenerationLimits.DefaultTemperature,
        int maxOutputTokens = AgentGenerationLimits.DefaultOutputTokens,
        string languageOverridesJson = "{}",
        string? notes = null,
        bool isEnabled = true,
        AgentVersionStatus? status = null,
        Guid? publishedBy = null)
    {
        var effectiveStatus = status ?? (isActive ? AgentVersionStatus.Published : AgentVersionStatus.Draft);

        return new AgentVersion
        {
            Id = Guid.CreateVersion7(),
            AgentKey = agentKey.Trim().ToLowerInvariant(),
            Version = version,
            Provider = provider.Trim(),
            Model = model.Trim(),
            PromptVersion = promptVersion.Trim(),
            SchemaVersion = schemaVersion.Trim(),
            SystemPromptTemplate = systemPromptTemplate,
            EnabledToolsJson = string.IsNullOrWhiteSpace(enabledToolsJson) ? "[]" : enabledToolsJson.Trim(),
            LanguageOverridesJson = string.IsNullOrWhiteSpace(languageOverridesJson) ? "{}" : languageOverridesJson.Trim(),
            Temperature = Math.Clamp(temperature, AgentGenerationLimits.MinTemperature, AgentGenerationLimits.MaxTemperature),
            MaxOutputTokens = Math.Clamp(maxOutputTokens, AgentGenerationLimits.MinOutputTokens, AgentGenerationLimits.MaxOutputTokens),
            TimeoutSeconds = Math.Clamp(timeoutSeconds, 5, 120),
            InputPricePer1kTokensUsd = Math.Max(0m, inputPricePer1kTokensUsd),
            OutputPricePer1kTokensUsd = Math.Max(0m, outputPricePer1kTokensUsd),
            IsActive = isActive,
            IsEnabled = isEnabled,
            Status = effectiveStatus,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            PublishedAtUtc = isActive ? createdAtUtc : null,
            PublishedBy = isActive ? publishedBy : null,
            EvalStatus = isActive ? AgentEvalStatus.Passed : AgentEvalStatus.NotRun,
            EvalPassRate = isActive ? 1.0 : null,
            EvalPassedAtUtc = isActive ? createdAtUtc : null,
            EvalSummaryJson = null,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void UpdateDraft(
        string provider,
        string model,
        string promptVersion,
        string schemaVersion,
        string systemPromptTemplate,
        string enabledToolsJson,
        string languageOverridesJson,
        float temperature,
        int maxOutputTokens,
        int timeoutSeconds,
        decimal inputPricePer1kTokensUsd,
        decimal outputPricePer1kTokensUsd,
        string? notes)
    {
        Provider = provider.Trim();
        Model = model.Trim();
        PromptVersion = promptVersion.Trim();
        SchemaVersion = schemaVersion.Trim();
        SystemPromptTemplate = systemPromptTemplate;
        EnabledToolsJson = string.IsNullOrWhiteSpace(enabledToolsJson) ? "[]" : enabledToolsJson.Trim();
        LanguageOverridesJson = string.IsNullOrWhiteSpace(languageOverridesJson) ? "{}" : languageOverridesJson.Trim();
        Temperature = Math.Clamp(temperature, AgentGenerationLimits.MinTemperature, AgentGenerationLimits.MaxTemperature);
        MaxOutputTokens = Math.Clamp(maxOutputTokens, AgentGenerationLimits.MinOutputTokens, AgentGenerationLimits.MaxOutputTokens);
        TimeoutSeconds = Math.Clamp(timeoutSeconds, 5, 120);
        InputPricePer1kTokensUsd = Math.Max(0m, inputPricePer1kTokensUsd);
        OutputPricePer1kTokensUsd = Math.Max(0m, outputPricePer1kTokensUsd);
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        // Any draft change invalidates prior evaluation
        EvalStatus = AgentEvalStatus.NotRun;
        EvalPassRate = null;
        EvalPassedAtUtc = null;
        EvalSummaryJson = null;
    }

    public void RecordEvaluation(bool passed, double passRate, string summaryJson, DateTimeOffset evaluatedAtUtc)
    {
        EvalStatus = passed ? AgentEvalStatus.Passed : AgentEvalStatus.Failed;
        EvalPassRate = Math.Round(Math.Clamp(passRate, 0.0, 1.0), 4);
        EvalPassedAtUtc = passed ? evaluatedAtUtc : null;
        EvalSummaryJson = summaryJson;
    }

    public void Publish(Guid? publishedBy, DateTimeOffset publishedAtUtc)
    {
        IsActive = true;
        Status = AgentVersionStatus.Published;
        PublishedBy = publishedBy;
        PublishedAtUtc = publishedAtUtc;
    }

    public void Archive()
    {
        IsActive = false;
        Status = AgentVersionStatus.Archived;
    }

    public void ToggleEnabled(bool isEnabled)
    {
        IsEnabled = isEnabled;
    }

    // Runtime selection must never modify the persisted, versioned agent definition.
    public AgentVersion ForExecution(string provider, string model, bool local)
    {
        var runtime = (AgentVersion)MemberwiseClone();
        runtime.Provider = provider;
        runtime.Model = model;
        if (local)
        {
            runtime.InputPricePer1kTokensUsd = 0;
            runtime.OutputPricePer1kTokensUsd = 0;
        }
        return runtime;
    }

    public decimal CalculateCostUsd(int inputTokens, int outputTokens)
    {
        var inputCost = (Math.Max(0, inputTokens) / 1000m) * InputPricePer1kTokensUsd;
        var outputCost = (Math.Max(0, outputTokens) / 1000m) * OutputPricePer1kTokensUsd;
        return Math.Round(inputCost + outputCost, 6, MidpointRounding.AwayFromZero);
    }
}
