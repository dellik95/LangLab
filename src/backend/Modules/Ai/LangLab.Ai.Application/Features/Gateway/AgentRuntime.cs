using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.Gateway;

internal static class AgentRuntime
{
    internal static AgentVersion Resolve(this IAiGatewayOptions options, AgentVersion agent)
    {
        var model = options.GetAgentOverride(agent.AgentKey)?.Model;
        var effective = options.ResolveEffectiveModel(string.IsNullOrWhiteSpace(model) ? agent.Model : model);
        return agent.ForExecution(options.Provider, effective, options.IsLocalInference);
    }
}
