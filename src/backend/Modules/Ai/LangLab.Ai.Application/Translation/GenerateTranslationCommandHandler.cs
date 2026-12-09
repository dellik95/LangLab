using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

public sealed class GenerateTranslationCommandHandler(TranslationGeneration translationGeneration)
{
    public async Task<Outcome<TranslationEntry>> HandleAsync(Guid userId, TranslateTextRequest normalized,
        string correlationId, string? selectedProvider, CancellationToken cancellationToken)
    {
        await foreach (var (_, outcome) in translationGeneration.GenerateMissingAsync(userId, userId, [normalized], correlationId, selectedProvider, cancellationToken))
            return outcome;
        throw new InvalidOperationException("Missing translation outcome");
    }
}
