using LangLab.Ai.Application.Tutor;
using static LangLab.Ai.Application.Roleplay.RoleplayProjection;
using System.Text;
using System.Text.Json;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Roleplay.Turns;

public sealed class RoleplayTurnHandler(
    IAgentRunner agentRunner,
    IRoleplayRepository roleplayRepository,
    IAiTutorRepository tutorRepository,
    IClock clock)
{
    public async Task<Outcome<SendRoleplayMessageResponse>> SendMessageAsync(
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

        if (session.Status == RoleplaySessionStatus.Completed)
        {
            return (DomainFailure)new ConflictFailure(
                AiErrorCodes.RoleplayAlreadyFinished,
                session.InstructionLocale == "en"
                    ? "This roleplay session is already completed. Start a new scenario to practice again."
                    : "Цей рольовий діалог уже завершено. Почніть новий сценарій для наступної практики.");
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
            includeMessages: true,
            cancellationToken);

        if (conversation is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.ConversationNotFound,
                "Backing roleplay conversation was not found.");
        }

        // Idempotency check
        var existingUserMessage = await tutorRepository.FindMessageByClientIdAsync(
            conversation.Id,
            clientMessageId,
            cancellationToken);

        if (existingUserMessage is not null && existingUserMessage.State == AiMessageState.Completed)
        {
            var existingAssistant = await tutorRepository.FindAssistantReplyAfterAsync(
                conversation.Id,
                existingUserMessage.Sequence,
                cancellationToken);

            if (existingAssistant is not null)
            {
                var allMsgs = conversation.Messages.OrderBy(m => m.Sequence).ToArray();
                return new SendRoleplayMessageResponse(
                    MapDetail(session, scenario, allMsgs),
                    MapMessage(existingUserMessage),
                    MapMessage(existingAssistant),
                    FromIdempotentCache: true);
            }
        }

        var nowUtc = clock.UtcNow;
        var isRetry = existingUserMessage is not null;
        AiMessage userMessage;

        if (existingUserMessage is not null)
        {
            userMessage = existingUserMessage;
            userMessage.MarkPendingForRetry();
            await tutorRepository.SaveChangesAsync(cancellationToken);
        }
        else
        {
            var nextSeq = await tutorRepository.GetNextSequenceAsync(conversation.Id, cancellationToken);
            userMessage = AiMessage.CreateUser(conversation.Id, nextSeq, content, clientMessageId, nowUtc);
            await tutorRepository.AddMessageAsync(userMessage, cancellationToken);
            conversation.UpdateSummary(null, content, Math.Max(conversation.MessageCount + 1, nextSeq), nowUtc);
            await tutorRepository.SaveChangesAsync(cancellationToken);
        }

        var alreadyCompleted = ParseStringSet(session.CompletedMissionsJson);
        var scenarioContext = BuildScenarioPromptMetadata(scenario, session, conversation, userMessage.Sequence, alreadyCompleted);

        var gatewayRequestId = isRetry
            ? $"roleplay:{sessionId:N}:{clientMessageId}:retry:{nowUtc.ToUnixTimeMilliseconds()}"
            : $"roleplay:{sessionId:N}:{clientMessageId}";
        if (gatewayRequestId.Length > AiLimits.RequestIdMaxLength)
        {
            gatewayRequestId = gatewayRequestId[..AiLimits.RequestIdMaxLength];
        }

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
        {
            userMessage.MarkFailed(failure.GetCode(), traceId);
            await tutorRepository.SaveChangesAsync(CancellationToken.None);
            return failure;
        }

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

        await tutorRepository.AddMessageAsync(assistantMessage, cancellationToken);
        conversation.UpdateSummary(null, output.Reply.Trim(), Math.Max(conversation.MessageCount + 1, assistantSeq), completedAtUtc);
        session.UpdateCompletedMissions(JsonSerializer.Serialize(mergedMissions.ToArray(), JsonOptions), completedAtUtc);
        await roleplayRepository.SaveChangesAsync(cancellationToken);

        var refreshedMessages = conversation.Messages
            .Where(m => m.Id != userMessage.Id && m.Id != assistantMessage.Id)
            .Append(userMessage)
            .Append(assistantMessage)
            .OrderBy(m => m.Sequence)
            .ToArray();

        return new SendRoleplayMessageResponse(
            MapDetail(session, scenario, refreshedMessages),
            MapMessage(userMessage),
            MapMessage(assistantMessage),
            FromIdempotentCache: runResult.FromIdempotentCache);
    }

    private static string BuildScenarioPromptMetadata(
        RoleplayScenarioDefinition scenario,
        RoleplaySession session,
        AiConversation conversation,
        int currentSequence,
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

        var recent = conversation.Messages
            .Where(m => m.Sequence < currentSequence && m.State == AiMessageState.Completed)
            .OrderBy(m => m.Sequence)
            .TakeLast(AiLimits.TutorHistoryContextWindow)
            .ToArray();

        if (recent.Length > 0)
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
