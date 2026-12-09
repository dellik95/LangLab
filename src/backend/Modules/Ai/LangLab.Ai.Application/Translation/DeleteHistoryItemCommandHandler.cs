using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

public sealed class DeleteHistoryItemCommandHandler(IAiRepository repository)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid userId,
        Guid entryId,
        CancellationToken cancellationToken = default)
    {
        var deleted = await repository.DeleteUserTranslationAsync(userId, entryId, cancellationToken);
        return deleted
            ? Success.Value
            : new DomainFailure(new NotFoundFailure(AiErrorCodes.TranslationNotFound, "Translation history entry not found."));
    }
}
