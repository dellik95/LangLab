using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Placement;

public sealed record PlacementQuestionDefinition(
    string Id,
    string LevelBand,
    string Skill,
    string PromptUk,
    string PromptEn,
    IReadOnlyList<string> Options,
    int CorrectIndex);

/// <summary>
/// Tiered 10-question CEFR Spanish placement test (2 questions per band A1..C1) used during onboarding
/// to assess current proficiency before AI-assisted level placement and personalized coaching feedback.
/// </summary>
public static class PlacementQuestionBank
{
    public static readonly IReadOnlyList<string> OrderedBands = ["A1", "A2", "B1", "B2", "C1"];

    private static readonly PlacementQuestionDefinition[] SpanishQuestions =
    [
        // A1 — Basics: ser/estar & greetings/articles
        new(
            "es-p1-a1",
            "A1",
            "Grammar",
            "Оберіть правильну форму дієслова: «Hola, me llamo Marta y ___ de Ucrania.»",
            "Choose the correct verb form: \"Hola, me llamo Marta y ___ de Ucrania.\"",
            ["estoy", "soy", "tengo", "es"],
            1),
        new(
            "es-p2-a1",
            "A1",
            "Vocabulary",
            "Як ввічливо замовити каву з молоком у кав’ярні?",
            "How do you politely order a coffee with milk in a café?",
            [
                "Un café con leche, por favor.",
                "Una café sin agua, gracias.",
                "Yo es café con leche.",
                "Dónde café con leche."
            ],
            0),

        // A2 — Everyday grammar: reflexive verbs & past tense (pretérito perfecto / indefinido)
        new(
            "es-p3-a2",
            "A2",
            "Grammar",
            "Доповніть речення про ранкову рутину: «Todos los días yo ___ a las siete.»",
            "Complete the sentence about daily routine: \"Todos los días yo ___ a las siete.\"",
            ["despierto me", "me despierto", "se despierta", "nos despertamos"],
            1),
        new(
            "es-p4-a2",
            "A2",
            "Tenses",
            "Оберіть правильну форму минулого часу: «Ayer nosotros ___ a un restaurante muy bueno.»",
            "Choose the right past tense form: \"Ayer nosotros ___ a un restaurante muy bueno.\"",
            ["vamos", "íbamos a ir", "fuimos", "hemos ido ayer"],
            2),

        // B1 — Contrast of past tenses & por/para
        new(
            "es-p5-b1",
            "B1",
            "Tenses",
            "Оберіть правильну пару часів: «Cuando ___ por el parque, ___ a mi antiguo profesor.»",
            "Pick the right tense pair: \"Cuando ___ por el parque, ___ a mi antiguo profesor.\"",
            [
                "caminaba / encontré",
                "caminé / encontraba",
                "camino / encontraré",
                "había caminado / encuentro"
            ],
            0),
        new(
            "es-p6-b1",
            "B1",
            "Prepositions",
            "Оберіть правильні прийменники: «Gracias ___ tu ayuda; este informe es ___ el viernes.»",
            "Choose the right prepositions: \"Gracias ___ tu ayuda; este informe es ___ el viernes.\"",
            ["para / por", "por / para", "por / por", "para / para"],
            1),

        // B2 — Subjunctive in wishes/doubts & conditional clauses
        new(
            "es-p7-b2",
            "B2",
            "Subjunctive",
            "Доповніть речення у правильному способі: «Espero que mañana no ___ y podamos ir a la playa.»",
            "Complete with the correct mood: \"Espero que mañana no ___ y podamos ir a la playa.\"",
            ["llueve", "llovió", "llueva", "llovería"],
            2),
        new(
            "es-p8-b2",
            "B2",
            "Conditionals",
            "Оберіть правильну умовну конструкцію: «Si ___ más tiempo libre, aprendería otro idioma.»",
            "Choose the correct conditional structure: \"Si ___ más tiempo libre, aprendería otro idioma.\"",
            ["tengo", "tendré", "tuviera", "habría tenido"],
            2),

        // C1 — Nuanced discourse connectors & pluperfect subjunctive / idioms
        new(
            "es-p9-c1",
            "C1",
            "Subjunctive",
            "Доповніть складне речення: «De haberlo sabido antes, no ___ esa decisión tan apresurada.»",
            "Complete the advanced sentence: \"De haberlo sabido antes, no ___ esa decisión tan apresurada.\"",
            ["tomaría", "habría tomado", "haya tomado", "tomé"],
            1),
        new(
            "es-p10-c1",
            "C1",
            "Nuance",
            "Що означає ідіома «tomar el pelo a alguien» у розмовній іспанській?",
            "What does the idiom \"tomar el pelo a alguien\" mean in colloquial Spanish?",
            [
                "Похвалити когось за зовнішність",
                "Піддражнювати або жартувати над кимось",
                "Несподівано образитися без причини",
                "Попросити про термінову допомогу"
            ],
            1)
    ];

    public static IReadOnlyList<PlacementQuestionDefinition> GetDefinitions(string? targetLanguage)
    {
        // Currently Spanish is the active target language; architecture scales cleanly per language code.
        _ = targetLanguage;
        return SpanishQuestions;
    }

    public static PlacementTestDto BuildClientTest(string? targetLanguage, string? instructionLocale)
    {
        var lang = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant();
        var isEn = string.Equals(instructionLocale?.Trim(), "en", StringComparison.OrdinalIgnoreCase);
        var locale = isEn ? "en" : "uk";

        var questions = GetDefinitions(lang)
            .Select(q => new PlacementQuestionDto(
                q.Id,
                q.LevelBand,
                q.Skill,
                isEn ? q.PromptEn : q.PromptUk,
                q.Options))
            .ToArray();

        return new PlacementTestDto(lang, locale, questions);
    }
}
