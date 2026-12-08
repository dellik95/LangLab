using LangLab.Ai.Application.Tutor;
using static LangLab.Ai.Application.Roleplay.RoleplayProjection;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Roleplay.Sessions;

public sealed class RoleplaySessionsHandler(
    IRoleplayRepository roleplayRepository,
    IAiTutorRepository tutorRepository,
    IClock clock)
{
    public IReadOnlyList<RoleplayScenarioDto> ListScenarios(string? targetLanguage, string? instructionLocale) =>
        RoleplayScenarioCatalog.ListLocalized(
            string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage,
            NormalizeLocale(instructionLocale));

    public async Task<IReadOnlyList<RoleplaySessionSummaryDto>> ListSessionsAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var clamped = Math.Clamp(limit, 1, 50);
        var sessions = await roleplayRepository.GetUserSessionsAsync(userId, clamped, cancellationToken);
        return sessions.Select(MapSummary).ToArray();
    }

    public async Task<Outcome<RoleplaySessionDetailDto>> StartSessionAsync(
        Guid userId,
        StartRoleplayRequest request,
        CancellationToken cancellationToken = default)
    {
        var scenario = RoleplayScenarioCatalog.FindById(request.ScenarioId);
        if (scenario is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.RoleplayScenarioNotFound,
                $"Roleplay scenario '{request.ScenarioId}' was not found.");
        }

        var locale = NormalizeLocale(request.InstructionLocale);
        var isEn = locale == "en";
        var nowUtc = clock.UtcNow;

        var title = isEn ? scenario.TitleEn : scenario.TitleUk;
        var conversation = AiConversation.Create(
            userId,
            scenario.TargetLanguage,
            locale,
            scenario.LevelCode,
            mode: "roleplay",
            title: title,
            nowUtc: nowUtc);

        await tutorRepository.AddConversationAsync(conversation, cancellationToken);

        var openingMessage = AiMessage.CreateAssistant(
            conversation.Id,
            sequence: 1,
            content: scenario.OpeningLine,
            metadataJson: "{}",
            promptVersion: "scenario-opening",
            model: "scenario",
            traceId: string.Empty,
            nowUtc: nowUtc);

        await tutorRepository.AddMessageAsync(openingMessage, cancellationToken);
        conversation.UpdateSummary(null, scenario.OpeningLine, 1, nowUtc);

        var session = RoleplaySession.Start(
            userId,
            scenario.Id,
            scenario.Version,
            conversation.Id,
            scenario.TargetLanguage,
            locale,
            scenario.LevelCode,
            nowUtc);

        await roleplayRepository.AddSessionAsync(session, cancellationToken);
        await roleplayRepository.SaveChangesAsync(cancellationToken);

        return MapDetail(session, scenario, [openingMessage]);
    }

    public async Task<Outcome<RoleplaySessionDetailDto>> GetSessionAsync(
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
