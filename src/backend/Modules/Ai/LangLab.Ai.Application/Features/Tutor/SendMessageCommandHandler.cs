using System.Text;
using System.Text.Json;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Tutor.TutorConversationMapping;

namespace LangLab.Ai.Application.Features.Tutor;

public sealed class SendMessageCommandHandler(
    IAgentRunner agentRunner,
    IAiTutorRepository repository,
    IClock clock)
{
    public async Task<Outcome<SendTutorMessageResponse>> HandleAsync(
        Guid userId,
        Guid conversationId,
        SendTutorMessageRequest request,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var content = (request.Content ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            return (DomainFailure)ValidationFailure.ForField("content", "Message content is required.", AiErrorCodes.TextRequired);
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

        var conversation = await repository.FindConversationByIdAsync(conversationId, includeMessages: false, cancellationToken);
        if (conversation is null)
        {
            return (DomainFailure)new NotFoundFailure(AiErrorCodes.ConversationNotFound, "AI conversation not found.");
        }

        if (conversation.OwnerId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(AiErrorCodes.ConversationForbidden, "You do not have access to this conversation.");
        }

        var accepted = await ConversationTurn.AcceptAsync(repository, conversation, clientMessageId,
            content, BuildTitleFromFirstMessage(content), clock.UtcNow, cancellationToken);
        if (accepted.Value is DomainFailure conflict) return conflict;
        var turn = (ConversationTurn)accepted.Value;
        var userMessage = turn.User;
        if (turn.Reply is { } reply)
            return new SendTutorMessageResponse(MapSummary(conversation), MapMessage(userMessage), MapMessage(reply), true);

        var history = await repository.GetHistoryAsync(conversationId, userMessage.Sequence, AiLimits.TutorHistoryContextWindow, cancellationToken);
        var historyMetadata = BuildHistoryMetadata(conversation, history);
        var gatewayRequestId = turn.RequestId("tutor", conversationId);

        var promptParams = new PromptRenderParameters(
            TargetLanguage: conversation.TargetLanguage,
            TargetVariant: "es-ES",
            InstructionLocale: conversation.InstructionLocale,
            LevelScale: "CEFR",
            LevelCode: conversation.LevelCode);

        var runOutcome = await agentRunner.RunStructuredAsync<TutorAgentOutput>(
            new AgentRunRequest(
                UserId: userId,
                AgentKey: AiAgentKeys.Tutor,
                RequestId: gatewayRequestId,
                CorrelationId: traceId,
                PromptParameters: promptParams,
                UserInputLabel: "STUDENT_MESSAGE",
                UntrustedUserText: content,
                ExtraPromptMetadata: historyMetadata,
                EstimatedTokens: 900,
                MaxOutputTokens: 800),
            schemaValidator: ValidateTutorOutput,
            cancellationToken);

        if (runOutcome.Value is DomainFailure failure)
            return await turn.RecordFailureAsync(repository, failure, traceId);

        var runResult = (AgentRunResult<TutorAgentOutput>)runOutcome.Value;
        var output = runResult.Output;

        var metadata = new StoredTutorMetadata(
            output.Explanation?.Trim() ?? string.Empty,
            output.Corrections ?? [],
            output.Tips ?? [],
            output.UsefulVocabulary ?? [],
            output.FollowUpPrompts ?? []);

        var completedAtUtc = clock.UtcNow;
        userMessage.MarkCompleted(runResult.TraceId);

        var assistantSequence = await repository.GetNextSequenceAsync(conversationId, cancellationToken);
        var assistantMessage = AiMessage.CreateAssistant(
            conversationId,
            assistantSequence,
            output.Reply,
            JsonSerializer.Serialize(metadata, JsonOptions),
            runResult.PromptVersion,
            runResult.Model,
            runResult.TraceId,
            completedAtUtc);

        assistantMessage.BindReply(userMessage);
        await repository.AddMessageAsync(assistantMessage, cancellationToken);
        conversation.UpdateSummary(
            null,
            output.Reply,
            Math.Max(conversation.MessageCount + 1, assistantSequence),
            completedAtUtc);
        if (!await repository.TrySaveTurnAsync(cancellationToken)) return ConversationTurn.Changed();

        return new SendTutorMessageResponse(
            MapSummary(conversation),
            MapMessage(userMessage),
            MapMessage(assistantMessage),
            FromIdempotentCache: runResult.FromIdempotentCache);
    }

    private static bool ValidateTutorOutput(TutorAgentOutput output) =>
        !string.IsNullOrWhiteSpace(output.Reply);

    private static string BuildHistoryMetadata(AiConversation conversation, IReadOnlyList<AiMessage> history)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Tutor mode: {conversation.Mode}");
        sb.AppendLine($"Target language: {conversation.TargetLanguage}");
        sb.AppendLine($"Instruction locale for all explanations: {conversation.InstructionLocale}");
        sb.AppendLine($"Student CEFR level: {conversation.LevelCode}");

        var recent = history.ToArray();

        if (recent.Length > 0)
        {
            sb.AppendLine("Recent conversation history (oldest to newest):");
            var budgetChars = 2400;
            foreach (var msg in recent)
            {
                var roleLabel = msg.Role == AiMessageRole.User ? "Student" : "Tutor";
                var snippet = msg.Content.Length > 320 ? msg.Content[..320] + "..." : msg.Content;
                if (budgetChars - snippet.Length < 0)
                {
                    break;
                }

                budgetChars -= snippet.Length;
                sb.AppendLine($"- {roleLabel}: {snippet}");
            }
        }

        return sb.ToString();
    }

    private static string BuildTitleFromFirstMessage(string content)
    {
        var singleLine = content.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return singleLine.Length > 60 ? singleLine[..57] + "..." : singleLine;
    }
}
