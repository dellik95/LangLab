using System.ComponentModel;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Features.Speaking;

public sealed record SpeakingCoachAgentOutput(
    [property: Description("Warm, encouraging 2-sentence pronunciation coaching summary written strictly in instructionLocale.")]
    string SummaryFeedback,
    [property: Description("Specific pronunciation and articulation tips for segments comparing transcript vs expectedText.")]
    IReadOnlyList<PronunciationFeedbackItemDto> FeedbackItems);

public sealed record SpeechAudioPayload(
    byte[] Data,
    string ContentType);
