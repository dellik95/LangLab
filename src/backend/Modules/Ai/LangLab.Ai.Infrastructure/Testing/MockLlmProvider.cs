using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;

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

    [GeneratedRegex(@"Requested exercise count:\s*(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex ExerciseCountRegex();

    [GeneratedRegex(@"Requested exercise type:\s*([a-zA-Z_]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ExerciseTypeRegex();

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

        object output = request.AgentKey switch
        {
            AiAgentKeys.Tutor => BuildDeterministicTutorReply(sourceText, isUk),
            AiAgentKeys.ExerciseGenerator => BuildDeterministicExerciseSet(request.UserPrompt, sourceText, isUk),
            _ => BuildDeterministicTranslation(sourceText, sourceLang, targetLang, isUk)
        };

        var rawJson = JsonSerializer.Serialize(output, JsonOptions);
        var typedOutput = output is TOutput direct
            ? direct
            : JsonSerializer.Deserialize<TOutput>(rawJson, JsonOptions);

        var inputTokens = Math.Max(80, (request.SystemPrompt.Length + request.UserPrompt.Length) / 4);
        var outputTokens = Math.Max(60, rawJson.Length / 4);
        return new AiProviderResponse<TOutput>(typedOutput, rawJson, inputTokens, outputTokens, ProviderName, request.Model);
    }

    private static TutorAgentOutput BuildDeterministicTutorReply(string studentMessage, bool isUk)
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

    private static ExerciseGeneratorAgentOutput BuildDeterministicExerciseSet(string userPrompt, string topic, bool isUk)
    {
        var countMatch = ExerciseCountRegex().Match(userPrompt);
        var count = countMatch.Success && int.TryParse(countMatch.Groups[1].Value, out var parsed)
            ? Math.Clamp(parsed, 1, 10)
            : 5;

        var typeMatch = ExerciseTypeRegex().Match(userPrompt);
        var requestedType = typeMatch.Success ? typeMatch.Groups[1].Value : "Mixed";
        var isMixed = string.Equals(requestedType, "Mixed", StringComparison.OrdinalIgnoreCase);

        string[] cycle = ["MultipleChoice", "FillInBlank", "TrueFalse", "Translation", "WordOrder"];
        var items = new List<GeneratedExerciseItemOutput>(count);

        for (var i = 0; i < count; i++)
        {
            var itemType = isMixed ? cycle[i % cycle.Length] : requestedType;
            var n = i + 1;
            items.Add(itemType switch
            {
                "FillInBlank" => new GeneratedExerciseItemOutput(
                    ExerciseType: "FillInBlank",
                    Difficulty: "Medium",
                    Prompt: isUk
                        ? $"({topic} #{n}) Заповніть пропуск правильною формою дієслова:"
                        : $"({topic} #{n}) Fill in the blank with the right verb form:",
                    Hint: isUk ? "Зверніть увагу на особу «yo»." : "Pay attention to the first-person singular 'yo'.",
                    Explanation: isUk
                        ? "Для «yo» у теперішньому часі дієслово «hablar» має форму «hablo»."
                        : "For 'yo' in present tense, 'hablar' conjugates as 'hablo'.",
                    Sentence: "Yo ___ español cada día.",
                    AcceptedBlanks: [["hablo"]]),

                "TrueFalse" => new GeneratedExerciseItemOutput(
                    ExerciseType: "TrueFalse",
                    Difficulty: "Easy",
                    Prompt: isUk
                        ? $"({topic} #{n}) Визначте, чи правильне твердження:"
                        : $"({topic} #{n}) Decide whether the statement is true or false:",
                    Hint: isUk ? "Згадайте правило вживання «estar»." : "Recall when 'estar' is used.",
                    Explanation: isUk
                        ? "Так! Для розташування в іспанській вживається «estar»."
                        : "Correct! Physical location in Spanish uses 'estar'.",
                    Statement: isUk
                        ? "Для опису місцезнаходження в іспанській мові використовується дієслово «estar»."
                        : "In Spanish, physical location is expressed with the verb 'estar'.",
                    CorrectBool: true),

                "Translation" => new GeneratedExerciseItemOutput(
                    ExerciseType: "Translation",
                    Difficulty: "Medium",
                    Prompt: isUk
                        ? $"({topic} #{n}) Перекладіть речення іспанською:"
                        : $"({topic} #{n}) Translate the sentence into Spanish:",
                    Hint: isUk ? "Ввічливе «будь ласка» — «por favor»." : "Polite 'please' is 'por favor'.",
                    Explanation: isUk
                        ? "Правильний варіант: «Un café con leche, por favor.»"
                        : "Natural translation: 'Un café con leche, por favor.'",
                    SourceText: isUk ? "Каву з молоком, будь ласка." : "A coffee with milk, please.",
                    Direction: "InstructionToTarget",
                    AcceptedTranslations: ["Un café con leche, por favor", "Un café con leche, por favor."]),

                "WordOrder" => new GeneratedExerciseItemOutput(
                    ExerciseType: "WordOrder",
                    Difficulty: "Medium",
                    Prompt: isUk
                        ? $"({topic} #{n}) Складіть правильне речення зі слів:"
                        : $"({topic} #{n}) Arrange the words into a correct Spanish sentence:",
                    Hint: isUk ? "Почніть із «Me»." : "Start with 'Me'.",
                    Explanation: isUk
                        ? "Правильний порядок слів: «Me gusta aprender español»."
                        : "Correct word order: 'Me gusta aprender español'.",
                    OrderedTokens: ["Me", "gusta", "aprender", "español"],
                    ShuffledTokens: ["español", "gusta", "Me", "aprender"]),

                _ => new GeneratedExerciseItemOutput(
                    ExerciseType: "MultipleChoice",
                    Difficulty: "Easy",
                    Prompt: isUk
                        ? $"({topic} #{n}) Оберіть правильну форму: «Nosotros ___ en Madrid.»"
                        : $"({topic} #{n}) Choose the correct form: \"Nosotros ___ en Madrid.\"",
                    Hint: isUk ? "Місцезнаходження + множина «nosotros»." : "Location + 'nosotros' plural.",
                    Explanation: isUk
                        ? "Для розташування використовується «estar», а для «nosotros» — «estamos»."
                        : "Location takes 'estar', and for 'nosotros' it is 'estamos'.",
                    Options: ["somos", "estamos", "son", "están"],
                    CorrectIndex: 1)
            });
        }

        return new ExerciseGeneratorAgentOutput(items);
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
