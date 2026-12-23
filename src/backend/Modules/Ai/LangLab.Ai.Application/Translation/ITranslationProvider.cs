using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

// Resolved by policy from a single registry snapshot, never supplied by the API caller.
public sealed record PreparedTranslation(TranslateTextRequest Request, string TargetVariant, string LevelScale);

public interface ITranslationProvider
{
    string Name { get; }
    bool IsReady(TranslationProviderSettings settings);
    bool Supports(TranslateTextRequest input);
    Task<IReadOnlyList<Outcome<AgentRunResult<TranslationAgentOutput>>>> GenerateBatchAsync(
        Guid userId, IReadOnlyList<PreparedTranslation> inputs, string traceId, TranslationProviderSettings settings, CancellationToken ct);
}
