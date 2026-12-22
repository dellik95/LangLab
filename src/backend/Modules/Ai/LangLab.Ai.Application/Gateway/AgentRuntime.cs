using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Gateway;

internal static class AgentRuntime
{
    internal static AgentVersion Resolve(this IAiGatewayOptions options, AgentVersion agent)
    {
        var model = options.GetAgentOverride(agent.AgentKey)?.Model;
        var effective = options.ResolveEffectiveModel(string.IsNullOrWhiteSpace(model) ? agent.Model : model);
        return agent.ForExecution(options.Provider, effective, options.IsLocalInference);
    }
}
