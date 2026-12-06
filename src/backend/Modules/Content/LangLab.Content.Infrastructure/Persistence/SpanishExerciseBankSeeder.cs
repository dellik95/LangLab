using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Persistence;

/// <summary>
/// Idempotently seeds authentic Spanish (A1 & A2) exercises across all 6 ExerciseType modes
/// so students immediately have rich interactive practice sessions out of the box.
/// </summary>
public static class SpanishExerciseBankSeeder
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public static async Task<int> SeedAsync(ContentDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var existingByKey = await dbContext.Exercises
            .AsNoTracking()
            .Where(e => e.SourceKey != null)
            .Select(e => new { e.Id, SourceKey = e.SourceKey! })
            .ToDictionaryAsync(e => e.SourceKey, e => e.Id, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var linkedExerciseIds = await dbContext.LessonExercises
            .AsNoTracking()
            .Select(le => le.ExerciseId)
            .ToHashSetAsync(cancellationToken);

        var publishedLessonIdsByLevel = await (
            from l in dbContext.Lessons.AsNoTracking()
            join m in dbContext.Modules.AsNoTracking() on l.ModuleId equals m.Id
            join c in dbContext.Courses.AsNoTracking() on m.CourseId equals c.Id
            where c.TargetLanguage == LanguageCode.FromTrusted(SpanishLanguageSeed.Code) &&
                  c.Status == PublicationStatus.Published &&
                  m.Status == PublicationStatus.Published &&
                  l.Status == PublicationStatus.Published
            orderby c.LevelCode, m.Position, l.Position
            select new { c.LevelCode, l.Id }).ToListAsync(cancellationToken);

        var a1Lessons = publishedLessonIdsByLevel.Where(x => x.LevelCode == "A1").Select(x => x.Id).ToArray();
        var a2Lessons = publishedLessonIdsByLevel.Where(x => x.LevelCode == "A2").Select(x => x.Id).ToArray();

        var seeds = BuildSeedDefinitions();
        var addedCount = 0;
        var linkedCount = 0;

        for (var i = 0; i < seeds.Count; i++)
        {
            var seed = seeds[i];
            var targetPool = seed.LevelCode == "A2" && a2Lessons.Length > 0 ? a2Lessons : a1Lessons;
            Guid? targetLessonId = targetPool.Length > 0 ? targetPool[i % targetPool.Length] : null;

            if (existingByKey.TryGetValue(seed.SourceKey, out var existingId))
            {
                if (targetLessonId.HasValue && !linkedExerciseIds.Contains(existingId))
                {
                    dbContext.LessonExercises.Add(LessonExercise.Create(targetLessonId.Value, existingId, i + 1));
                    linkedExerciseIds.Add(existingId);
                    linkedCount++;
                }

                continue;
            }

            var lang = LanguageCode.FromTrusted(SpanishLanguageSeed.Code);
            if (Level.Create(DefaultLocales.CefrScale, seed.LevelCode).Value is not Level level)
            {
                continue;
            }
            var outcome = Exercise.Create(
                lang,
                DefaultLocales.Ukrainian,
                level,
                seed.Type,
                seed.Difficulty,
                seed.AccentPolicy,
                seed.Topic,
                seed.Prompt,
                seed.Hint,
                seed.Explanation,
                seed.PayloadJson,
                seed.AnswerKeyJson,
                PublicationStatus.Published,
                seed.Direction,
                seed.SourceKey,
                seed.Options);

            if (outcome.Value is Exercise ex)
            {
                dbContext.Exercises.Add(ex);
                if (targetLessonId.HasValue)
                {
                    dbContext.LessonExercises.Add(LessonExercise.Create(targetLessonId.Value, ex.Id, i + 1));
                    linkedExerciseIds.Add(ex.Id);
                }

                addedCount++;
            }
        }

        if (addedCount > 0 || linkedCount > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return addedCount;
    }

    private sealed record SeedDef(
        string SourceKey,
        string LevelCode,
        ExerciseType Type,
        ExerciseDifficulty Difficulty,
        AccentPolicy AccentPolicy,
        TranslationDirection? Direction,
        string Topic,
        string Prompt,
        string? Hint,
        string Explanation,
        string PayloadJson,
        string AnswerKeyJson,
        string[]? Options = null);

    private static IReadOnlyList<SeedDef> BuildSeedDefinitions() =>
    [
        // --- MultipleChoice (A1 & A2) ---
        Mc("es-a1-mc-greetings-1", "A1", ExerciseDifficulty.Easy, "Привітання",
            "Як правильно привітатися іспанською вранці?",
            "Слово для ранку походить від «días» (дні).",
            "«Buenos días» використовується від світанку до обіду (приблизно до 14:00).",
            ["Buenas noches", "Buenos días", "Hasta mañana", "Por favor"], 1),

        Mc("es-a1-mc-ser-1", "A1", ExerciseDifficulty.Easy, "Дієслово ser",
            "Оберіть правильну форму дієслова ser: «Nosotros ___ de Ucrania.»",
            "Множина 1-ї особи (nosotros).",
            "Дієслово «ser» у формі «nosotros» має форму «somos».",
            ["soy", "eres", "somos", "son"], 2),

        Mc("es-a1-mc-articles-1", "A1", ExerciseDifficulty.Easy, "Артиклі",
            "Який означений артикль потрібен перед словом «___ agua» (в однині)?",
            "Слова жіночого роду, що починаються з наголошеного «a-», мають особливе правило.",
            "Перед іменником жіночого роду однини з наголошеним початковим «a-» вживається «el» для милозвучності: «el agua fría».",
            ["la", "el", "los", "unas"], 1),

        Mc("es-a2-mc-reflexive-1", "A2", ExerciseDifficulty.Medium, "Зворотні дієслова",
            "Оберіть правильну форму: «Yo ___ a las 7 de la mañana.» (despertarse)",
            "Для особи «yo» зворотний займенник — «me», а корінь e→ie.",
            "«Me despierto» — 1-ша особа однини зворотного дієслова «despertarse» (прокидатися).",
            ["te despiertas", "me despierto", "se despierta", "nos despertamos"], 1),

        Mc("es-a2-mc-preterito-1", "A2", ExerciseDifficulty.Medium, "Pretérito Indefinido",
            "Оберіть правильну форму минулого часу: «Ayer nosotros ___ a Madrid.» (ir)",
            "Дієслово «ir» у Pretérito Indefinido неправильне (корінь fu-).",
            "«Fuimos» — форма «nosotros» для дієслова «ir» (а також «ser») у Pretérito Indefinido.",
            ["vamos", "íbamos", "fuimos", "fueron"], 2),

        Mc("es-a2-mc-por-para-1", "A2", ExerciseDifficulty.Hard, "Por vs Para",
            "Оберіть правильний прийменник: «Este regalo es ___ ti.»",
            "Тут ідеться про отримувача подарунка.",
            "Прийменник «para» використовується для позначення адресата або мети: «para ti» (для тебе).",
            ["por", "para", "desde", "hacia"], 1),

        // --- FillInBlank (A1 & A2, including #23 canonical fixture!) ---
        Fib("es-a2-fib-reflexive-1", "A2", ExerciseDifficulty.Medium, AccentPolicy.Lenient, "Щоденна рутина",
            "Заповніть пропуск правильним зворотним дієсловом (levantarse / despertarse):",
            "Yo ___ a las siete.",
            "Особа «yo» + зворотний займенник «me».",
            "Правильно: «me levanto» (я встаю) або «me despierto» (я прокидаюся).",
            [["me levanto", "me despierto"]]),

        Fib("es-a1-fib-ser-estar-1", "A1", ExerciseDifficulty.Easy, AccentPolicy.Lenient, "Дієслово estar",
            "Заповніть пропуск формою дієслова «estar» для місцезнаходження:",
            "Madrid ___ en España.",
            "Для місцезнаходження завжди використовуємо «estar» у 3-й особі однини.",
            "«Está» (з наголосом на á) означає «знаходиться». Без наголосу «esta» — це вказівний займенник «ця».",
            [["está"]]),

        Fib("es-a1-fib-tener-1", "A1", ExerciseDifficulty.Easy, AccentPolicy.Lenient, "Дієслово tener",
            "Заповніть пропуск, щоб сказати про свій вік (25 років):",
            "Yo ___ veinticinco años.",
            "Для віку в іспанській використовують дієслово «tener» (мати).",
            "В іспанській вік виражають через «tener»: «Yo tengo veinticinco años».",
            [["tengo"]]),

        Fib("es-a2-fib-gustar-1", "A2", ExerciseDifficulty.Medium, AccentPolicy.Lenient, "Дієслово gustar",
            "Заповніть пропуск у конструкції «gustar» із множиною:",
            "A mí me ___ los libros de historia.",
            "Іменник «los libros» стоїть у множині.",
            "Оскільки підмет «los libros» у множині, дієслово «gustar» набуває форми «gustan».",
            [["gustan"]]),

        Fib("es-a1-fib-enye-1", "A1", ExerciseDifficulty.Easy, AccentPolicy.Lenient, "Орфографія ñ",
            "Напишіть слово «Іспанія» іспанською (зверніть увагу на літеру ñ):",
            "Quiero viajar a ___ este verano.",
            "Використовуйте спеціальний символ ñ із панелі нижче.",
            "Літера «ñ» — окрема літера іспанської абетки, тому «Espana» є помилкою. Правильно: «España».",
            [["España"]]),

        // --- TrueFalse (A1 & A2) ---
        Tf("es-a1-tf-h-silent", "A1", ExerciseDifficulty.Easy, "Фонетика",
            "Визначте, чи правильне твердження:",
            "В іспанській мові літера «h» на початку слова (наприклад, «hola», «hotel») не вимовляється.",
            "Згадайте, як звучить «¡Hola!».",
            "Так! Літера «h» в іспанській мові завжди німа (крім буквосполучення «ch»).",
            true),

        Tf("es-a1-tf-enye-same", "A1", ExerciseDifficulty.Easy, "Абетка",
            "Визначте, чи правильне твердження:",
            "Слова «año» та «ano» мають однакове значення, просто «ñ» ставлять для краси.",
            "Подумайте про фонетику та значення літери ñ.",
            "Ні! «ñ» — це окрема літера, яка кардинально змінює звучання й значення слова («año» = рік).",
            false),

        Tf("es-a2-tf-estar-location", "A2", ExerciseDifficulty.Medium, "Ser vs Estar",
            "Визначте, чи правильне твердження:",
            "Для опису географічного розташування міста чи будівлі в іспанській використовують дієслово «estar».",
            "Наприклад: «Barcelona ___ en Cataluña».",
            "Правильно! Попри те що місто не пересувається, географічне розташування в іспанській завжди передається через «estar».",
            true),

        Tf("es-a2-tf-double-negation", "A2", ExerciseDifficulty.Medium, "Заперечення",
            "Визначте, чи правильне твердження:",
            "В іспанській мові подвійне заперечення (наприклад, «No quiero nada») є граматичною помилкою.",
            "Порівняйте з українською («Я нічого не хочу»).",
            "Ні! На відміну від англійської, в іспанській подвійне заперечення є нормою: «No quiero nada».",
            false),

        // --- WordOrder (A1 & A2) ---
        Wo("es-a1-wo-intro-1", "A1", ExerciseDifficulty.Easy, "Знайомство",
            "Складіть речення у правильному порядку слів:",
            "Почніть із «Me llamo...».",
            "Стандартний порядок для представлення себе: «Me llamo Elena y vivo en Kyiv.»",
            ["en", "Elena", "llamo", "vivo", "y", "Me", "Kyiv"],
            ["Me", "llamo", "Elena", "y", "vivo", "en", "Kyiv"]),

        Wo("es-a1-wo-cafe-1", "A1", ExerciseDifficulty.Easy, "У кав'ярні",
            "Складіть ввічливе замовлення у кав'ярні:",
            "Почніть із дієслова «Quiero».",
            "«Quiero un café con leche, por favor» — класична фраза для замовлення кави з молоком.",
            ["leche", "café", "un", "con", "por favor", "Quiero"],
            ["Quiero", "un", "café", "con", "leche", "por favor"]),

        Wo("es-a2-wo-routine-1", "A2", ExerciseDifficulty.Medium, "Щоденна рутина",
            "Складіть речення про ранкову рутину:",
            "Підмет «Yo» → зворотний займенник «me» → дієслово → час.",
            "Правильний порядок: «Yo me levanto temprano todos los días».",
            ["temprano", "levanto", "todos", "me", "los días", "Yo"],
            ["Yo", "me", "levanto", "temprano", "todos", "los días"]),

        Wo("es-a2-wo-travel-1", "A2", ExerciseDifficulty.Medium, "Подорожі",
            "Складіть запитання на вокзалі:",
            "Питання починається з «¿A qué hora...».",
            "«¿A qué hora sale el tren a Valencia?» — О котрій годині відправляється поїзд до Валенсії?",
            ["el tren", "sale", "a Valencia?", "¿A qué", "hora"],
            ["¿A qué", "hora", "sale", "el tren", "a Valencia?"]),

        // --- Matching (A1 & A2) ---
        Match("es-a1-match-greetings", "A1", ExerciseDifficulty.Easy, "Базові фрази",
            "З'єднайте іспанські фрази з їхнім українським перекладом:",
            "Зверніть увагу на «gracias» (дякую) та «hasta luego» (до зустрічі).",
            "Це найважливіші щоденні формули ввічливості в іспанській мові.",
            [
                ("Buenos días", "Доброго ранку"),
                ("Muchas gracias", "Щиро дякую"),
                ("Por favor", "Будь ласка"),
                ("Hasta luego", "До зустрічі")
            ]),

        Match("es-a1-match-numbers", "A1", ExerciseDifficulty.Easy, "Числівники",
            "З'єднайте іспанські числівники з відповідними числами:",
            "«Quince» = 15, «veinte» = 20.",
            "Запам'ятайте базові десятки та числівники другого десятка.",
            [
                ("siete", "7"),
                ("doce", "12"),
                ("quince", "15"),
                ("veinte", "20")
            ]),

        Match("es-a2-match-verbs", "A2", ExerciseDifficulty.Medium, "Дієслова дії",
            "З'єднайте іспанські дієслова з перекладом:",
            "Зворотне закінчення «-se» вказує на дію, спрямовану на себе.",
            "Регулярне повторення базових дієслів прискорює побудову речень.",
            [
                ("desayunar", "снідати"),
                ("viajar", "подорожувати"),
                ("entender", "розуміти"),
                ("acostarse", "лягати спати")
            ]),

        // --- Translation (A1 & A2) ---
        Tr("es-a1-tr-hello-1", "A1", ExerciseDifficulty.Easy, AccentPolicy.Lenient, TranslationDirection.InstructionToTarget, "Привітання",
            "Перекладіть іспанською:",
            "Доброго ранку, як справи?",
            "Використовуйте «Buenos días» та «¿cómo estás?» або «¿qué tal?».",
            "Правильні варіанти: «Buenos días, ¿cómo estás?» або «Buenos días, ¿qué tal?».",
            ["Buenos días, ¿cómo estás?", "Buenos días, ¿qué tal?"]),

        Tr("es-a1-tr-coffee-1", "A1", ExerciseDifficulty.Easy, AccentPolicy.Lenient, TranslationDirection.InstructionToTarget, "У кав'ярні",
            "Перекладіть іспанською:",
            "Один чай, будь ласка.",
            "Чай — «té» (з наголосом, щоб відрізнити від займенника «te»).",
            "Правильно: «Un té, por favor.»",
            ["Un té, por favor", "Un té, por favor."]),

        Tr("es-a2-tr-spanish-1", "A2", ExerciseDifficulty.Medium, AccentPolicy.Lenient, TranslationDirection.InstructionToTarget, "Навчання",
            "Перекладіть іспанською:",
            "Я вивчаю іспанську щодня.",
            "Дієслово «estudiar» (вивчати), іспанська — «español» (не забудьте ñ!).",
            "«Estudio español todos los días» або «Yo estudio español cada día».",
            ["Estudio español todos los días", "Yo estudio español todos los días", "Estudio español cada día", "Yo estudio español cada día"]),

        Tr("es-a2-tr-to-uk-1", "A2", ExerciseDifficulty.Medium, AccentPolicy.Lenient, TranslationDirection.TargetToInstruction, "Читання",
            "Перекладіть українською:",
            "¿Dónde está la estación de tren?",
            "«Estación de tren» — залізничний вокзал.",
            "«Де знаходиться залізничний вокзал?» або «Де вокзал?».",
            ["Де знаходиться залізничний вокзал?", "Де залізничний вокзал?", "Де знаходиться вокзал?", "Де вокзал?"])
    ];

    private static SeedDef Mc(
        string key, string level, ExerciseDifficulty diff, string topic, string prompt,
        string hint, string explanation, string[] options, int correctIndex) =>
        new(
            key, level, ExerciseType.MultipleChoice, diff, AccentPolicy.Lenient, null,
            topic, prompt, hint, explanation,
            JsonSerializer.Serialize(new { options }, JsonOpts),
            JsonSerializer.Serialize(new { correctIndex, correctText = options[correctIndex] }, JsonOpts),
            options);

    private static SeedDef Fib(
        string key, string level, ExerciseDifficulty diff, AccentPolicy policy, string topic, string prompt,
        string sentence, string hint, string explanation, string[][] acceptedAnswers) =>
        new(
            key, level, ExerciseType.FillInBlank, diff, policy, null,
            topic, prompt, hint, explanation,
            JsonSerializer.Serialize(new { sentence, blankCount = acceptedAnswers.Length }, JsonOpts),
            JsonSerializer.Serialize(new { acceptedAnswers }, JsonOpts));

    private static SeedDef Tf(
        string key, string level, ExerciseDifficulty diff, string topic, string prompt,
        string statement, string hint, string explanation, bool correct) =>
        new(
            key, level, ExerciseType.TrueFalse, diff, AccentPolicy.Lenient, null,
            topic, prompt, hint, explanation,
            JsonSerializer.Serialize(new { statement }, JsonOpts),
            JsonSerializer.Serialize(new { correct }, JsonOpts));

    private static SeedDef Wo(
        string key, string level, ExerciseDifficulty diff, string topic, string prompt,
        string hint, string explanation, string[] shuffledTokens, string[] orderedTokens) =>
        new(
            key, level, ExerciseType.WordOrder, diff, AccentPolicy.Lenient, null,
            topic, prompt, hint, explanation,
            JsonSerializer.Serialize(new { tokens = shuffledTokens }, JsonOpts),
            JsonSerializer.Serialize(new { orderedTokens }, JsonOpts));

    private static SeedDef Match(
        string key, string level, ExerciseDifficulty diff, string topic, string prompt,
        string hint, string explanation, (string Left, string Right)[] pairs)
    {
        var leftItems = pairs.Select(p => p.Left).ToArray();
        // Deterministic non-trivial shuffle for right items
        var rightItems = pairs.Select(p => p.Right).Reverse().ToArray();
        var pairObjs = pairs.Select(p => new { left = p.Left, right = p.Right }).ToArray();
        return new(
            key, level, ExerciseType.Matching, diff, AccentPolicy.Lenient, null,
            topic, prompt, hint, explanation,
            JsonSerializer.Serialize(new { leftItems, rightItems }, JsonOpts),
            JsonSerializer.Serialize(new { pairs = pairObjs }, JsonOpts));
    }

    private static SeedDef Tr(
        string key, string level, ExerciseDifficulty diff, AccentPolicy policy, TranslationDirection dir,
        string topic, string prompt, string sourceText, string hint, string explanation, string[] acceptedAnswers) =>
        new(
            key, level, ExerciseType.Translation, diff, policy, dir,
            topic, prompt, hint, explanation,
            JsonSerializer.Serialize(new { sourceText, direction = dir.ToString() }, JsonOpts),
            JsonSerializer.Serialize(new { acceptedAnswers }, JsonOpts));
}
