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

namespace LangLab.Ai.Application.Tutor;

public sealed record TutorAgentOutput(
    string Reply,
    string Explanation,
    IReadOnlyList<TutorCorrectionDto> Corrections,
    IReadOnlyList<string> Tips,
    IReadOnlyList<TutorVocabItemDto> UsefulVocabulary,
    IReadOnlyList<string> FollowUpPrompts);

public sealed class AiTutorHandler(
    IAgentRunner agentRunner,
    IAiTutorRepository repository,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> SupportedModes = new(StringComparer.OrdinalIgnoreCase)
    {
        "practice",
        "grammar",
        "conversation",
        "correction"
    };

    private static readonly HashSet<string> SupportedLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        "A1", "A2", "B1", "B2", "C1", "C2"
    };

    private static readonly HashSet<string> SupportedTargetLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "es"
    };

    private static readonly HashSet<string> SupportedInstructionLocales = new(StringComparer.OrdinalIgnoreCase)
    {
        "uk", "en"
    };

    public async Task<IReadOnlyList<AiConversationSummaryDto>> ListConversationsAsync(
        Guid userId,
        int limit = 25,
        CancellationToken cancellationToken = default)
    {
        var clamped = Math.Clamp(limit, 1, 50);
        var items = await repository.GetUserConversationsAsync(userId, clamped, cancellationToken);
        return items.Select(MapSummary).ToArray();
    }

    public async Task<Outcome<AiConversationSummaryDto>> CreateConversationAsync(
        Guid userId,
        CreateAiConversationRequest request,
        CancellationToken cancellationToken = default)
    {
        var targetLang = NormalizeOrDefault(request.TargetLanguage, "es");
        var instructionLocale = NormalizeOrDefault(request.InstructionLocale, "uk");
        var levelCode = NormalizeOrDefault(request.LevelCode, "A2").ToUpperInvariant();
        var mode = NormalizeOrDefault(request.Mode, "practice");

        if (!SupportedTargetLanguages.Contains(targetLang))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "targetLanguage",
                $"Unsupported target language '{targetLang}'.",
                AiErrorCodes.InvalidLanguagePair);
        }

        if (!SupportedInstructionLocales.Contains(instructionLocale))
        {
            instructionLocale = "uk";
        }

        if (!SupportedLevels.Contains(levelCode))
        {
            levelCode = "A2";
        }

        if (!SupportedModes.Contains(mode))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "mode",
                $"Unsupported tutor mode '{mode}'. Supported: practice, grammar, conversation, correction.");
        }

        var defaultTitle = instructionLocale == "uk"
            ? mode switch
            {
                "grammar" => $"Граматика · {levelCode}",
                "conversation" => $"Жива розмова · {levelCode}",
                "correction" => $"Розбір помилок · {levelCode}",
                _ => $"Практика з AI · {levelCode}"
            }
            : mode switch
            {
                "grammar" => $"Grammar Coach · {levelCode}",
                "conversation" => $"Free Conversation · {levelCode}",
                "correction" => $"Mistake Review · {levelCode}",
                _ => $"AI Practice · {levelCode}"
            };

        var title = string.IsNullOrWhiteSpace(request.Title)
            ? defaultTitle
            : request.Title.Trim();
        if (title.Length > AiLimits.TutorTitleMaxLength)
        {
            title = title[..AiLimits.TutorTitleMaxLength];
        }

        var nowUtc = clock.UtcNow;
        var conversation = AiConversation.Create(
            userId,
            targetLang,
            instructionLocale,
            levelCode,
            mode,
            title,
            nowUtc);

        await repository.AddConversationAsync(conversation, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapSummary(conversation);
    }

    public async Task<Outcome<AiConversationDetailDto>> GetConversationAsync(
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

    public async Task<CommandOutcome> DeleteConversationAsync(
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

    public async Task<Outcome<SendTutorMessageResponse>> SendMessageAsync(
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
        if (clientMessageId.Length > AiLimits.RequestIdMaxLength)
        {
            clientMessageId = clientMessageId[..AiLimits.RequestIdMaxLength];
        }

        var conversation = await repository.FindConversationByIdAsync(conversationId, includeMessages: true, cancellationToken);
        if (conversation is null)
        {
            return (DomainFailure)new NotFoundFailure(AiErrorCodes.ConversationNotFound, "AI conversation not found.");
        }

        if (conversation.OwnerId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(AiErrorCodes.ConversationForbidden, "You do not have access to this conversation.");
        }

        // 1. Idempotency / Retry check by (ConversationId, ClientMessageId) (#40)
        var existingUserMessage = await repository.FindMessageByClientIdAsync(conversationId, clientMessageId, cancellationToken);
        if (existingUserMessage is not null)
        {
            if (existingUserMessage.State == AiMessageState.Completed)
            {
                var existingReply = await repository.FindAssistantReplyAfterAsync(conversationId, existingUserMessage.Sequence, cancellationToken);
                if (existingReply is not null)
                {
                    return new SendTutorMessageResponse(
                        MapSummary(conversation),
                        MapMessage(existingUserMessage),
                        MapMessage(existingReply),
                        FromIdempotentCache: true);
                }
            }
            else if (existingUserMessage.State == AiMessageState.Pending)
            {
                return (DomainFailure)new ConflictFailure(
                    AiErrorCodes.ProviderRateLimited,
                    "This message is already being processed.");
            }
        }

        if (existingUserMessage is null && conversation.Messages.Count >= AiLimits.TutorMaxMessagesPerConversation)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "conversation",
                conversation.InstructionLocale == "uk"
                    ? "Досягнуто ліміту повідомлень у цьому діалозі. Створіть нову бесіду."
                    : "This conversation reached its message limit. Please start a new conversation.",
                AiErrorCodes.ConversationHistoryLimit);
        }

        var nowUtc = clock.UtcNow;
        AiMessage userMessage;
        var isRetry = existingUserMessage is not null;

        if (existingUserMessage is not null)
        {
            userMessage = existingUserMessage;
            userMessage.MarkPendingForRetry();
            await repository.SaveChangesAsync(cancellationToken);
        }
        else
        {
            var nextSeq = await repository.GetNextSequenceAsync(conversationId, cancellationToken);
            userMessage = AiMessage.CreateUser(conversationId, nextSeq, content, clientMessageId, nowUtc);
            await repository.AddMessageAsync(userMessage, cancellationToken);
            conversation.UpdateSummary(
                conversation.MessageCount == 0 ? BuildTitleFromFirstMessage(content) : null,
                content,
                conversation.Messages.Count + 1,
                nowUtc);
            await repository.SaveChangesAsync(cancellationToken);
        }

        // 2. Build bounded conversation history context
        var historyMetadata = BuildHistoryMetadata(conversation, userMessage.Sequence);

        // On retry after failure, derive a fresh gateway requestId so previous failed reservation doesn't block retry
        var gatewayRequestId = isRetry
            ? $"tutor:{conversationId:N}:{clientMessageId}:retry:{nowUtc.ToUnixTimeMilliseconds()}"
            : $"tutor:{conversationId:N}:{clientMessageId}";
        if (gatewayRequestId.Length > AiLimits.RequestIdMaxLength)
        {
            gatewayRequestId = gatewayRequestId[..AiLimits.RequestIdMaxLength];
        }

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
        {
            userMessage.MarkFailed(failure.GetCode(), traceId);
            await repository.SaveChangesAsync(CancellationToken.None);
            return failure;
        }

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

        await repository.AddMessageAsync(assistantMessage, cancellationToken);
        conversation.UpdateSummary(
            null,
            output.Reply,
            Math.Max(conversation.MessageCount + 1, assistantSequence),
            completedAtUtc);
        await repository.SaveChangesAsync(cancellationToken);

        return new SendTutorMessageResponse(
            MapSummary(conversation),
            MapMessage(userMessage),
            MapMessage(assistantMessage),
            FromIdempotentCache: runResult.FromIdempotentCache);
    }

    private static bool ValidateTutorOutput(TutorAgentOutput output) =>
        !string.IsNullOrWhiteSpace(output.Reply);

    private static string BuildHistoryMetadata(AiConversation conversation, int currentUserSequence)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Tutor mode: {conversation.Mode}");
        sb.AppendLine($"Target language: {conversation.TargetLanguage}");
        sb.AppendLine($"Instruction locale for all explanations: {conversation.InstructionLocale}");
        sb.AppendLine($"Student CEFR level: {conversation.LevelCode}");

        var recent = conversation.Messages
            .Where(m => m.Sequence < currentUserSequence && m.State == AiMessageState.Completed)
            .OrderByDescending(m => m.Sequence)
            .Take(AiLimits.TutorHistoryContextWindow)
            .OrderBy(m => m.Sequence)
            .ToArray();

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

    private static string NormalizeOrDefault(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim().ToLowerInvariant();

    private static AiConversationSummaryDto MapSummary(AiConversation c) =>
        new(
            c.Id,
            c.TargetLanguage,
            c.InstructionLocale,
            c.LevelCode,
            c.Mode,
            c.Title,
            c.LastMessagePreview,
            c.MessageCount,
            c.CreatedAtUtc,
            c.UpdatedAtUtc);

    private static AiMessageDto MapMessage(AiMessage m)
    {
        StoredTutorMetadata? meta = null;
        if (!string.IsNullOrWhiteSpace(m.MetadataJson))
        {
            try
            {
                meta = JsonSerializer.Deserialize<StoredTutorMetadata>(m.MetadataJson, JsonOptions);
            }
            catch (JsonException)
            {
                meta = null;
            }
        }

        return new AiMessageDto(
            m.Id,
            m.ConversationId,
            m.Role.ToString(),
            m.Sequence,
            m.Content,
            m.State.ToString(),
            m.ClientMessageId,
            meta?.Explanation,
            meta?.Corrections ?? [],
            meta?.Tips ?? [],
            meta?.UsefulVocabulary ?? [],
            meta?.FollowUpPrompts ?? [],
            m.PromptVersion,
            m.Model,
            m.TraceId,
            m.ErrorCode,
            m.CreatedAtUtc);
    }

    private sealed record StoredTutorMetadata(
        string Explanation,
        IReadOnlyList<TutorCorrectionDto> Corrections,
        IReadOnlyList<string> Tips,
        IReadOnlyList<TutorVocabItemDto> UsefulVocabulary,
        IReadOnlyList<string> FollowUpPrompts);
}
