using LangLab.Translation.Contracts;
using static LangLab.Translation.Application.Features.Translation.TranslationGeneration;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class GetTranslationHistoryQueryHandler(ITranslationStore store)
{
    public async Task<IReadOnlyList<TranslationHistoryItemDto>> HandleAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var entries = await store.GetUserTranslationsAsync(userId, Math.Clamp(limit, 1, 50), cancellationToken);
        return entries.Select(MapHistoryItem).ToArray();
    }
}
