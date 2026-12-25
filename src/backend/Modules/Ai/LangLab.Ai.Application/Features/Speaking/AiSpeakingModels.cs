using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Features.Speaking;

public sealed record SpeakingCoachAgentOutput(
    string SummaryFeedback,
    IReadOnlyList<PronunciationFeedbackItemDto> FeedbackItems);

public sealed record SpeechAudioPayload(
    byte[] Data,
    string ContentType);
