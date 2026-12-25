using LangLab.Ai.Application.Features.Tutor;
using static LangLab.Ai.Application.Features.Roleplay.RoleplayProjection;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Roleplay.Sessions;

public sealed class GetRoleplaySessionQueryHandler(
    IRoleplayRepository roleplayRepository,
    IAiTutorRepository tutorRepository)
{
    public async Task<Outcome<RoleplaySessionDetailDto>> HandleAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var session = await roleplayRepository.FindSessionByIdAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.RoleplaySessionNotFound,
                "Roleplay session was not found.");
        }

        if (session.OwnerUserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(
                AiErrorCodes.RoleplaySessionForbidden,
                "You do not have access to this roleplay session.");
        }

        var scenario = RoleplayScenarioCatalog.FindById(session.ScenarioId);
        if (scenario is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.RoleplayScenarioNotFound,
                "Roleplay scenario definition is no longer available.");
        }

        var conversation = await tutorRepository.FindConversationByIdAsync(
            session.ConversationId,
            includeMessages: true,
            cancellationToken);

        var orderedMessages = (conversation?.Messages ?? [])
            .OrderBy(m => m.Sequence)
            .ToArray();

        return MapDetail(session, scenario, orderedMessages);
    }
}
