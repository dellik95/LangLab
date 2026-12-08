using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Contracts;
using static LangLab.Ai.Application.Translation.TranslationGeneration;

namespace LangLab.Ai.Application.Translation;

public sealed class GetTranslationHistoryQueryHandler(IAiRepository repository)
{
    public async Task<IReadOnlyList<TranslationHistoryItemDto>> HandleAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var entries = await repository.GetUserTranslationsAsync(userId, Math.Clamp(limit, 1, 50), cancellationToken);
        return entries.Select(MapHistoryItem).ToArray();
    }
}
