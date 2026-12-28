using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Tutor.TutorConversationMapping;

namespace LangLab.Ai.Application.Features.Tutor;

public sealed class GetConversationQueryHandler(IAiTutorRepository repository)
{
    public async Task<Outcome<AiConversationDetailDto>> HandleAsync(
        Guid userId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        var conversation = await repository.FindConversationByIdAsync(conversationId, includeMessages: true, cancellationToken);
        if (conversation is null)
        {
            return (DomainFailure)new NotFoundFailure(AiErrorCodes.ConversationNotFound, "AI conversation not found.");
        }

        if (conversation.OwnerId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(AiErrorCodes.ConversationForbidden, "You do not have access to this conversation.");
        }

        var orderedMessages = conversation.Messages
            .OrderBy(m => m.Sequence)
            .Select(MapMessage)
            .ToArray();

        return new AiConversationDetailDto(MapSummary(conversation), orderedMessages);
    }
}
