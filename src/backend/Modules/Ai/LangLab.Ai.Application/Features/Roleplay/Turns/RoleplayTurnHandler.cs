using System.Text;
using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Tutor;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Roleplay.RoleplayProjection;

namespace LangLab.Ai.Application.Features.Roleplay.Turns;

public sealed class RoleplayTurnHandler(
    IAgentRunner agentRunner,
    IRoleplayRepository roleplayRepository,
    IAiTutorRepository tutorRepository,
    IClock clock)
{
    public async Task<Outcome<SendRoleplayMessageResponse>> HandleAsync(
        Guid userId,
        Guid sessionId,
        SendRoleplayMessageRequest request,
        string traceId,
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
                "Roleplay scenario definition was not found.");
        }

        var content = (request.Content ?? string.Empty).Trim();
        if (RoleplayTurnValidator.ValidateContent(content) is { } invalid)
            return (DomainFailure)invalid;

        var clientMessageId = string.IsNullOrWhiteSpace(request.ClientMessageId)
            ? Guid.NewGuid().ToString("N")
            : request.ClientMessageId.Trim();

        var conversation = await tutorRepository.FindConversationByIdAsync(
            session.ConversationId,
            includeMessages: false,
            cancellationToken);

        if (conversation is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.ConversationNotFound,
                "Backing roleplay conversation was not found.");
        }

        async Task<AiMessage[]> ReadTranscriptAsync()
        {
            var detail = await tutorRepository.FindConversationByIdAsync(session.ConversationId,
                includeMessages: true, cancellationToken);
            return detail?.Messages.OrderBy(m => m.Sequence).ToArray() ?? [];
        }

        ConflictFailure? closed = session.Status == RoleplaySessionStatus.Completed
            ? new ConflictFailure(
                AiErrorCodes.RoleplayAlreadyFinished,
                session.InstructionLocale == "en"
                    ? "This roleplay session is already completed. Start a new scenario to practice again."
                    : "Цей рольовий діалог уже завершено. Почніть новий сценарій для наступної практики.")
            : null;

        var accepted = await ConversationTurn.AcceptAsync(tutorRepository, conversation, clientMessageId,
            content, null, clock.UtcNow, cancellationToken, closed);
        if (accepted.Value is DomainFailure conflict) return conflict;
        var turn = (ConversationTurn)accepted.Value;
        var userMessage = turn.User;
        if (turn.Reply is { } reply)
            return new SendRoleplayMessageResponse(MapDetail(session, scenario, await ReadTranscriptAsync()),
                MapMessage(userMessage), MapMessage(reply), true);

        var alreadyCompleted = ParseStringSet(session.CompletedMissionsJson);
        var history = await tutorRepository.GetHistoryAsync(conversation.Id, userMessage.Sequence,
            AiLimits.TutorHistoryContextWindow, cancellationToken);
        var scenarioContext = BuildScenarioPromptMetadata(scenario, session, history, alreadyCompleted);
        var gatewayRequestId = turn.RequestId("roleplay", sessionId);

        var promptParams = new PromptRenderParameters(
            TargetLanguage: session.TargetLanguage,
            TargetVariant: "es-ES",
            InstructionLocale: session.InstructionLocale,
            LevelScale: "CEFR",
            LevelCode: session.LevelCode);

        var runOutcome = await agentRunner.RunStructuredAsync<RoleplayTurnOutput>(
            new AgentRunRequest(
                UserId: userId,
                AgentKey: AiAgentKeys.Roleplay,
                RequestId: gatewayRequestId,
                CorrelationId: traceId,
                PromptParameters: promptParams,
                UserInputLabel: "LEARNER_TURN",
                UntrustedUserText: content,
                ExtraPromptMetadata: scenarioContext,
                EstimatedTokens: 900,
                MaxOutputTokens: 750),
            schemaValidator: RoleplayTurnValidator.ValidateTurnOutput,
            cancellationToken);

        if (runOutcome.Value is DomainFailure failure)
            return await turn.RecordFailureAsync(tutorRepository, failure, traceId);

        var runResult = (AgentRunResult<RoleplayTurnOutput>)runOutcome.Value;
        var output = runResult.Output;

        // Merge newly completed valid mission IDs monotonically
        var validMissionIds = scenario.Missions.Select(m => m.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mergedMissions = new HashSet<string>(alreadyCompleted, StringComparer.OrdinalIgnoreCase);
        foreach (var mid in output.CompletedMissionIds ?? [])
        {
            if (validMissionIds.Contains(mid))
            {
                mergedMissions.Add(mid);
            }
        }

        var completedAtUtc = clock.UtcNow;
        userMessage.MarkCompleted(runResult.TraceId);

        var meta = new StoredRoleplayMessageMeta(
            output.Explanation?.Trim(),
            output.Corrections ?? [],
            output.Tips ?? [],
            output.FollowUpPrompts ?? []);

        var assistantSeq = await tutorRepository.GetNextSequenceAsync(conversation.Id, cancellationToken);
        var assistantMessage = AiMessage.CreateAssistant(
            conversation.Id,
            assistantSeq,
            output.Reply.Trim(),
            JsonSerializer.Serialize(meta, JsonOptions),
            runResult.PromptVersion,
            runResult.Model,
            runResult.TraceId,
            completedAtUtc);

        assistantMessage.BindReply(userMessage);
        await tutorRepository.AddMessageAsync(assistantMessage, cancellationToken);
        conversation.UpdateSummary(null, output.Reply.Trim(), Math.Max(conversation.MessageCount + 1, assistantSeq), completedAtUtc);
        session.UpdateCompletedMissions(JsonSerializer.Serialize(mergedMissions.ToArray(), JsonOptions), completedAtUtc);
        if (!await tutorRepository.TrySaveTurnAsync(cancellationToken)) return ConversationTurn.Changed();

        return new SendRoleplayMessageResponse(
            MapDetail(session, scenario, await ReadTranscriptAsync()),
            MapMessage(userMessage),
            MapMessage(assistantMessage),
            FromIdempotentCache: runResult.FromIdempotentCache);
    }

    private static string BuildScenarioPromptMetadata(
        RoleplayScenarioDefinition scenario,
        RoleplaySession session,
        IReadOnlyList<AiMessage> recent,
        IReadOnlySet<string> completedMissions)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"ACTION=ROLEPLAY_TURN");
        sb.AppendLine($"Instruction locale for all explanations: {session.InstructionLocale}");
        sb.AppendLine($"SCENARIO_ID={scenario.Id}");
        sb.AppendLine($"AGENT_ROLE={scenario.AgentRoleEn}");
        sb.AppendLine($"STUDENT_ROLE={scenario.StudentRoleEn}");
        sb.AppendLine($"GOAL={scenario.GoalEn}");
        sb.AppendLine("MISSIONS:");
        foreach (var m in scenario.Missions)
        {
            var status = completedMissions.Contains(m.Id) ? "DONE" : "TODO";
            sb.AppendLine($"- [{status}] {m.Id}: {m.LabelEn}");
        }

        if (recent.Count > 0)
        {
            sb.AppendLine("RECENT_TURNS:");
            foreach (var msg in recent)
            {
                var role = msg.Role == AiMessageRole.User ? "STUDENT" : "AGENT";
                sb.AppendLine($"{role}: {msg.Content}");
            }
        }

        return sb.ToString();
    }
}
