using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Features.Speaking;

public sealed record SpeakingPromptDefinition(
    string Id,
    string TargetLanguage,
    string LevelCode,
    string CategoryUk,
    string CategoryEn,
    string TargetText,
    string TranslationUk,
    string TranslationEn,
    string TipUk,
    string TipEn);

public static class SpeakingPromptCatalog
{
    public static readonly IReadOnlyList<SpeakingPromptDefinition> All =
    [
        new(
            Id: "es-cafe-order",
            TargetLanguage: "es",
            LevelCode: "A1",
            CategoryUk: "У кав’ярні",
            CategoryEn: "At a cafe",
            TargetText: "¡Buenos días! Quisiera un café con leche y un cruasán, por favor.",
            TranslationUk: "Доброго ранку! Я б хотів каву з молоком і круасан, будь ласка.",
            TranslationEn: "Good morning! I would like a coffee with milk and a croissant, please.",
            TipUk: "Зверни увагу на чітке «é» у «café» та м’який звук «d» у «días».",
            TipEn: "Stress the final 'é' in 'café' and keep the vowels crisp and short."),
        new(
            Id: "es-rr-trill",
            TargetLanguage: "es",
            LevelCode: "A2",
            CategoryUk: "Звуки R / RR",
            CategoryEn: "R / RR sounds",
            TargetText: "El perro corre rápido por la carretera cerca del río.",
            TranslationUk: "Собака швидко біжить дорогою біля річки.",
            TranslationEn: "The dog runs fast along the road near the river.",
            TipUk: "Подвійне «rr» та «r» на початку слова («rápido», «río») вимовляються вібруючим звуком.",
            TipEn: "Roll double 'rr' and word-initial 'r' ('rápido', 'río') clearly."),
        new(
            Id: "es-jota-ene",
            TargetLanguage: "es",
            LevelCode: "A2",
            CategoryUk: "Звуки J та Ñ",
            CategoryEn: "J and Ñ sounds",
            TargetText: "Mañana viajaré a España con mi compañero de trabajo.",
            TranslationUk: "Завтра я поїду до Іспанії зі своїм колегою по роботі.",
            TranslationEn: "Tomorrow I will travel to Spain with my coworker.",
            TipUk: "«ñ» звучить як м’яке «нь» («маньяна»), а «j» у «viajaré» та «trabajo» — як енергійне «х».",
            TipEn: "Pronounce 'ñ' like 'ny' in 'canyon' and 'j' as a firm guttural 'h'."),
        new(
            Id: "es-restaurant-bill",
            TargetLanguage: "es",
            LevelCode: "A1",
            CategoryUk: "У ресторані",
            CategoryEn: "At a restaurant",
            TargetText: "Disculpe, todo estaba delicioso. ¿Me podría traer la cuenta, por favor?",
            TranslationUk: "Вибачте, усе було дуже смачно. Чи не могли б ви принести рахунок, будь ласка?",
            TranslationEn: "Excuse me, everything was delicious. Could you bring me the bill, please?",
            TipUk: "Піднімай інтонацію наприкінці питального речення «¿Me podría traer la cuenta?».",
            TipEn: "Raise your intonation naturally at the end of the polite question."),
        new(
            Id: "es-fluency-b1",
            TargetLanguage: "es",
            LevelCode: "B1",
            CategoryUk: "Плавність мовлення",
            CategoryEn: "Natural fluency",
            TargetText: "Aunque aprender un idioma requiere paciencia, practicar cada día marca una gran diferencia.",
            TranslationUk: "Хоча вивчення мови потребує терпіння, щоденна практика дає величезний результат.",
            TranslationEn: "Although learning a language takes patience, practicing every day makes a big difference.",
            TipUk: "Роби легку паузу після коми перед «practicar» і зв’язуй голосні між сусідніми словами.",
            TipEn: "Pause briefly after the comma and link adjacent vowels smoothly across words.")
    ];

    public static IReadOnlyList<SpeakingPromptDto> ListLocalized(string? targetLanguage, string? instructionLocale)
    {
        var lang = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant();
        var isEn = string.Equals(instructionLocale?.Trim(), "en", StringComparison.OrdinalIgnoreCase);

        return All
            .Where(p => string.Equals(p.TargetLanguage, lang, StringComparison.OrdinalIgnoreCase))
            .Select(p => new SpeakingPromptDto(
                p.Id,
                p.TargetLanguage,
                p.LevelCode,
                isEn ? p.CategoryEn : p.CategoryUk,
                p.TargetText,
                isEn ? p.TranslationEn : p.TranslationUk,
                isEn ? p.TipEn : p.TipUk))
            .ToArray();
    }
}
