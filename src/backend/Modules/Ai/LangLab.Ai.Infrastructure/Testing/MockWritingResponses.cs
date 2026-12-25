using LangLab.Ai.Application.Features.Writing;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Infrastructure.Testing;

internal static class MockWritingResponses
{
    internal static WritingCoachAgentOutput Build(string sourceText, bool isUk)
    {
        var annotations = new List<RawWritingAnnotation>();
        var corrected = sourceText;

        // Specific #89 acceptance case: "Ayer voy" -> highlight "voy", explain preterite "fui"
        var ayerVoyIdx = sourceText.IndexOf("Ayer voy", StringComparison.OrdinalIgnoreCase);
        if (ayerVoyIdx >= 0)
        {
            var voyStart = ayerVoyIdx + 5;
            annotations.Add(new RawWritingAnnotation(
                Start: voyStart,
                Length: 3,
                OriginalText: sourceText.Substring(voyStart, 3),
                Category: "grammar",
                Replacement: "fui",
                Explanation: isUk
                    ? "Слово «Ayer» (учора) вказує на завершену дію в минулому, тому замість теперішнього часу «voy» потрібен Pretérito Indefinido — «fui»."
                    : "'Ayer' (yesterday) marks a completed past action, so use the preterite 'fui' instead of present tense 'voy'."));
            corrected = corrected.Replace("Ayer voy", "Ayer fui", StringComparison.OrdinalIgnoreCase);
        }

        var soyEnIdx = sourceText.IndexOf("soy en", StringComparison.OrdinalIgnoreCase);
        if (soyEnIdx >= 0)
        {
            annotations.Add(new RawWritingAnnotation(
                Start: soyEnIdx,
                Length: 6,
                OriginalText: sourceText.Substring(soyEnIdx, 6),
                Category: "grammar",
                Replacement: "estoy en",
                Explanation: isUk
                    ? "Для місця перебування в іспанській вживається дієслово «estar» («estoy en»), а не «ser»."
                    : "Physical location in Spanish requires 'estar' ('estoy en'), not 'ser'."));
            corrected = corrected.Replace("soy en", "estoy en", StringComparison.OrdinalIgnoreCase);
        }

        var cafeIdx = sourceText.IndexOf("cafe", StringComparison.OrdinalIgnoreCase);
        if (cafeIdx >= 0 && !sourceText.Contains("café", StringComparison.OrdinalIgnoreCase))
        {
            annotations.Add(new RawWritingAnnotation(
                Start: cafeIdx,
                Length: 4,
                OriginalText: sourceText.Substring(cafeIdx, 4),
                Category: "spelling",
                Replacement: "café",
                Explanation: isUk
                    ? "Слово «café» закінчується на голосний із наголосом на останньому складі, тому обов’язково ставиться тильда (é)."
                    : "'café' is stressed on the final vowel, so it requires a written accent mark (é)."));
            corrected = corrected.Replace("cafe", "café", StringComparison.OrdinalIgnoreCase);
        }

        var muyBuenoIdx = sourceText.IndexOf("muy bueno", StringComparison.OrdinalIgnoreCase);
        if (muyBuenoIdx >= 0)
        {
            annotations.Add(new RawWritingAnnotation(
                Start: muyBuenoIdx,
                Length: 9,
                OriginalText: sourceText.Substring(muyBuenoIdx, 9),
                Category: "style",
                Replacement: "excelente",
                Explanation: isUk
                    ? "Для більш виразного стилю можна замінити базове «muy bueno» на «excelente» або «delicioso»."
                    : "For richer style, consider upgrading basic 'muy bueno' to 'excelente' or 'delicioso'."));
        }

        var penalty = Math.Min(30, annotations.Count * 8);
        var overall = Math.Max(65, 94 - penalty);
        var grammar = Math.Max(60, 95 - annotations.Count(a => a.Category == "grammar") * 12);
        var spelling = Math.Max(70, 95 - annotations.Count(a => a.Category == "spelling") * 10);

        return new WritingCoachAgentOutput(
            CorrectedText: corrected,
            OverallScore: overall,
            GrammarScore: grammar,
            VocabularyScore: 86,
            CoherenceScore: 88,
            StyleScore: spelling,
            SummaryFeedback: annotations.Count > 0
                ? (isUk
                    ? $"Гарна робота! Текст зрозумілий і логічний. Я знайшов {annotations.Count} фрагмент(и), які варто підправити — натисніть на підсвічені слова, щоб побачити пояснення."
                    : $"Nice work! Your message is clear and easy to follow. I found {annotations.Count} span(s) to improve — click any highlighted fragment to view the explanation.")
                : (isUk
                    ? "Чудовий текст іспанською! Граматика та орфографія виглядають дуже впевнено."
                    : "Great Spanish writing! Your grammar and spelling look very solid."),
            Annotations: annotations);
    }
}
