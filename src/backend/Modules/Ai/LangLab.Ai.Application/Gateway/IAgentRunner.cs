using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.Json;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.Extensions.Logging;

namespace LangLab.Ai.Application.Gateway;

public interface IAgentRunner
{
    Task<Outcome<AgentRunResult<TOutput>>> RunStructuredAsync<TOutput>(
        AgentRunRequest request,
        Func<TOutput, bool> schemaValidator,
        CancellationToken cancellationToken = default)
        where TOutput : notnull;
}
