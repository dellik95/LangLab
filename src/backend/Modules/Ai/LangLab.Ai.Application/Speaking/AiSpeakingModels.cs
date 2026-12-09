using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Speaking;

public sealed record SpeakingCoachAgentOutput(
    string Transcript,
    int OverallScore,
    int AccuracyScore,
    int FluencyScore,
    string SummaryFeedback,
    IReadOnlyList<PronunciationFeedbackItemDto> FeedbackItems);

public sealed record SpeechAudioPayload(
    byte[] Data,
    string ContentType);
