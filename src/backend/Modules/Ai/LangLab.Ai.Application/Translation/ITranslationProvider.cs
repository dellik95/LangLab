using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Identity.Contracts.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

public interface ITranslationProvider
{
    string Name { get; }
    bool Supports(TranslateTextRequest input) => true;
    Task<IReadOnlyList<Outcome<AgentRunResult<TranslationAgentOutput>>>> GenerateBatchAsync(
        Guid userId, IReadOnlyList<TranslateTextRequest> inputs, string traceId, TranslationProviderSettings settings, CancellationToken ct);
}
