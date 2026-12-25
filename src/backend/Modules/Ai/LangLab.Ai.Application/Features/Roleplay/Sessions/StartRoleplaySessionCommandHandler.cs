using LangLab.Ai.Application.Features.Tutor;
using static LangLab.Ai.Application.Features.Roleplay.RoleplayProjection;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Roleplay.Sessions;

public sealed class StartRoleplaySessionCommandHandler(
    IRoleplayRepository roleplayRepository,
    IAiTutorRepository tutorRepository,
    IClock clock)
{
    public async Task<Outcome<RoleplaySessionDetailDto>> HandleAsync(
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
}
