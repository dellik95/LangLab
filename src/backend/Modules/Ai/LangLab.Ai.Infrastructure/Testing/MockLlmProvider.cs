using LangLab.Ai.Application.Roleplay.Summary;
using LangLab.Ai.Application.Roleplay.Turns;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Placement;
using LangLab.Ai.Application.Roleplay;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Application.Speaking;
using LangLab.Ai.Application.StudyPlanner;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Application.Writing;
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
            AiAgentKeys.Roleplay => request.UserPrompt.Contains("ACTION=FINISH_SUMMARY", StringComparison.OrdinalIgnoreCase)
                ? BuildDeterministicRoleplaySummary(request.UserPrompt, sourceText, isUk)
                : BuildDeterministicRoleplayTurn(request.UserPrompt, sourceText, isUk),
            AiAgentKeys.WritingCoach => BuildDeterministicWritingReview(sourceText, isUk),
            AiAgentKeys.StudyPlanner => BuildDeterministicStudyPlan(request.UserPrompt, isUk),
            AiAgentKeys.SpeakingCoach => BuildDeterministicSpeakingFeedback(request.UserPrompt, sourceText, isUk),
            AiAgentKeys.PlacementAssessor => BuildDeterministicPlacementAssessment(request.UserPrompt, isUk),
            "course_architect" => BuildDeterministicCourseBlueprint(request.UserPrompt, isUk),
            "lesson_architect" => BuildDeterministicSingleLesson(request.UserPrompt, isUk),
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

    private static object BuildDeterministicCourseBlueprint(string prompt, bool isUk)
    {
        var titleLine = prompt.Split('\n').FirstOrDefault(l => l.StartsWith("Course / Material Title:", StringComparison.OrdinalIgnoreCase));
        var title = titleLine is not null ? titleLine["Course / Material Title:".Length..].Trim() : (isUk ? "Іспанська для подорожі" : "Travel Spanish A1");
        return new
        {
            title,
            slug = "spanish-studio-course",
            summary = isUk
                ? $"Інтерактивний курс на основі матеріалу «{title}» із живими діалогами, озвученням і практикою."
                : $"Interactive course synthesized from '{title}' with dialogues, audio vocabulary, and practice.",
            modules = new[]
            {
                new
                {
                    title = isUk ? $"Модуль 1: {title}" : $"Module 1: {title}",
                    summary = isUk ? "Базові ситуації спілкування та жива лексика." : "Core everyday communication and vocabulary.",
                    lessons = new[]
                    {
                        BuildDeterministicSingleLesson($"Lesson Topic / Title: {title} — 1", isUk),
                        BuildDeterministicSingleLesson($"Lesson Topic / Title: {title} — 2", isUk)
                    }
                }
            }
        };
    }

    private static object BuildDeterministicSingleLesson(string prompt, bool isUk)
    {
        var titleLine = prompt.Split('\n').FirstOrDefault(l => l.StartsWith("Lesson Topic / Title:", StringComparison.OrdinalIgnoreCase));
        var title = titleLine is not null ? titleLine["Lesson Topic / Title:".Length..].Trim() : (isUk ? "Знайомство та кав’ярня" : "Greetings & Cafe");
        return new
        {
            title,
            summary = isUk ? "Живі фрази, міні-діалог, культурна порада та інтерактивний тест." : "Essential phrases, mini-dialogue, cultural tip, and interactive quiz.",
            location = "Barcelona · A1",
            estimatedMinutes = 15,
            xpReward = 65,
            objectives = isUk
                ? new[] { "Вітатися та ввічливо замовляти в кав’ярні", "Розуміти базові репліки співрозмовника" }
                : new[] { "Greet people and order politely at a cafe", "Understand everyday responses" },
            sections = new[]
            {
                new
                {
                    id = "sec-1",
                    label = "01 · Старт",
                    title,
                    description = isUk ? "Сформовано на основі ваших слайдів та нотаток." : "Synthesized from your slides and notes.",
                    blocks = new object[]
                    {
                        new
                        {
                            kind = "vocabulary",
                            title = isUk ? "Ключові фрази" : "Key Phrases",
                            notes = new[] { isUk ? "Натискайте на аудіо, щоб почути вимову." : "Tap audio to listen and repeat." },
                            examples = new[]
                            {
                                new { target = "¡Hola! Buenos días.", translation = isUk ? "Привіт! Доброго ранку." : "Hi! Good morning.", phonetics = "ола, буенос діас", ipa = "ˈola ˈbwenos ˈðias" },
                                new { target = "Un café con leche, por favor.", translation = isUk ? "Каву з молоком, будь ласка." : "A coffee with milk, please.", phonetics = "ун кафе кон лече, пор фавор", ipa = "un kaˈfe kon ˈletʃe poɾ faˈβoɾ" }
                            }
                        },
                        new
                        {
                            kind = "dialogue",
                            title = isUk ? "Міні-діалог у кав’ярні" : "Cafe Mini-Dialogue",
                            notes = new[] { isUk ? "Прочитайте за ролями." : "Read aloud by roles." },
                            dialogue = new[]
                            {
                                new { speaker = "Ana", target = "¡Buenos días! Quisiera un café con leche, por favor.", translation = isUk ? "Доброго ранку! Я б хотіла каву з молоком, будь ласка." : "Good morning! I'd like a coffee with milk, please.", note = (string?)(isUk ? "Ввічливе замовлення" : "Polite request") },
                                new { speaker = "Camarero", target = "¡Claro! Enseguida. ¿Algo más?", translation = isUk ? "Звісно! Зараз принесу. Щось іще?" : "Of course! Right away. Anything else?", note = (string?)null }
                            }
                        },
                        new
                        {
                            kind = "callout",
                            title = isUk ? "Культурна порада" : "Cultural Tip",
                            notes = Array.Empty<string>(),
                            callout = new
                            {
                                tone = "culture",
                                title = isUk ? "Традиції в Барселоні" : "Barcelona Tip",
                                body = isUk ? "У кав’ярнях завжди доречно додати «por favor» і «gracias»." : "Adding 'por favor' and 'gracias' always creates a warm impression."
                            }
                        }
                    }
                }
            },
            practiceWords = new[] { "¡Hola!", "Gracias", "Por favor", "Un café" },
            practiceGaps = new[] { new { prompt = "Un café con leche, ___ favor.", solution = "por" } },
            practiceTranslations = new[] { new { prompt = isUk ? "Доброго ранку!" : "Good morning!", solution = "¡Buenos días!" } },
            quiz = new[]
            {
                new
                {
                    prompt = isUk ? "Як ввічливо попросити рахунок іспанською?" : "How do you politely ask for the bill in Spanish?",
                    options = new[] { "La cuenta, por favor.", "Hasta mañana.", "Mucho gusto." },
                    answer = 0,
                    why = isUk ? "«La cuenta, por favor» означає «Рахунок, будь ласка»." : "'La cuenta, por favor' means 'The bill, please'."
                }
            },
            reviewTerms = new[]
            {
                new { term = "Buenos días", meaning = isUk ? "Доброго ранку" : "Good morning" },
                new { term = "La cuenta, por favor", meaning = isUk ? "Рахунок, будь ласка" : "The bill, please" }
            },
            mission = new
            {
                title = isUk ? "Замовлення в Барселоні" : "Order in Barcelona",
                prompt = isUk ? "Напишіть короткий діалог-замовлення з 2 реплік." : "Write a short 2-line cafe order.",
                criteria = isUk ? new[] { "Використати привітання", "Додати por favor або gracias" } : new[] { "Use a greeting", "Include por favor or gracias" }
            }
        };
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

    private static RoleplayTurnOutput BuildDeterministicRoleplayTurn(string userPrompt, string learnerTurn, bool isUk)
    {
        var lower = learnerTurn.ToLowerInvariant();
        var completed = new List<string>();
        var isRestaurant = userPrompt.Contains("SCENARIO_ID=restaurant-madrid", StringComparison.OrdinalIgnoreCase);
        var isHotel = userPrompt.Contains("SCENARIO_ID=hotel-checkin", StringComparison.OrdinalIgnoreCase);
        var isCafe = userPrompt.Contains("SCENARIO_ID=cafe-smalltalk", StringComparison.OrdinalIgnoreCase);

        if (isRestaurant)
        {
            if (lower.Contains("hola") || lower.Contains("buenas") || lower.Contains("agua") || lower.Contains("café") || lower.Contains("vino") || lower.Contains("bebida"))
                completed.Add("greet");
            if (lower.Contains("paella") || lower.Contains("tapas") || lower.Contains("tortilla") || lower.Contains("quiero") || lower.Contains("quisiera") || lower.Contains("pedir") || lower.Contains("plato") || lower.Contains("comer"))
                completed.Add("order");
            if (lower.Contains("cuenta") || lower.Contains("pagar") || lower.Contains("tarjeta"))
                completed.Add("bill");
        }
        else if (isHotel)
        {
            if (lower.Contains("reserva") || lower.Contains("nombre") || lower.Contains("llamo") || lower.Contains("habitación"))
                completed.Add("confirm");
            if (lower.Contains("desayuno") || lower.Contains("hora") || lower.Contains("piscina"))
                completed.Add("breakfast");
            if (lower.Contains("wifi") || lower.Contains("wi-fi") || lower.Contains("contraseña") || lower.Contains("salida") || lower.Contains("check-out"))
                completed.Add("wifi");
        }
        else if (isCafe)
        {
            if (lower.Contains("llamo") || lower.Contains("soy de") || lower.Contains("hola"))
                completed.Add("intro");
            if (lower.Contains("gusta") || lower.Contains("tiempo libre") || lower.Contains("música") || lower.Contains("leer") || lower.Contains("viajar"))
                completed.Add("hobby");
            if (lower.Contains("?") || lower.Contains("y tú") || lower.Contains("qué te"))
                completed.Add("question");
        }
        else
        {
            if (lower.Contains("dolor") || lower.Contains("duele") || lower.Contains("tos") || lower.Contains("fiebre") || lower.Contains("días"))
                completed.Add("symptoms");
            if (lower.Contains("alerg") || lower.Contains("temperatura") || lower.Contains("no tengo"))
                completed.Add("allergies");
            if (lower.Contains("pastilla") || lower.Contains("medicamento") || lower.Contains("dosis") || lower.Contains("receta") || lower.Contains("cuántas"))
                completed.Add("prescription");
        }

        string reply;
        if (isRestaurant && completed.Contains("bill"))
        {
            reply = "¡Por supuesto! Aquí tiene la cuenta: son 24 euros. ¿Prefiere pagar con tarjeta o en efectivo? ¡Muchas gracias por su visita!";
        }
        else if (isRestaurant && completed.Contains("order"))
        {
            reply = "¡Excelente elección! Nuestra paella está deliciosa hoy. Se la traigo enseguida. ¿Desea algo más o le traigo la cuenta cuando termine?";
        }
        else if (isRestaurant)
        {
            reply = "¡Muy bien! Enseguida le traigo la bebida. ¿Ya sabe qué plato principal desea pedir?";
        }
        else if (isHotel)
        {
            reply = "¡Perfecto! Aquí tiene la llave de la habitación 304. El desayuno es de 7:30 a 10:30 y la clave del Wi-Fi es Sol2026. ¿Necesita algo más?";
        }
        else if (isCafe)
        {
            reply = "¡Qué interesante! A mí también me encanta conocer gente nueva y explorar la ciudad los fines de semana. ¿Qué te gusta hacer en tu tiempo libre?";
        }
        else
        {
            reply = "Entiendo perfectamente. Voy a recetarle un jarabe cada ocho horas durante cinco días y mucho descanso. ¿Tiene alguna alergia a medicamentos?";
        }

        var corrections = new List<TutorCorrectionDto>();
        if (lower.Contains("soy en"))
        {
            corrections.Add(new TutorCorrectionDto(
                "soy en",
                "estoy en",
                isUk ? "Для місця розташування вживаємо «estar»." : "Use 'estar' for physical location."));
        }

        return new RoleplayTurnOutput(
            Reply: reply,
            Explanation: isUk
                ? "Чудова репліка в межах сценарію! Продовжуйте діалог іспанською, щоб закрити всі місії."
                : "Great in-character turn! Keep the conversation flowing in Spanish to complete all missions.",
            Corrections: corrections,
            Tips: isUk
                ? ["Використовуйте «Quisiera...» або «¿Me podría traer...?» для ввічливого прохання."]
                : ["Use 'Quisiera...' or '¿Me podría traer...?' for polite requests."],
            CompletedMissionIds: completed,
            FollowUpPrompts: isRestaurant
                ? ["Quisiera una paella de verduras, por favor.", "¿Me podría traer la cuenta, por favor?"]
                : ["Muchas gracias, todo está muy claro.", "¿A qué hora empieza mañana?"]);
    }

    private static RoleplayFinishAgentOutput BuildDeterministicRoleplaySummary(string userPrompt, string transcript, bool isUk)
    {
        var hasMultipleMissions = userPrompt.Contains("bill", StringComparison.OrdinalIgnoreCase)
            || userPrompt.Contains("wifi", StringComparison.OrdinalIgnoreCase)
            || userPrompt.Contains("question", StringComparison.OrdinalIgnoreCase)
            || userPrompt.Contains("prescription", StringComparison.OrdinalIgnoreCase);

        var score = hasMultipleMissions ? 92 : 78;
        return new RoleplayFinishAgentOutput(
            OverallScore: score,
            GoalAchieved: hasMultipleMissions,
            StrongPhrases:
            [
                "Quisiera pedir el plato del día, por favor.",
                "¿Me podría traer la cuenta, por favor?"
            ],
            ImprovementTips: isUk
                ? [
                    "Додавайте ввічливі формули на початку прохання («Disculpe», «Por favor»).",
                    "Використовуйте повні речення для уточнення деталей замовлення."
                  ]
                : [
                    "Add polite openers like 'Disculpe' and 'Por favor' to sound more natural.",
                    "Use complete sentences when clarifying details."
                  ],
            NextStepHint: isUk
                ? "Спробуйте сценарій рівня A2 («Заселення в готель»), щоб закріпити запитання про час та умови."
                : "Try the A2 Hotel Check-in scenario next to practice asking practical travel questions.");
    }

    private static WritingCoachAgentOutput BuildDeterministicWritingReview(string sourceText, bool isUk)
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

    private static StudyPlanAgentOutput BuildDeterministicStudyPlan(string userPrompt, bool isUk)
    {
        var budgetMatch = Regex.Match(userPrompt, @"DAILY_MINUTES_BUDGET=(\d+)");
        var dailyBudget = budgetMatch.Success && int.TryParse(budgetMatch.Groups[1].Value, out var parsed)
            ? Math.Clamp(parsed, 5, 120)
            : 15;

        var lessonIdMatches = Regex.Matches(userPrompt, @"- ([0-9a-fA-F-]{36})\s*\|\s*([A-Z0-9]+)\s*\|\s*([^(\r\n]+)");
        var publishedIds = lessonIdMatches
            .Select(m => (Id: Guid.TryParse(m.Groups[1].Value, out var g) ? g : Guid.Empty, Title: m.Groups[3].Value.Trim()))
            .Where(x => x.Id != Guid.Empty)
            .ToArray();

        var items = new List<RawStudyPlanItemOutput>();
        for (var day = 1; day <= 7; day++)
        {
            if (day is 1 or 3 or 5 && publishedIds.Length > 0)
            {
                var lesson = publishedIds[(day / 2) % publishedIds.Length];
                var lessonMins = Math.Min(dailyBudget, Math.Max(5, dailyBudget - 3));
                items.Add(new RawStudyPlanItemOutput(
                    DayIndex: day,
                    ActivityType: "lesson",
                    Title: lesson.Title,
                    ContentId: lesson.Id,
                    Minutes: lessonMins,
                    Reason: isUk ? "Основний урок каталогу для системного прогресу." : "Core published lesson to advance your CEFR path."));

                if (dailyBudget - lessonMins >= 3)
                {
                    items.Add(new RawStudyPlanItemOutput(
                        DayIndex: day,
                        ActivityType: "vocabulary",
                        Title: isUk ? "Швидке повторення слів" : "Quick vocabulary review",
                        ContentId: null,
                        Minutes: dailyBudget - lessonMins,
                        Reason: isUk ? "Закріплення нових слів із уроку." : "Reinforce key words from the lesson."));
                }
            }
            else if (day is 2 or 6)
            {
                items.Add(new RawStudyPlanItemOutput(
                    DayIndex: day,
                    ActivityType: "practice",
                    Title: isUk ? "Інтерактивні вправи на граматику" : "Interactive grammar drills",
                    ContentId: null,
                    Minutes: Math.Min(dailyBudget, 10),
                    Reason: isUk ? "Тренування типових структур без перевантаження." : "Targeted drills within your daily time budget."));
            }
            else if (day == 4)
            {
                items.Add(new RawStudyPlanItemOutput(
                    DayIndex: day,
                    ActivityType: "roleplay",
                    Title: isUk ? "Рольовий діалог у ресторані" : "Restaurant roleplay dialogue",
                    ContentId: null,
                    Minutes: Math.Min(dailyBudget, 10),
                    Reason: isUk ? "Жива розмовна практика в безпечному сценарії." : "Build speaking confidence in a guided scenario."));
            }
            else
            {
                items.Add(new RawStudyPlanItemOutput(
                    DayIndex: day,
                    ActivityType: "grammar",
                    Title: isUk ? "Повторення ключових правил тижня" : "Weekly grammar reference review",
                    ContentId: null,
                    Minutes: Math.Min(dailyBudget, 10),
                    Reason: isUk ? "Спокійне закріплення вивченого за тиждень." : "Consolidate what you learned throughout the week."));
            }
        }

        return new StudyPlanAgentOutput(
            Rationale: isUk
                ? $"План на 7 днів збалансовано під ваш темп ({dailyBudget} хв/день): чергуємо уроки каталогу, словник, практику та живі діалоги."
                : $"Your 7-day plan fits your {dailyBudget} min/day budget by alternating published lessons, vocabulary, practice drills, and dialogues.",
            Items: items);
    }

    private static SpeakingCoachAgentOutput BuildDeterministicSpeakingFeedback(string userPrompt, string transcript, bool isUk)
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

    private static PlacementAgentOutput BuildDeterministicPlacementAssessment(string userPrompt, bool isUk)
    {
        var baselineMatch = Regex.Match(userPrompt, @"Baseline CEFR level from diagnostic scoring:\s*(A1|A2|B1|B2|C1|C2)", RegexOptions.IgnoreCase);
        var level = baselineMatch.Success ? baselineMatch.Groups[1].Value.ToUpperInvariant() : "A1";

        var summary = isUk
            ? $"На основі ваших відповідей у тесті оптимальний стартовий рівень — CEFR {level}. Програма автоматично адаптує уроки та вправи саме під цей рівень."
            : $"Based on your diagnostic test answers, your optimal starting level is CEFR {level}. Your curriculum and drills will adapt directly to this level.";

        var strengths = isUk
            ? new[]
            {
                $"Впевнена база для старту на рівні {level}",
                "Розуміння ключових конструкцій у контексті"
            }
            : new[]
            {
                $"Solid foundation to start at CEFR {level}",
                "Good grasp of core structures in context"
            };

        var focusAreas = isUk
            ? new[]
            {
                "Системне відпрацювання дієслівних часів і прийменників",
                "Активне розширення словникового запасу через SRS і діалоги"
            }
            : new[]
            {
                "Consistent practice with verb tenses and prepositions",
                "Expanding active vocabulary through SRS and dialogues"
            };

        return new PlacementAgentOutput(level, summary, strengths, focusAreas);
    }
}
