using System.Text.RegularExpressions;
using LangLab.Ai.Application.Speaking;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Infrastructure.Testing;

internal static class MockSpeakingResponses
{
    internal static SpeakingCoachAgentOutput Build(string userPrompt, string transcript, bool isUk)
    {
        var expectedMatch = Regex.Match(userPrompt, @"EXPECTED_TEXT=([^\r\n]+)");
        var expected = expectedMatch.Success ? expectedMatch.Groups[1].Value.Trim() : transcript;
        var feedback = new List<PronunciationFeedbackItemDto>();

        if (expected.Contains("rr", StringComparison.OrdinalIgnoreCase) || expected.Contains("rápido", StringComparison.OrdinalIgnoreCase))
        {
            feedback.Add(new PronunciationFeedbackItemDto(
                Segment: "perro / rápido",
                Comment: isUk
                    ? "Подвійне «rr» та початкове «r» звучать чітко, але варто зробити вібрацію трохи довшою."
                    : "Double 'rr' and word-initial 'r' are clear — hold the tongue-tip trill slightly longer.",
                Suggestion: isUk
                    ? "Потренуй контраст «pero» (один удар) vs. «perro» (вібрація)."
                    : "Practice contrasting single tap 'pero' vs. rolled 'perro'."));
        }

        if (expected.Contains('ñ') || expected.Contains("viaj", StringComparison.OrdinalIgnoreCase))
        {
            feedback.Add(new PronunciationFeedbackItemDto(
                Segment: "España / mañana",
                Comment: isUk
                    ? "М’яке «ñ» звучить природно; тримай рівний наголос на передостанньому складі."
                    : "Soft 'ñ' sounds natural; keep steady stress on the second-to-last syllable.",
                Suggestion: isUk
                    ? "Вимовляй «ма-нья-на» без зайвої паузи між складами."
                    : "Link 'ma-ña-na' smoothly without pausing between syllables."));
        }

        if (feedback.Count == 0)
        {
            feedback.Add(new PronunciationFeedbackItemDto(
                Segment: expected.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? expected,
                Comment: isUk
                    ? "Чіткі іспанські голосні та приємний темп мовлення."
                    : "Crisp Spanish vowels and a natural, steady speaking rhythm.",
                Suggestion: isUk
                    ? "Зберігай легкий підйом інтонації в питальних фразах."
                    : "Maintain a gentle rising intonation on polite questions."));
        }

        return new SpeakingCoachAgentOutput(
            Transcript: string.IsNullOrWhiteSpace(transcript) ? expected : transcript,
            OverallScore: 89,
            AccuracyScore: 91,
            FluencyScore: 87,
            SummaryFeedback: isUk
                ? "Чудова вимова! Фраза розпізнана точно, ритм природний — подивись підказки для конкретних звуків нижче."
                : "Great pronunciation! Your phrase was recognized clearly with natural pacing — check the segment tips below.",
            FeedbackItems: feedback);
    }
}
