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

    public string ResolveDefaultModel() => _options.DefaultModel;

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
