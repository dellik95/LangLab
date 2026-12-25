using System.Text.Json;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.Tutor;

internal static class TutorConversationMapping
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    internal static AiConversationSummaryDto MapSummary(AiConversation c) =>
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

    internal static AiMessageDto MapMessage(AiMessage m)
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

    internal sealed record StoredTutorMetadata(
        string Explanation,
        IReadOnlyList<TutorCorrectionDto> Corrections,
        IReadOnlyList<string> Tips,
        IReadOnlyList<TutorVocabItemDto> UsefulVocabulary,
        IReadOnlyList<string> FollowUpPrompts);
}
