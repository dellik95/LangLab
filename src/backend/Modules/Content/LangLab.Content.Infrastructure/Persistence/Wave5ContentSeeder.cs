using System.Text.Json;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Persistence;

/// <summary>
/// Idempotently seeds Wave 5 persistent Spanish grammar topics (#36),
/// achievement definitions & daily challenges (#33), and initial reward rules.
/// </summary>
public static class Wave5ContentSeeder
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public static async Task<int> SeedAsync(ContentDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var totalAdded = 0;
        totalAdded += await SeedGrammarTopicsAsync(dbContext, cancellationToken);
        totalAdded += await SeedAchievementsAsync(dbContext, cancellationToken);
        totalAdded += await SeedDailyChallengesAsync(dbContext, cancellationToken);
        totalAdded += await SeedRewardRuleVersionAsync(dbContext, cancellationToken);
        return totalAdded;
    }

    private static async Task<int> SeedGrammarTopicsAsync(ContentDbContext dbContext, CancellationToken cancellationToken)
    {
        var es = LanguageCode.FromTrusted(SpanishLanguageSeed.Code);
        var existingSlugs = await dbContext.GrammarTopics
            .AsNoTracking()
            .Where(t => t.TargetLanguage == es)
            .Select(t => t.Slug)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);

        var publishedExercises = await dbContext.Exercises
            .AsNoTracking()
            .Where(e => e.TargetLanguage == es && e.Status == PublicationStatus.Published)
            .Select(e => new { e.Id, e.LevelCode, e.Topic })
            .ToListAsync(cancellationToken);

        var seeds = new[]
        {
            new
            {
                Slug = "ser-vs-estar",
                TitleUk = "Ser vs Estar — два дієслова «бути»",
                TitleEn = "Ser vs Estar — Two Verbs for 'To Be'",
                Category = "verbs",
                Level = "A1",
                SummaryUk = "Коли вживати ser для постійних ознак, професії й часу, а коли estar для станів і розташування.",
                SummaryEn = "When to use ser for permanent traits, profession and time vs estar for states and locations.",
                ExplanationUk = "В іспанській мові дієслово «бути» має два варіанти. SER описує сутність, походження, професію, час і матеріал (DOCTOR). ESTAR описує місцезнаходження, емоції, тимчасовий стан і тривалу дію (PLACE).",
                ExplanationEn = "Spanish splits 'to be' into SER (identity, origin, profession, time — DOCTOR) and ESTAR (position, location, action, condition, emotion — PLACE).",
                Formula = "SER: soy, eres, es, somos, sois, son | ESTAR: estoy, estás, está, estamos, estáis, están",
                Rules = new object[]
                {
                    new { labelUk = "SER · Опис і професія", labelEn = "SER · Traits & profession", valueUk = "Постійні якості, національність, робота", valueEn = "Permanent qualities, nationality, occupation", example = "Soy ingeniero y soy de Ucrania." },
                    new { labelUk = "ESTAR · Локація", labelEn = "ESTAR · Location", valueUk = "Де знаходиться людина чи будівля (навіть постійно)", valueEn = "Where a person or building is located", example = "Madrid está en España." },
                    new { labelUk = "ESTAR · Емоції та стан", labelEn = "ESTAR · Emotions & state", valueUk = "Настрій, втома, здоров'я", valueEn = "Mood, fatigue, health", example = "Hoy estoy muy contento." }
                },
                Mistakes = new object[]
                {
                    new { wrong = "Estoy estudiante.", right = "Soy estudiante.", noteUk = "Професія та статус завжди із ser.", noteEn = "Occupations always use ser." },
                    new { wrong = "El museo es cerca de aquí.", right = "El museo está cerca de aquí.", noteUk = "Розташування завжди з estar.", noteEn = "Physical location always takes estar." }
                },
                Examples = new[]
                {
                    ("Ella es médica en Valencia.", "Вона лікарка у Валенсії.", "She is a doctor in Valencia.", "Професія → ser", "Profession → ser"),
                    ("El café está caliente.", "Кава гаряча.", "The coffee is hot.", "Поточний стан → estar", "Current condition → estar"),
                    ("¿Dónde está la estación?", "Де знаходиться вокзал?", "Where is the station?", "Місцезнаходження → estar", "Location → estar")
                }
            },
            new
            {
                Slug = "presente-regular",
                TitleUk = "Теперішній час: правильні дієслова (-ar, -er, -ir)",
                TitleEn = "Present Tense: Regular Verbs (-ar, -er, -ir)",
                Category = "tenses",
                Level = "A1",
                SummaryUk = "Закінчення теперішнього часу Presente de Indicativo для трьох груп відмінювання.",
                SummaryEn = "Present indicative endings for the three regular Spanish verb groups.",
                ExplanationUk = "Щоб провідміняти правильне дієслово в Presente, відкиньте закінчення -ar, -er або -ir і додайте особове закінчення. Особовий займенник (yo, tú...) часто опускається, бо закінчення вже вказує на особу.",
                ExplanationEn = "Drop the infinitive ending (-ar, -er, -ir) and attach the matching person ending. Subject pronouns are commonly omitted because endings uniquely identify the subject.",
                Formula = "-AR: -o, -as, -a, -amos, -áis, -an | -ER: -o, -es, -e, -emos, -éis, -en | -IR: -o, -es, -e, -imos, -ís, -en",
                Rules = new object[]
                {
                    new { labelUk = "Група -AR (hablar)", labelEn = "-AR group (hablar)", valueUk = "hablo, hablas, habla, hablamos, habláis, hablan", valueEn = "hablo, hablas, habla, hablamos, habláis, hablan", example = "Hablamos español todos los días." },
                    new { labelUk = "Група -ER (comer)", labelEn = "-ER group (comer)", valueUk = "como, comes, come, comemos, coméis, comen", valueEn = "como, comes, come, comemos, coméis, comen", example = "Ella come fruta por la mañana." },
                    new { labelUk = "Група -IR (vivir)", labelEn = "-IR group (vivir)", valueUk = "vivo, vives, vive, vivimos, vivís, viven", valueEn = "vivo, vives, vive, vivimos, vivís, viven", example = "Vivimos cerca del parque." }
                },
                Mistakes = new object[]
                {
                    new { wrong = "Nosotros vivemos en Kyiv.", right = "Nosotros vivimos en Kyiv.", noteUk = "Дієслова на -ir мають закінчення -imos.", noteEn = "-ir verbs take -imos in nosotros." }
                },
                Examples = new[]
                {
                    ("Trabajo desde casa los lunes.", "Я працюю з дому по понеділках.", "I work from home on Mondays.", "-ar: yo trabajo", "-ar: yo trabajo"),
                    ("¿A qué hora comes normalmente?", "О котрій годині ти зазвичай обідаєш?", "What time do you usually eat?", "-er: tú comes", "-er: tú comes")
                }
            },
            new
            {
                Slug = "articulos-genero",
                TitleUk = "Артиклі та рід іменників (el / la / un / una)",
                TitleEn = "Articles & Noun Gender (el / la / un / una)",
                Category = "articles",
                Level = "A1",
                SummaryUk = "Означені та неозначені артиклі, правила роду і винятки типу el agua, el problema.",
                SummaryEn = "Definite and indefinite articles, gender patterns, and key exceptions like el agua and el problema.",
                ExplanationUk = "Кожен іменник в іспанській має чоловічий або жіночий рід. Слова на -o зазвичай чоловічого роду (el libro), на -a — жіночого (la casa). Слова грецького походження на -ma (el problema, el tema) є чоловічого роду.",
                ExplanationEn = "Every Spanish noun is masculine or feminine. Words ending in -o are usually masculine and -a feminine, with notable exceptions such as -ma nouns of Greek origin (el problema).",
                Formula = "Означені: el, la, los, las | Неозначені: un, una, unos, unas | Злиття: a + el = al, de + el = del",
                Rules = new object[]
                {
                    new { labelUk = "Злиття прийменників", labelEn = "Contractions", valueUk = "a + el → al; de + el → del", valueEn = "a + el → al; de + el → del", example = "Voy al mercado cerca del parque." },
                    new { labelUk = "Слова на -ción / -sión / -dad", labelEn = "-ción / -sión / -dad nouns", valueUk = "Завжди жіночого роду", valueEn = "Always feminine", example = "la estación, la ciudad" }
                },
                Mistakes = new object[]
                {
                    new { wrong = "La problema es fácil.", right = "El problema es fácil.", noteUk = "Problema — чоловічого роду.", noteEn = "Problema is masculine." },
                    new { wrong = "Voy a el cine.", right = "Voy al cine.", noteUk = "a + el завжди зливається в al.", noteEn = "a + el always contracts to al." }
                },
                Examples = new[]
                {
                    ("El agua está muy fría.", "Вода дуже холодна.", "The water is very cold.", "Фонетичний виняток: el agua (ж.р.)", "Phonetic rule: el agua (fem.)"),
                    ("Necesito un café y una botella de agua.", "Мені потрібна кава і пляшка води.", "I need a coffee and a bottle of water.", "Неозначені артиклі", "Indefinite articles")
                }
            },
            new
            {
                Slug = "verbo-gustar",
                TitleUk = "Конструкція з дієсловом gustar",
                TitleEn = "The Verb Gustar (Expressing Likes)",
                Category = "pronouns",
                Level = "A1",
                SummaryUk = "Як будувати фрази me gusta / me gustan із непрямими займенниками.",
                SummaryEn = "How to form me gusta / me gustan with indirect object pronouns.",
                ExplanationUk = "Gustar буквально означає «подобатися комусь», тому підметом є річ, яка подобається. З одниною або інфінітивом вживаємо gusta, з множиною — gustan.",
                ExplanationEn = "Gustar works backwards from English 'like': the thing liked is the grammatical subject. Use gusta with singular nouns/infinitives and gustan with plural nouns.",
                Formula = "(A mí) me / (A ti) te / (A él/ella) le / (A nosotros) nos + gusta (одн./інф.) | gustan (мн.)",
                Rules = new object[]
                {
                    new { labelUk = "Однина або дія", labelEn = "Singular or verb", valueUk = "me gusta + іменник в одн. / інфінітив", valueEn = "me gusta + singular noun / infinitive", example = "Me gusta leer y me gusta el café." },
                    new { labelUk = "Множина", labelEn = "Plural", valueUk = "me gustan + іменник у мн.", valueEn = "me gustan + plural noun", example = "Nos gustan los viajes largos." }
                },
                Mistakes = new object[]
                {
                    new { wrong = "Me gusta los perros.", right = "Me gustan los perros.", noteUk = "Los perros — множина → gustan.", noteEn = "Los perros is plural → gustan." }
                },
                Examples = new[]
                {
                    ("¿Te gusta la música española?", "Тобі подобається іспанська музика?", "Do you like Spanish music?", "Однина → gusta", "Singular → gusta"),
                    ("A ellos les gustan las tapas.", "Їм подобаються тапас.", "They like tapas.", "Множина → gustan", "Plural → gustan")
                }
            },
            new
            {
                Slug = "preterito-indefinido",
                TitleUk = "Минулий завершений час (Pretérito Indefinido)",
                TitleEn = "Simple Past Tense (Pretérito Indefinido)",
                Category = "tenses",
                Level = "A2",
                SummaryUk = "Завершені дії в минулому з чіткими маркерами часу (ayer, la semana pasada, en 2024).",
                SummaryEn = "Completed past actions with clear time markers (ayer, last week, in 2024).",
                ExplanationUk = "Pretérito Indefinido описує конкретну завершену подію в минулому. Важливо знати правильні закінчення та найуживаніші неправильні основи (fui, tuve, hice, estuve, dije).",
                ExplanationEn = "Use Pretérito Indefinido for completed events anchored in a finished timeframe. Watch key irregular stems like fui, tuve, hice, and estuve.",
                Formula = "-AR: -é, -aste, -ó, -amos, -asteis, -aron | -ER/-IR: -í, -iste, -ió, -imos, -isteis, -ieron",
                Rules = new object[]
                {
                    new { labelUk = "Маркери часу", labelEn = "Time markers", valueUk = "ayer, anoche, el año pasado, hace dos días", valueEn = "ayer, anoche, el año pasado, hace dos días", example = "Ayer hablé con mi amiga." },
                    new { labelUk = "Ir / Ser у минулому", labelEn = "Ir / Ser in past", valueUk = "fui, fuiste, fue, fuimos, fuisteis, fueron", valueEn = "fui, fuiste, fue, fuimos, fuisteis, fueron", example = "El verano pasado fuimos a Barcelona." }
                },
                Mistakes = new object[]
                {
                    new { wrong = "Ayer yo hablo con Marta.", right = "Ayer yo hablé con Marta.", noteUk = "Наголос у hablé критично змінює час!", noteEn = "The accent on hablé distinguishes past from present!" }
                },
                Examples = new[]
                {
                    ("Anoche cenamos en un restaurante local.", "Учора ввечері ми вечеряли в місцевому ресторані.", "Last night we had dinner at a local restaurant.", "Завершена подія", "Completed event"),
                    ("¿Qué hiciste el fin de semana?", "Що ти робив на вихідних?", "What did you do over the weekend?", "Неправильне дієслово hacer", "Irregular verb hacer")
                }
            },
            new
            {
                Slug = "por-vs-para",
                TitleUk = "Прийменники por та para",
                TitleEn = "Prepositions Por vs Para",
                Category = "prepositions",
                Level = "A2",
                SummaryUk = "Чітка різниця між причиною/маршрутом/обміном (por) та метою/отримувачем/дедлайном (para).",
                SummaryEn = "Clear distinction between cause/route/exchange (por) and goal/recipient/deadline (para).",
                ExplanationUk = "PARA завжди дивиться вперед: мета (para aprender), адресат (para ti), дедлайн (para mañana). POR пояснює причину, спосіб зв'язку, тривалість або обмін (gracias por, por teléfono, por 10 euros).",
                ExplanationEn = "PARA points forward to destination, purpose, recipient, or deadline. POR explains cause, medium, duration, or exchange.",
                Formula = "PARA → мета, адресат, дедлайн | POR → причина, обмін, маршрут, тривалість",
                Rules = new object[]
                {
                    new { labelUk = "PARA · Мета та адресат", labelEn = "PARA · Goal & recipient", valueUk = "para + інфінітив / особа / дедлайн", valueEn = "para + infinitive / person / deadline", example = "Estudio español para viajar." },
                    new { labelUk = "POR · Причина й подяка", labelEn = "POR · Cause & thanks", valueUk = "gracias por, por la lluvia, por correo", valueEn = "gracias por, por la lluvia, por correo", example = "Gracias por tu ayuda." }
                },
                Mistakes = new object[]
                {
                    new { wrong = "Gracias para tu ayuda.", right = "Gracias por tu ayuda.", noteUk = "Після gracias завжди вживається por.", noteEn = "Gracias is always followed by por." }
                },
                Examples = new[]
                {
                    ("Este informe es para el viernes.", "Цей звіт на п'ятницю.", "This report is for Friday.", "Дедлайн → para", "Deadline → para"),
                    ("Caminamos por el centro histórico.", "Ми гуляли історичним центром.", "We walked through the historic center.", "Маршрут → por", "Route → por")
                }
            },
            new
            {
                Slug = "subjuntivo-presente",
                TitleUk = "Умовний спосіб: Presente de Subjuntivo (основи)",
                TitleEn = "Present Subjunctive Basics (WEIRDO)",
                Category = "tenses",
                Level = "B1",
                SummaryUk = "Коли висловлюємо бажання, сумнів, емоцію або пораду в підрядних реченнях із que.",
                SummaryEn = "Expressing wishes, doubts, emotions, and recommendations in subordinate clauses with que.",
                ExplanationUk = "Subjuntivo використовується, коли в головній частині є суб'єктивне ставлення (espero que, quiero que, es importante que, no creo que). Утворюється від форми yo в Presente зі зміною голосної: -ar → -e, -er/-ir → -a.",
                ExplanationEn = "Trigger the subjunctive after expressions of wishes, emotions, recommendations, and doubt (WEIRDO). Take the present yo stem and swap theme vowels (-ar → -e, -er/-ir → -a).",
                Formula = "Espero que + Subjuntivo | hablar → hable | comer → coma | tener → tenga",
                Rules = new object[]
                {
                    new { labelUk = "Бажання й надія", labelEn = "Wishes & hopes", valueUk = "quiero que, espero que, ojalá", valueEn = "quiero que, espero que, ojalá", example = "Espero que tengas un buen día." },
                    new { labelUk = "Поради й оцінка", labelEn = "Recommendations", valueUk = "es importante que, te recomiendo que", valueEn = "es importante que, te recomiendo que", example = "Es importante que practiques cada día." }
                },
                Mistakes = new object[]
                {
                    new { wrong = "Espero que vienes mañana.", right = "Espero que vengas mañana.", noteUk = "Після espero que потрібен Subjuntivo (vengas).", noteEn = "Espero que requires subjunctive (vengas)." }
                },
                Examples = new[]
                {
                    ("Te recomiendo que escuches pódcasts en español.", "Раджу тобі слухати подкасти іспанською.", "I recommend that you listen to Spanish podcasts.", "Порада → Subjuntivo", "Recommendation → Subjunctive"),
                    ("Ojalá haga buen tiempo el domingo.", "Хоч би в неділю була гарна погода.", "Hopefully the weather is nice on Sunday.", "Ojalá + Subjuntivo", "Ojalá + Subjunctive")
                }
            }
        };

        var added = 0;
        for (var i = 0; i < seeds.Length; i++)
        {
            var s = seeds[i];
            if (existingSlugs.Contains(s.Slug))
            {
                continue;
            }

            var topic = GrammarTopic.Create(
                es,
                s.Slug,
                s.TitleUk,
                s.TitleEn,
                s.Category,
                s.Level,
                s.SummaryUk,
                s.SummaryEn,
                s.ExplanationUk,
                s.ExplanationEn,
                s.Formula,
                JsonSerializer.Serialize(s.Rules, JsonOpts),
                JsonSerializer.Serialize(s.Mistakes, JsonOpts),
                position: i + 1,
                PublicationStatus.Published);

            for (var eIdx = 0; eIdx < s.Examples.Length; eIdx++)
            {
                var ex = s.Examples[eIdx];
                topic.AddExample(ex.Item1, ex.Item2, ex.Item3, ex.Item4, ex.Item5, eIdx + 1);
            }

            dbContext.GrammarTopics.Add(topic);

            var matchingExercises = publishedExercises
                .Where(e => e.LevelCode == s.Level)
                .Take(4)
                .ToArray();
            for (var exIdx = 0; exIdx < matchingExercises.Length; exIdx++)
            {
                dbContext.GrammarExerciseLinks.Add(
                    GrammarExerciseLink.Create(topic.Id, matchingExercises[exIdx].Id, exIdx + 1));
            }

            added++;
        }

        if (added > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return added;
    }

    private static async Task<int> SeedAchievementsAsync(ContentDbContext dbContext, CancellationToken cancellationToken)
    {
        var existingCodes = await dbContext.AchievementDefinitions
            .AsNoTracking()
            .Select(a => a.Code)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);

        var seeds = new[]
        {
            AchievementDefinition.Create("first_lesson", "progress", "📖", "Перший крок", "First Step", "Завершіть свій перший урок на платформі.", "Complete your very first lesson.", "lessons_completed", 1, 25, 1),
            AchievementDefinition.Create("five_lessons", "progress", "🎓", "Наполегливий учень", "Dedicated Learner", "Завершіть 5 уроків у курсах.", "Complete 5 lessons across courses.", "lessons_completed", 5, 50, 2),
            AchievementDefinition.Create("streak_3", "consistency", "🔥", "Ритм 3 дні", "3-Day Rhythm", "Навчайтеся 3 дні поспіль без перерви.", "Study 3 days in a row.", "streak_days", 3, 30, 3),
            AchievementDefinition.Create("streak_7", "consistency", "⚡", "Тижнева серія", "7-Day Streak", "Утримуйте серію навчання 7 днів поспіль.", "Keep your study streak alive for 7 days.", "streak_days", 7, 75, 4),
            AchievementDefinition.Create("xp_100", "mastery", "⭐", "Сотня досвіду", "100 XP Club", "Наберіть 100 балів досвіду (XP).", "Earn 100 experience points (XP).", "total_xp", 100, 30, 5),
            AchievementDefinition.Create("xp_500", "mastery", "🏅", "Майстер досвіду", "XP Master", "Наберіть 500 балів досвіду (XP).", "Earn 500 experience points (XP).", "total_xp", 500, 100, 6),
            AchievementDefinition.Create("vocab_10", "vocabulary", "📚", "Власний словник", "Personal Lexicon", "Збережіть 10 слів у власний словник.", "Save 10 words to your personal dictionary.", "words_saved", 10, 35, 7),
            AchievementDefinition.Create("perfect_practice", "practice", "💎", "Бездоганна практика", "Flawless Practice", "Пройдіть практичну сесію зі 100% точністю.", "Finish a practice session with 100% accuracy.", "perfect_sessions", 1, 40, 8)
        };

        var added = 0;
        foreach (var item in seeds)
        {
            if (existingCodes.Contains(item.Code)) continue;
            dbContext.AchievementDefinitions.Add(item);
            added++;
        }

        if (added > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return added;
    }

    private static async Task<int> SeedDailyChallengesAsync(ContentDbContext dbContext, CancellationToken cancellationToken)
    {
        var existingCodes = await dbContext.DailyChallenges
            .AsNoTracking()
            .Select(c => c.Code)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);

        var seeds = new[]
        {
            DailyChallenge.Create("daily_xp_30", "Здобудьте 30 XP сьогодні", "Earn 30 XP Today", "Пройдіть урок, вправи або повторення слів.", "Complete a lesson, practice session, or SRS review.", "daily_xp", 30, 15, 1),
            DailyChallenge.Create("daily_practice_1", "1 сесія практики", "1 Practice Session", "Завершіть хоча б одну практичну сесію.", "Finish at least one practice session today.", "daily_practice", 1, 15, 2),
            DailyChallenge.Create("daily_srs_5", "Повторіть 5 слів", "Review 5 Words", "Опрацюйте 5 карток у модулі Словник (SRS).", "Review 5 flashcards in your SRS vocabulary queue.", "daily_srs", 5, 10, 3)
        };

        var added = 0;
        foreach (var item in seeds)
        {
            if (existingCodes.Contains(item.Code)) continue;
            dbContext.DailyChallenges.Add(item);
            added++;
        }

        if (added > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return added;
    }

    private static async Task<int> SeedRewardRuleVersionAsync(ContentDbContext dbContext, CancellationToken cancellationToken)
    {
        if (await dbContext.RewardRuleVersions.AsNoTracking().AnyAsync(cancellationToken))
        {
            return 0;
        }

        dbContext.RewardRuleVersions.Add(RewardRuleVersion.Create(
            version: XpRulesV1.RuleVersion,
            lessonXp: XpRulesV1.LessonCompletedXp,
            practiceXp: XpRulesV1.PracticeCompletedXp,
            srsXp: XpRulesV1.SrsSessionCompletedXp,
            dailyGoalBonusXp: XpRulesV1.DailyGoalMetXp,
            notes: "Initial M3 default XP reward rules.",
            DateTimeOffset.UtcNow));

        await dbContext.SaveChangesAsync(cancellationToken);
        return 1;
    }
}
