using System.Text.Json;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.Speaking;

internal static class SpeechAttemptMapping
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    internal static SpeechAttemptDto MapDto(SpeechAttempt a, DateTimeOffset nowUtc)
    {
        var hasAudio = a.HasActiveAudio(nowUtc);
        return new SpeechAttemptDto(
            a.Id,
            a.TargetLanguage,
            a.InstructionLocale,
            a.LevelCode,
            a.PromptId,
            a.ExpectedText,
            a.Transcript,
            a.HasSpeechAnalysis ? a.OverallScore : null,
            a.HasSpeechAnalysis ? a.AccuracyScore : null,
            a.HasSpeechAnalysis ? a.FluencyScore : null,
            a.SummaryFeedback,
            ParseFeedback(a.FeedbackJson),
            hasAudio,
            hasAudio ? $"/api/ai/speech-attempts/{a.Id}/audio" : null,
            a.Status.ToString(),
            a.ConsentAtUtc,
            a.CreatedAtUtc,
            a.ExpiresAtUtc,
            a.AudioDeletedAtUtc,
            a.PromptVersion,
            a.Model,
            a.TraceId);
    }

    internal static IReadOnlyList<PronunciationFeedbackItemDto> ParseFeedback(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<PronunciationFeedbackItemDto[]>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }
}
