using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Ai.Infrastructure.Options;

public sealed class AzureOpenAiOptions
{
    public string Endpoint { get; set; } = string.Empty;
    public string DeploymentName { get; set; } = "gpt-4.1-nano";
    public string? ApiKey { get; set; }
    public string? Region { get; set; }
}

public sealed class AgentOverrideConfig
{
    public string? Model { get; set; }
    public string? SystemPromptTemplate { get; set; }
    public List<string>? EnabledTools { get; set; }
    public float? Temperature { get; set; }
    public int? MaxOutputTokens { get; set; }
}

public sealed class AiGatewayOptions : IAiGatewayOptions
{
    public const string SectionName = "Ai";

    public const string MockProvider = "Mock";
    public string Provider { get; set; } = MockProvider;
    public string Region { get; set; } = "swedencentral";
    public bool EnforceEuResidency { get; set; } = true;
    public int DefaultMonthlyTokenLimit { get; set; } = AiLimits.DefaultMonthlyTokenLimit;
    public int UltraMonthlyTokenLimit { get; set; } = 300_000;
    public int TeamMonthlyTokenLimit { get; set; } = 500_000;

    public int MonthlyTokensPerAgent(string planCode) => PlanCodes.Normalize(planCode) switch
    {
        PlanCodes.Pro => DefaultMonthlyTokenLimit,
        PlanCodes.Ultra => UltraMonthlyTokenLimit,
        PlanCodes.Team => TeamMonthlyTokenLimit,
        _ => 0
    };

    public decimal DefaultMonthlySpendCapUsd { get; set; } = AiLimits.DefaultMonthlySpendCapUsd;
    public int MinTimeoutSeconds { get; set; }
    public bool AllowRequestModelOverride { get; set; }
    public string DefaultModel { get; set; } = "gpt-4.1-nano";
    public AzureOpenAiOptions AzureOpenAi { get; set; } = new();
    public OpenAiCompatibleOptions OpenAiCompatible { get; set; } = new();
    public EmbeddingOptions Embeddings { get; set; } = new();
    public AiRetryOptions Retry { get; set; } = new();
    public Dictionary<string, AgentOverrideConfig> Agents { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    string IAiGatewayOptions.Region =>
        !string.IsNullOrWhiteSpace(AzureOpenAi.Region) ? AzureOpenAi.Region : Region;

    string IAiGatewayOptions.DefaultModel =>
        string.Equals(Provider, "OpenAiCompatible", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(OpenAiCompatible.Model)
            ? OpenAiCompatible.Model
            : !string.IsNullOrWhiteSpace(AzureOpenAi.DeploymentName)
                ? AzureOpenAi.DeploymentName
                : DefaultModel;

    public AgentRuntimeOverride? GetAgentOverride(string agentKey)
    {
        if (string.IsNullOrWhiteSpace(agentKey) || !Agents.TryGetValue(agentKey.Trim(), out var cfg))
        {
            return null;
        }

        return new AgentRuntimeOverride(
            cfg.Model,
            cfg.SystemPromptTemplate,
            cfg.EnabledTools,
            cfg.Temperature,
            cfg.MaxOutputTokens);
    }
}
