using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Ai.Infrastructure.Options;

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
    public const string SectionName = "AI";

    public const string MockProvider = "Mock";
    public const string Disabled = "None";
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
    public int Timeout { get; set; }
    public bool AllowRequestModelOverride { get; set; }
    public string EmbeddingProvider { get; set; } = Disabled;
    public AiProviderOptions Ollama { get; set; } = new();
    public AiProviderOptions AzureAI { get; set; } = new();
    public AiProviderOptions OpenAI { get; set; } = new();
    public AiRetryOptions Retry { get; set; } = new();
    public Dictionary<string, AgentOverrideConfig> Agents { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    internal AiProviderOptions? Chat => Resolve(Provider);
    internal AiProviderOptions? Embeddings => Resolve(EmbeddingProvider);

    public string DefaultModel => Chat?.Model.Trim() ?? MockProvider;
    string IAiGatewayOptions.Region => Chat is null || Chat == Ollama ? Chat?.Region ?? Region : Chat.Region ?? string.Empty;

    private AiProviderOptions? Resolve(string name)
    {
        if (name.Equals(nameof(Ollama), StringComparison.OrdinalIgnoreCase)) return Ollama;
        if (name.Equals(nameof(AzureAI), StringComparison.OrdinalIgnoreCase)) return AzureAI;
        if (name.Equals(nameof(OpenAI), StringComparison.OrdinalIgnoreCase)) return OpenAI;
        return null;
    }

    internal bool IsConfigured(string name, bool embedding)
    {
        if (name.Equals(embedding ? Disabled : MockProvider, StringComparison.OrdinalIgnoreCase)) return true;
        var provider = Resolve(name);
        if (provider is null || !Uri.TryCreate(provider.Endpoint, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps && !(provider == Ollama && uri.Scheme == Uri.UriSchemeHttp)) return false;
        if (provider == OpenAI && string.IsNullOrWhiteSpace(provider.ApiKey)) return false;
        return embedding
            ? !string.IsNullOrWhiteSpace(provider.EmbeddingModel) && provider.EmbeddingDimensions > 0
            : !string.IsNullOrWhiteSpace(provider.Model);
    }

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
