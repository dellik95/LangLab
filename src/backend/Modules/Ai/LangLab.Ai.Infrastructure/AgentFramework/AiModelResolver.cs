using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Resolves effective chat deployment/model names consistently from <see cref="AiGatewayOptions"/>,
/// honoring per-request overrides only when permitted by configuration.
/// </summary>
public sealed class AiModelResolver(IOptions<AiGatewayOptions> options) : IAiModelResolver
{
    private readonly AiGatewayOptions _options = options.Value;

    public AiModelResolver(AiGatewayOptions options) : this(Microsoft.Extensions.Options.Options.Create(options))
    {
    }

    public string ResolveDefaultModel()
    {
        if (string.Equals(_options.Provider, "OpenAiCompatible", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(_options.OpenAiCompatible.Model))
        {
            return _options.OpenAiCompatible.Model.Trim();
        }

        if (string.Equals(_options.Provider, "AzureOpenAI", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(_options.AzureOpenAi.DeploymentName))
        {
            return _options.AzureOpenAi.DeploymentName.Trim();
        }

        return _options.DefaultModel.Trim();
    }

    public string ResolveEffectiveModel(string? requestedModel)
    {
        var defaultModel = ResolveDefaultModel();
        if (_options.AllowRequestModelOverride && !string.IsNullOrWhiteSpace(requestedModel))
        {
            return requestedModel.Trim();
        }

        return !string.IsNullOrWhiteSpace(defaultModel)
            ? defaultModel
            : requestedModel?.Trim() ?? string.Empty;
    }
}
