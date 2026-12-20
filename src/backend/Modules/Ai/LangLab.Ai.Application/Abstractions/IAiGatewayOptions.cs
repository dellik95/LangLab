using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Ai.Application.Abstractions;

public interface IAiGatewayOptions : IPlanTokenLimits
{
    string Provider { get; }
    string Region { get; }
    bool EnforceEuResidency { get; }
    int DefaultMonthlyTokenLimit { get; }
    decimal DefaultMonthlySpendCapUsd { get; }
    string DefaultModel { get; }
    int Timeout { get; }
    AgentRuntimeOverride? GetAgentOverride(string agentKey);
}
