using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Tutor;

public sealed class DeleteConversationCommandHandler(IAiTutorRepository repository)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid userId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        var deleted = await repository.DeleteConversationAsync(userId, conversationId, cancellationToken);
        if (!deleted)
        {
            return (DomainFailure)new NotFoundFailure(AiErrorCodes.ConversationNotFound, "AI conversation not found.");
        }

        return Success.Value;
    }
}
