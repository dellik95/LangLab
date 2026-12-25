using LangLab.Ai.Application.Features.Tutor;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Infrastructure.Testing;

internal static class MockTutorResponses
{
    internal static TutorAgentOutput Build(string studentMessage, bool isUk)
    {
        var corrections = new List<TutorCorrectionDto>();
        if (studentMessage.Contains("soy en", StringComparison.OrdinalIgnoreCase))
        {
            corrections.Add(new TutorCorrectionDto(
                "soy en",
                "estoy en",
                isUk
                    ? "Для місця перебування в іспанській завжди вживається дієслово «estar», а не «ser»."
                    : "In Spanish, physical location always uses 'estar' instead of 'ser'."));
        }
        else if (studentMessage.Contains("tengo mucha calor", StringComparison.OrdinalIgnoreCase))
        {
            corrections.Add(new TutorCorrectionDto(
                "mucha calor",
                "mucho calor",
                isUk
                    ? "Іменник «el calor» чоловічого роду, тому потрібно «mucho calor»."
                    : "The noun 'el calor' is masculine, so use 'mucho calor'."));
        }

        var reply = corrections.Count > 0
            ? "¡Muy buen intento! Recuerda usar «estoy» para hablar de dónde estás. ¿Qué te gustaría practicar ahora?"
            : "¡Genial! Me alegra practicar español contigo. ¿Puedes contarme un poco más sobre tu día o preguntar sobre alguna regla gramatical?";

        var explanation = corrections.Count > 0
            ? (isUk
                ? "Я помітив невелику помилку з вибором дієслова/роду — подивись блок виправлень нижче. В іншому речення звучить дуже природно!"
                : "I noticed a small verb/gender mistake — check the correction card below. Otherwise your sentence sounds very natural!")
            : (isUk
                ? "Чудовий запит! Відповідай іспанською повними реченнями, а я підкажу граматику та додам корисні вирази."
                : "Great prompt! Reply in full Spanish sentences and I will coach your grammar and add useful expressions.");

        return new TutorAgentOutput(
            Reply: reply,
            Explanation: explanation,
            Corrections: corrections,
            Tips: isUk
                ? [
                    "Для розташування використовуй «estar», для постійних характеристик — «ser».",
                    "Не забувай про початкові знаки «¿» та «¡» у питаннях і вигуках."
                  ]
                : [
                    "Use 'estar' for location/states and 'ser' for identity or permanent traits.",
                    "Remember opening punctuation '¿' and '¡' for Spanish questions and exclamations."
                  ],
            UsefulVocabulary:
            [
                new TutorVocabItemDto(
                    "por supuesto",
                    isUk ? "звісно / звичайно" : "of course",
                    "¡Por supuesto, podemos practicar hoy!"),
                new TutorVocabItemDto(
                    "sin embargo",
                    isUk ? "проте / однак" : "however",
                    "Estudio mucho; sin embargo, quiero hablar más.")
            ],
            FollowUpPrompts:
            [
                "¿Puedes explicar la diferencia entre ser y estar?",
                "Hoy fui al café y pedí un té con limón.",
                "Quiero practicar frases para viajar a Madrid."
            ]);
    }
}
