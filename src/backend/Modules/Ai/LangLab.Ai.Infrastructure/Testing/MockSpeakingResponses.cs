using LangLab.Ai.Application.Features.Speaking;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Infrastructure.Testing;

internal static class MockSpeakingResponses
{
    internal static SpeakingCoachAgentOutput Build(bool isUk) => new(
        isUk ? "Порівняй текст зі зразком." : "Compare the text with the reference.",
        [new PronunciationFeedbackItemDto("", isUk ? "Повтори фразу повільно." : "Repeat the phrase slowly.")]);
}
