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

namespace LangLab.Ai.Application.Roleplay;

public sealed record RoleplayTurnOutput(
    string Reply,
    string Explanation,
    IReadOnlyList<TutorCorrectionDto> Corrections,
    IReadOnlyList<string> Tips,
    IReadOnlyList<string> CompletedMissionIds,
    IReadOnlyList<string> FollowUpPrompts);

public sealed record RoleplayFinishAgentOutput(
    int OverallScore,
    bool GoalAchieved,
    IReadOnlyList<string> StrongPhrases,
    IReadOnlyList<string> ImprovementTips,
    string NextStepHint);

public sealed class AiRoleplayHandler(
    IAgentRunner agentRunner,
    IRoleplayRepository roleplayRepository,
    IAiTutorRepository tutorRepository,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private sealed record StoredRoleplayMessageMeta(
        string? Explanation,
        IReadOnlyList<TutorCorrectionDto>? Corrections,
        IReadOnlyList<string>? Tips,
        IReadOnlyList<string>? FollowUpPrompts);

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
        if (string.IsNullOrWhiteSpace(content))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "content",
                "Message content is required.",
                AiErrorCodes.TextRequired);
        }

        if (content.Length > AiLimits.TutorMessageMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "content",
                $"Message must not exceed {AiLimits.TutorMessageMaxLength} characters.",
                AiErrorCodes.TextTooLong);
        }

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
            schemaValidator: ValidateTurnOutput,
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

    public async Task<Outcome<RoleplaySessionDetailDto>> FinishSessionAsync(
        Guid userId,
        Guid sessionId,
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

        var conversation = await tutorRepository.FindConversationByIdAsync(
            session.ConversationId,
            includeMessages: true,
            cancellationToken);

        var orderedMessages = (conversation?.Messages ?? [])
            .OrderBy(m => m.Sequence)
            .ToArray();

        // Idempotent finish: repeated finish calls return the exact persisted single summary (#88)
        if (session.Status == RoleplaySessionStatus.Completed && !string.IsNullOrWhiteSpace(session.SummaryJson))
        {
            return MapDetail(session, scenario, orderedMessages);
        }

        var completedMissions = ParseStringSet(session.CompletedMissionsJson);
        var isEn = session.InstructionLocale == "en";
        var userTurns = orderedMessages
            .Where(m => m.Role == AiMessageRole.User && m.State == AiMessageState.Completed)
            .Select(m => m.Content)
            .ToArray();

        var transcriptBuilder = new StringBuilder();
        foreach (var msg in orderedMessages.TakeLast(16))
        {
            var speaker = msg.Role == AiMessageRole.User ? "STUDENT" : "AGENT";
            transcriptBuilder.AppendLine($"{speaker}: {msg.Content}");
        }

        var promptParams = new PromptRenderParameters(
            TargetLanguage: session.TargetLanguage,
            TargetVariant: "es-ES",
            InstructionLocale: session.InstructionLocale,
            LevelScale: "CEFR",
            LevelCode: session.LevelCode);

        var runOutcome = await agentRunner.RunStructuredAsync<RoleplayFinishAgentOutput>(
            new AgentRunRequest(
                UserId: userId,
                AgentKey: AiAgentKeys.Roleplay,
                RequestId: $"roleplay-finish:{sessionId:N}",
                CorrelationId: traceId,
                PromptParameters: promptParams,
                UserInputLabel: "ROLEPLAY_FINISH_TRANSCRIPT",
                UntrustedUserText: transcriptBuilder.Length > 0 ? transcriptBuilder.ToString() : scenario.OpeningLine,
                ExtraPromptMetadata: $"ACTION=FINISH_SUMMARY\nSCENARIO={scenario.Id}\nCOMPLETED_MISSIONS={string.Join(",", completedMissions)}\nTOTAL_MISSIONS={scenario.Missions.Count}",
                EstimatedTokens: 700,
                MaxOutputTokens: 600),
            schemaValidator: ValidateFinishOutput,
            cancellationToken);

        RoleplaySummaryDto summary;
        if (runOutcome.Value is AgentRunResult<RoleplayFinishAgentOutput> runResult)
        {
            var o = runResult.Output;
            summary = new RoleplaySummaryDto(
                OverallScore: Math.Clamp(o.OverallScore, 0, 100),
                GoalAchieved: o.GoalAchieved || completedMissions.Count >= scenario.Missions.Count,
                StrongPhrases: o.StrongPhrases?.Where(p => !string.IsNullOrWhiteSpace(p)).Take(4).ToArray() ?? [],
                ImprovementTips: o.ImprovementTips?.Where(t => !string.IsNullOrWhiteSpace(t)).Take(4).ToArray() ?? [],
                NextStepHint: string.IsNullOrWhiteSpace(o.NextStepHint)
                    ? (isEn ? "Try another scenario to expand your conversational fluency." : "Спробуйте наступний сценарій, щоб закріпити розмовні навички.")
                    : o.NextStepHint.Trim(),
                CompletedMissionIds: completedMissions.ToArray());
        }
        else
        {
            // Deterministic resilient summary fallback if quota/provider unavailable during finish
            var missionRatio = scenario.Missions.Count > 0 ? (double)completedMissions.Count / scenario.Missions.Count : 0;
            var fallbackScore = Math.Clamp((int)Math.Round(45 + missionRatio * 50), 40, 100);
            summary = new RoleplaySummaryDto(
                OverallScore: fallbackScore,
                GoalAchieved: completedMissions.Count >= scenario.Missions.Count,
                StrongPhrases: userTurns.Take(3).ToArray(),
                ImprovementTips:
                [
                    isEn
                        ? "Use polite forms like «por favor» and «¿me podría traer...?» in real-life dialogues."
                        : "Використовуйте ввічливі форми «por favor» та «¿me podría traer...?» у живих діалогах."
                ],
                NextStepHint: isEn
                    ? $"Practice {scenario.LevelCode} vocabulary and repeat the scenario aiming to complete all {scenario.Missions.Count} missions."
                    : $"Повторіть лексику рівня {scenario.LevelCode} і спробуйте виконати всі {scenario.Missions.Count} місії сценарію.",
                CompletedMissionIds: completedMissions.ToArray());
        }

        var nowUtc = clock.UtcNow;
        session.Complete(
            JsonSerializer.Serialize(completedMissions.ToArray(), JsonOptions),
            JsonSerializer.Serialize(summary, JsonOptions),
            nowUtc);
        await roleplayRepository.SaveChangesAsync(cancellationToken);

        return MapDetail(session, scenario, orderedMessages);
    }

    private static bool ValidateTurnOutput(RoleplayTurnOutput output) =>
        !string.IsNullOrWhiteSpace(output.Reply);

    private static bool ValidateFinishOutput(RoleplayFinishAgentOutput output) =>
        !string.IsNullOrWhiteSpace(output.NextStepHint) || (output.StrongPhrases is not null && output.StrongPhrases.Count > 0);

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

    private static RoleplaySessionSummaryDto MapSummary(RoleplaySession session)
    {
        var scenario = RoleplayScenarioCatalog.FindById(session.ScenarioId);
        var isEn = session.InstructionLocale == "en";
        var completed = ParseStringSet(session.CompletedMissionsJson);
        var title = scenario is not null
            ? (isEn ? scenario.TitleEn : scenario.TitleUk)
            : session.ScenarioId;

        return new RoleplaySessionSummaryDto(
            session.Id,
            session.ScenarioId,
            session.ScenarioVersion,
            title,
            session.ConversationId,
            session.TargetLanguage,
            session.InstructionLocale,
            session.LevelCode,
            session.Status.ToString(),
            completed.Count,
            scenario?.Missions.Count ?? 3,
            session.CreatedAtUtc,
            session.UpdatedAtUtc,
            session.FinishedAtUtc);
    }

    private static RoleplaySessionDetailDto MapDetail(
        RoleplaySession session,
        RoleplayScenarioDefinition scenario,
        IReadOnlyList<AiMessage> messages)
    {
        var isEn = session.InstructionLocale == "en";
        var completed = ParseStringSet(session.CompletedMissionsJson);
        var scenarioDto = RoleplayScenarioCatalog.ToDto(scenario, isEn, completed);

        RoleplaySummaryDto? summary = null;
        if (!string.IsNullOrWhiteSpace(session.SummaryJson))
        {
            try
            {
                summary = JsonSerializer.Deserialize<RoleplaySummaryDto>(session.SummaryJson, JsonOptions);
            }
            catch
            {
                summary = null;
            }
        }

        return new RoleplaySessionDetailDto(
            session.Id,
            scenarioDto,
            session.ConversationId,
            session.Status.ToString(),
            scenarioDto.Missions,
            messages.Select(MapMessage).ToArray(),
            summary,
            session.CreatedAtUtc,
            session.UpdatedAtUtc,
            session.FinishedAtUtc);
    }

    private static AiMessageDto MapMessage(AiMessage msg)
    {
        StoredRoleplayMessageMeta? meta = null;
        if (msg.Role == AiMessageRole.Assistant && !string.IsNullOrWhiteSpace(msg.MetadataJson))
        {
            try
            {
                meta = JsonSerializer.Deserialize<StoredRoleplayMessageMeta>(msg.MetadataJson, JsonOptions);
            }
            catch
            {
                meta = null;
            }
        }

        return new AiMessageDto(
            msg.Id,
            msg.ConversationId,
            msg.Role.ToString(),
            msg.Sequence,
            msg.Content,
            msg.State.ToString(),
            msg.ClientMessageId,
            meta?.Explanation,
            meta?.Corrections ?? [],
            meta?.Tips ?? [],
            [],
            meta?.FollowUpPrompts ?? [],
            msg.PromptVersion,
            msg.Model,
            msg.TraceId,
            msg.ErrorCode,
            msg.CreatedAtUtc);
    }

    private static HashSet<string> ParseStringSet(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var items = JsonSerializer.Deserialize<string[]>(json, JsonOptions) ?? [];
            return items.Where(x => !string.IsNullOrWhiteSpace(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
}
