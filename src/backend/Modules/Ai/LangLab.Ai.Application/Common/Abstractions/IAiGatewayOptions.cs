using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Ai.Application.Common.Abstractions;

public interface IAiGatewayOptions
{
    string Provider { get; }
    string Region { get; }
    bool EnforceEuResidency { get; }
    decimal DefaultMonthlySpendCapUsd { get; }
    string DefaultModel { get; }
    bool IsLocalInference { get; }
    string StructuredOutputMode { get; }
    string ResolveEffectiveModel(string? requestedModel);
    int Timeout { get; }
    AgentRuntimeOverride? GetAgentOverride(string agentKey);
}
