using System.Collections.Concurrent;
using LangLab.Ai.Application.Common.Abstractions;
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
    public decimal DefaultMonthlySpendCapUsd { get; set; } = AiLimits.DefaultMonthlySpendCapUsd;
    public int Timeout { get; set; }
    public bool AllowRequestModelOverride { get; set; }
    public string StructuredOutputMode { get; set; } = AiStructuredOutputModes.NativeJsonSchema;
    public string EmbeddingProvider { get; set; } = Disabled;
    public AiProviderOptions Ollama { get; set; } = new();
    public AiProviderOptions AzureAI { get; set; } = new();
    public AiProviderOptions OpenAI { get; set; } = new();
    public AiRetryOptions Retry { get; set; } = new();
    public Dictionary<string, AgentOverrideConfig> Agents { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    private readonly ConcurrentDictionary<string, string> _runtimeModelOverrides = new(StringComparer.OrdinalIgnoreCase);
    private volatile string? _runtimeProviderOverride;

    public string EffectiveProvider =>
        !string.IsNullOrWhiteSpace(_runtimeProviderOverride)
            ? _runtimeProviderOverride!
            : Provider?.Trim() ?? string.Empty;

    internal AiProviderOptions? Chat => Resolve(EffectiveProvider);
    internal AiProviderOptions? Embeddings => Resolve(EmbeddingProvider);

    public string DefaultModel => Chat is null ? MockProvider : GetEffectiveProviderModel(EffectiveProvider);
    string IAiGatewayOptions.Region => Chat is null || Chat == Ollama ? Chat?.Region ?? Region : Chat.Region ?? string.Empty;

    public string GetEffectiveProviderModel(string providerName)
    {
        if (string.IsNullOrWhiteSpace(providerName))
        {
            return string.Empty;
        }

        var normalized = providerName.Trim();
        if (_runtimeModelOverrides.TryGetValue(normalized, out var overridden) && !string.IsNullOrWhiteSpace(overridden))
        {
            return overridden;
        }

        return Resolve(normalized)?.Model.Trim() ?? string.Empty;
    }

    public void SetRuntimeModel(string providerName, string model)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        _runtimeModelOverrides[providerName.Trim()] = model.Trim();
    }

    public void SetRuntimeProviderAndModel(string providerName, string model)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        var normalized = providerName.Trim();
        _runtimeProviderOverride = normalized;
        _runtimeModelOverrides[normalized] = model.Trim();
    }

    private AiProviderOptions? Resolve(string name)
    {
        if (string.Equals(name, AiProviderNames.Ollama, StringComparison.OrdinalIgnoreCase)) return Ollama;
        if (string.Equals(name, AiProviderNames.AzureAI, StringComparison.OrdinalIgnoreCase)) return AzureAI;
        if (string.Equals(name, AiProviderNames.OpenAI, StringComparison.OrdinalIgnoreCase)) return OpenAI;
        return null;
    }

    public bool IsLocalInference => Chat == Ollama;

    public string ResolveEffectiveModel(string? requestedModel) =>
        (AllowRequestModelOverride || string.IsNullOrWhiteSpace(DefaultModel)) && !string.IsNullOrWhiteSpace(requestedModel)
            ? requestedModel.Trim()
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
