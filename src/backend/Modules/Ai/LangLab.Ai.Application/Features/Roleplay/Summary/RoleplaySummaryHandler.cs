using LangLab.Ai.Application.Features.Tutor;
using static LangLab.Ai.Application.Features.Roleplay.RoleplayProjection;
using System.Text;
using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Roleplay.Summary;

public sealed class RoleplaySummaryHandler(
    IAgentRunner agentRunner,
    IRoleplayRepository roleplayRepository,
    IAiTutorRepository tutorRepository,
    IClock clock)
{
    public async Task<Outcome<RoleplaySessionDetailDto>> HandleAsync(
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
            schemaValidator: RoleplaySummaryValidator.ValidateFinishOutput,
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
}
