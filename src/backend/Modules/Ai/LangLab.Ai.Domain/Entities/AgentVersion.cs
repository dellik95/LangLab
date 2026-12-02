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
    public float Temperature { get; private set; } = 0.2f;
    public int MaxOutputTokens { get; private set; } = 700;
    public int TimeoutSeconds { get; private set; }
    public decimal InputPricePer1kTokensUsd { get; private set; }
    public decimal OutputPricePer1kTokensUsd { get; private set; }
    public bool IsActive { get; private set; }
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
        float temperature = 0.2f,
        int maxOutputTokens = 700)
    {
        return new AgentVersion
        {
            Id = Guid.NewGuid(),
            AgentKey = agentKey.Trim().ToLowerInvariant(),
            Version = version,
            Provider = provider.Trim(),
            Model = model.Trim(),
            PromptVersion = promptVersion.Trim(),
            SchemaVersion = schemaVersion.Trim(),
            SystemPromptTemplate = systemPromptTemplate,
            EnabledToolsJson = string.IsNullOrWhiteSpace(enabledToolsJson) ? "[]" : enabledToolsJson.Trim(),
            Temperature = Math.Clamp(temperature, 0f, 1.5f),
            MaxOutputTokens = Math.Clamp(maxOutputTokens, 64, 4096),
            TimeoutSeconds = Math.Clamp(timeoutSeconds, 5, 120),
            InputPricePer1kTokensUsd = Math.Max(0m, inputPricePer1kTokensUsd),
            OutputPricePer1kTokensUsd = Math.Max(0m, outputPricePer1kTokensUsd),
            IsActive = isActive,
            CreatedAtUtc = createdAtUtc
        };
    }

    public decimal CalculateCostUsd(int inputTokens, int outputTokens)
    {
        var inputCost = (Math.Max(0, inputTokens) / 1000m) * InputPricePer1kTokensUsd;
        var outputCost = (Math.Max(0, outputTokens) / 1000m) * OutputPricePer1kTokensUsd;
        return Math.Round(inputCost + outputCost, 6, MidpointRounding.AwayFromZero);
    }
}
