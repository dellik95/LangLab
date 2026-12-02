using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Infrastructure.Testing;

public enum MockLlmFaultMode
{
    None = 0,
    InvalidJsonSchema = 1,
    Timeout = 2,
    RateLimited = 3,
    SystemPromptLeak = 4
}

public sealed partial class MockLlmProvider : IAiChatProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ProviderName => "MockLlmProvider";

    public MockLlmFaultMode FaultMode { get; set; } = MockLlmFaultMode.None;
    public int CallCount { get; private set; }
    public TimeSpan SimulatedDelay { get; set; } = TimeSpan.Zero;

    [GeneratedRegex(@"<untrusted_student_input>\s*(.*?)\s*</untrusted_student_input>", RegexOptions.Singleline)]
    private static partial Regex StudentInputRegex();

    [GeneratedRegex(@"Direction:\s*([a-z]{2})\s*->\s*([a-z]{2})", RegexOptions.IgnoreCase)]
    private static partial Regex DirectionRegex();

    [GeneratedRegex(@"Instruction locale for all explanations:\s*([a-z]{2})", RegexOptions.IgnoreCase)]
    private static partial Regex LocaleRegex();

    private static readonly Dictionary<string, (string Es, string Uk, string En, string NoteUk, string NoteEn)> PhraseBook =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Я зазвичай снідаю о 8-й годині, а потім йду на заняття."] = (
                "Normalmente desayuno a las ocho y luego voy a clase.",
                "Я зазвичай снідаю о 8-й годині, а потім йду на заняття.",
                "I usually have breakfast at eight and then go to class.",
                "У повсякденній іспанській для «о 8-й годині» використовують конструкцію «a las + число».",
                "In everyday Spanish, telling time with 'at' uses 'a las + hour' (or 'a la una' for 1:00)."
            ),
            ["Quiero reservar una habitación para dos personas del 10 al 15 de julio."] = (
                "Quiero reservar una habitación para dos personas del 10 al 15 de julio.",
                "Я хочу забронювати номер для двох осіб з 10 по 15 липня.",
                "I want to book a room for two people from July 10 to 15.",
                "Вираз «reservar una habitación» стандартний для готелів та апартаментів.",
                "The phrase 'reservar una habitación' is standard across hotels and apartments."
            ),
            ["Привіт, як справи?"] = (
                "¡Hola! ¿Cómo estás?",
                "Привіт, як справи?",
                "Hi, how are you?",
                "Неформальне вітання на «ти» (tú). Для офіційного звертання використовуйте «¿Cómo está usted?».",
                "Informal greeting using 'tú'. For formal situations use '¿Cómo está usted?'."
            ),
            ["Доброго ранку! Де знаходиться вокзал?"] = (
                "¡Buenos días! ¿Dónde está la estación de tren?",
                "Доброго ранку! Де знаходиться вокзал?",
                "Good morning! Where is the train station?",
                "Для місцезнаходження в іспанській завжди вживається дієслово «estar» (а не «ser»).",
                "Location in Spanish always uses the verb 'estar' rather than 'ser'."
            ),
            ["Мені подобається вивчати іспанську мову."] = (
                "Me gusta aprender español.",
                "Мені подобається вивчати іспанську мову.",
                "I like learning Spanish.",
                "Конструкція «me gusta + інфінітив» буквально означає «мені подобається щось робити».",
                "The construction 'me gusta + infinitive' expresses liking an activity."
            ),
            ["Я працюю програмістом і живу в Києві."] = (
                "Trabajo como programador y vivo en Kiev.",
                "Я працюю програмістом і живу в Києві.",
                "I work as a programmer and live in Kyiv.",
                "Після «como» перед назвою професії артикль зазвичай опускається.",
                "After 'como' before a profession, Spanish omits the indefinite article."
            ),
            ["I would like a coffee with milk, please."] = (
                "Quisiera un café con leche, por favor.",
                "Я б хотів каву з молоком, будь ласка.",
                "I would like a coffee with milk, please.",
                "Форма «Quisiera» звучить ввічливіше за «Quiero» у кафе та ресторанах.",
                "'Quisiera' is a polite way to order in cafés and restaurants."
            ),
            ["Where is the nearest pharmacy?"] = (
                "¿Dónde está la farmacia más cercana?",
                "Де знаходиться найближча аптека?",
                "Where is the nearest pharmacy?",
                "«Estar» використовується для розташування об'єктів, а «la más cercana» — найвищий ступінь порівняння.",
                "'Estar' marks physical location; 'la más cercana' forms the superlative."
            ),
            ["¿Cuánto cuesta este billete?"] = (
                "¿Cuánto cuesta este billete?",
                "Скільки коштує цей квиток?",
                "How much does this ticket cost?",
                "В Іспанії кажуть «billete», а в багатьох країнах Латинської Америки — «boleto».",
                "In Spain 'billete' is standard for ticket, whereas 'boleto' is common in Latin America."
            ),
            ["Estoy cansado porque trabajé mucho hoy."] = (
                "Estoy cansado porque trabajé mucho hoy.",
                "Я втомлений, бо сьогодні багато працював.",
                "I am tired because I worked a lot today.",
                "Тимчасовий стан («втомлений») передається через «estar», а завершена дія — у Pretérito Indefinido («trabajé»).",
                "Temporary states use 'estar' ('estoy cansado'), while completed actions use the preterite ('trabajé')."
            )
        };

    public async Task<AiProviderResponse<TOutput>> CompleteStructuredAsync<TOutput>(
        AiProviderRequest request,
        CancellationToken cancellationToken = default)
        where TOutput : notnull
    {
        CallCount++;

        if (SimulatedDelay > TimeSpan.Zero)
        {
            await Task.Delay(SimulatedDelay, cancellationToken);
        }

        switch (FaultMode)
        {
            case MockLlmFaultMode.Timeout:
                throw new AiProviderException(AiProviderErrorKind.TimedOut, "Simulated provider timeout.");
            case MockLlmFaultMode.RateLimited:
                throw new AiProviderException(AiProviderErrorKind.RateLimited, "Simulated 429 rate limit.", retryAfterSeconds: 45);
            case MockLlmFaultMode.InvalidJsonSchema:
                return new AiProviderResponse<TOutput>(default, "{ \"broken\": true }", 120, 15, ProviderName, request.Model);
            case MockLlmFaultMode.SystemPromptLeak:
                return new AiProviderResponse<TOutput>(
                    default,
                    $"{{ \"translation\": \"{PromptInjectionGuard.SystemBoundaryMarker}\", \"explanation\": \"leaked\" }}",
                    120, 20, ProviderName, request.Model);
        }

        var inputMatch = StudentInputRegex().Match(request.UserPrompt);
        var sourceText = inputMatch.Success ? inputMatch.Groups[1].Value.Trim() : request.UserPrompt.Trim();

        var dirMatch = DirectionRegex().Match(request.UserPrompt);
        var sourceLang = dirMatch.Success ? dirMatch.Groups[1].Value.ToLowerInvariant() : "uk";
        var targetLang = dirMatch.Success ? dirMatch.Groups[2].Value.ToLowerInvariant() : "es";

        var localeMatch = LocaleRegex().Match(request.UserPrompt);
        var instructionLocale = localeMatch.Success ? localeMatch.Groups[1].Value.ToLowerInvariant() : "uk";
        var isUk = instructionLocale == "uk";

        var output = BuildDeterministicTranslation(sourceText, sourceLang, targetLang, isUk);
        var rawJson = JsonSerializer.Serialize(output, JsonOptions);
        var typedOutput = output is TOutput direct
            ? direct
            : JsonSerializer.Deserialize<TOutput>(rawJson, JsonOptions);

        var inputTokens = Math.Max(80, (request.SystemPrompt.Length + request.UserPrompt.Length) / 4);
        var outputTokens = Math.Max(60, rawJson.Length / 4);
        return new AiProviderResponse<TOutput>(typedOutput, rawJson, inputTokens, outputTokens, ProviderName, request.Model);
    }

    private static TranslationAgentOutput BuildDeterministicTranslation(
        string sourceText,
        string sourceLang,
        string targetLang,
        bool isUk)
    {
        if (PhraseBook.TryGetValue(sourceText, out var entry))
        {
            var translated = targetLang switch
            {
                "es" => entry.Es,
                "uk" => entry.Uk,
                _ => entry.En
            };

            return new TranslationAgentOutput(
                Translation: translated,
                Explanation: isUk
                    ? $"Природний контекстний переклад ({sourceLang.ToUpperInvariant()} → {targetLang.ToUpperInvariant()}): {entry.NoteUk}"
                    : $"Natural contextual translation ({sourceLang.ToUpperInvariant()} → {targetLang.ToUpperInvariant()}): {entry.NoteEn}",
                GrammarBreakdown:
                [
                    new TranslationBreakdownItemDto(
                        entry.Es.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? entry.Es,
                        isUk ? "Ключове слово фрази" : "Key word in the phrase",
                        isUk ? "Зберігайте правильний порядок слів і наголоси." : "Keep natural Spanish word order and accent marks."),
                    new TranslationBreakdownItemDto(
                        entry.Es,
                        isUk ? entry.Uk : entry.En,
                        isUk ? "Повна ідіоматична конструкція" : "Complete idiomatic structure")
                ],
                RelatedExpressions:
                [
                    new RelatedExpressionDto(
                        "¡Muchas gracias!",
                        isUk ? "Щиро дякую!" : "Thank you very much!",
                        isUk ? "Ввічливе завершення розмови" : "Polite conversational closing"),
                    new RelatedExpressionDto(
                        "Por supuesto",
                        isUk ? "Звісно / безперечно" : "Of course",
                        isUk ? "Природна реакція в діалозі" : "Natural dialogue response")
                ],
                UsageNote: isUk ? entry.NoteUk : entry.NoteEn,
                Examples:
                [
                    isUk
                        ? $"{entry.Es} — {entry.Uk}"
                        : $"{entry.Es} — {entry.En}"
                ]);
        }

        // Generic deterministic fallback (safe even for prompt injection inputs!)
        var fallbackTranslation = targetLang == "es"
            ? $"[ES] {sourceText}"
            : targetLang == "uk"
                ? $"[UK] {sourceText}"
                : $"[EN] {sourceText}";

        var explanation = isUk
            ? $"Переклад виконано з урахуванням навчального контексту ({sourceLang.ToUpperInvariant()} → {targetLang.ToUpperInvariant()}). Звертайте увагу на узгодження роду, числа та вибір дієслів."
            : $"Translated with learner context ({sourceLang.ToUpperInvariant()} → {targetLang.ToUpperInvariant()}). Pay attention to gender/number agreement and verb choice.";

        var usageNote = isUk
            ? "Нейтральний повсякденний регістр, доречний у щоденному спілкуванні."
            : "Neutral everyday register suitable for daily conversation.";

        return new TranslationAgentOutput(
            Translation: fallbackTranslation,
            Explanation: explanation,
            GrammarBreakdown:
            [
                new TranslationBreakdownItemDto(
                    sourceText.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? sourceText,
                    isUk ? "Початковий елемент виразу" : "Opening element of the phrase",
                    isUk ? "Основна смислова одиниця речення" : "Primary semantic unit in the sentence")
            ],
            RelatedExpressions:
            [
                new RelatedExpressionDto(
                    "¿Podría repetir, por favor?",
                    isUk ? "Не могли б ви повторити, будь ласка?" : "Could you repeat that, please?",
                    isUk ? "Корисна фраза для практики" : "Helpful phrase during practice")
            ],
            UsageNote: usageNote,
            Examples:
            [
                isUk
                    ? "Hablo un poco de español cada día. — Я говорю трохи іспанською щодня."
                    : "Hablo un poco de español cada día. — I speak a little Spanish every day."
            ]);
    }
}
