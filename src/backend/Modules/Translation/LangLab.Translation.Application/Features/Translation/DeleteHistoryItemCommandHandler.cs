using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Translation.Domain.Constants;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class DeleteHistoryItemCommandHandler(ITranslationStore store)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid userId,
        Guid entryId,
        CancellationToken cancellationToken = default)
    {
        var deleted = await store.DeleteUserTranslationAsync(userId, entryId, cancellationToken);
        return deleted
            ? Success.Value
            : new DomainFailure(new NotFoundFailure(TranslationErrorCodes.TranslationNotFound, "Translation history entry not found."));
    }
}
