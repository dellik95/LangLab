
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Translation.Application.Features.Translation;

// Resolved by policy from a single registry snapshot, never supplied by the API caller.
public sealed record PreparedTranslation(TranslateTextRequest Request, string TargetVariant, string LevelScale);

public interface ITranslationProvider
{
    string Name { get; }
    TranslationProviderLimits Limits => TranslationProviderLimits.Default;
    int CountUnits(string text) => text.Length;
    bool IsReady(TranslationProviderSettings settings);
    bool Supports(TranslateTextRequest input);
    Task<IReadOnlyList<Outcome<TranslationProviderResult>>> GenerateBatchAsync(
        Guid userId, IReadOnlyList<PreparedTranslation> inputs, string traceId, TranslationProviderSettings settings,
        CancellationToken ct, TranslationExecutionContext? context = null);
}
