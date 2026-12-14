namespace LangLab.BuildingBlocks.Domain.Learning;

/// <summary>
/// Single source of truth mapping <see cref="LearningGoal"/> and <see cref="LearningInterest"/>
/// enums to localized labels, pedagogical themes, and keyword vocabularies across all modules
/// (Placement, Study Planner, AI Agents, Roleplay, and Catalog recommendations).
/// </summary>
public static class LearningGoalCatalog
{
    private static readonly IReadOnlyDictionary<LearningGoal, LearningGoalDescriptor> Descriptors =
        new Dictionary<LearningGoal, LearningGoalDescriptor>
        {
            [LearningGoal.Travel] = new(
                Goal: LearningGoal.Travel,
                Code: "travel",
                LocalizedLabels: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = "Подорожі",
                    ["en"] = "Travel"
                },
                LocalizedTopics: new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = ["готелі й бронювання", "ресторани та гастрономія", "орієнтування в місті й транспорт", "аеропорт і подорожі"],
                    ["en"] = ["hotels and bookings", "restaurants and local cuisine", "city directions and transport", "airports and travel logistics"]
                },
                LocalizedKeywords: new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = ["подорож", "готел", "міст", "аеропорт", "ресторан", "кав", "транспорт", "напрям", "їжа", "тапас", "гастроном", "погод", "бронюв"],
                    ["en"] = ["travel", "hotel", "city", "airport", "restaurant", "cafe", "transport", "directions", "food", "tapas", "weather", "booking"]
                },
                RelatedInterests: [LearningInterest.Travel, LearningInterest.Food],
                RecommendedRoleplayScenarioId: "hotel-checkin"),

            [LearningGoal.Work] = new(
                Goal: LearningGoal.Work,
                Code: "work",
                LocalizedLabels: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = "Робота та кар’єра",
                    ["en"] = "Work & career"
                },
                LocalizedTopics: new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = ["професії та резюме", "ділове листування", "наради й презентації", "співбесіди та графік роботи"],
                    ["en"] = ["professions and CV", "business emails", "meetings and presentations", "job interviews and schedules"]
                },
                LocalizedKeywords: new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = ["робот", "профес", "кар’єр", "кар'єр", "офіс", "співбес", "переговор", "лист", "ділов", "бізнес", "розклад", "план"],
                    ["en"] = ["work", "profession", "career", "office", "interview", "meeting", "email", "business", "schedule", "project"]
                },
                RelatedInterests: [LearningInterest.Business, LearningInterest.Tech],
                RecommendedRoleplayScenarioId: "job-interview-madrid"),

            [LearningGoal.Study] = new(
                Goal: LearningGoal.Study,
                Code: "study",
                LocalizedLabels: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = "Навчання",
                    ["en"] = "Study"
                },
                LocalizedTopics: new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = ["системна граматика та дієвідмінювання", "академічне читання й письмо", "університет і курси", "аргументація й екзамени"],
                    ["en"] = ["structured grammar and conjugation", "academic reading and writing", "university and courses", "argumentation and exams"]
                },
                LocalizedKeywords: new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = ["навчан", "універс", "дієслов", "граматик", "займенник", "артикл", "наголос", "читан", "алфавіт", "умовн", "subjuntivo"],
                    ["en"] = ["study", "university", "verb", "grammar", "pronoun", "article", "stress", "reading", "alphabet", "conditional", "subjunctive"]
                },
                RelatedInterests: [LearningInterest.Tech],
                RecommendedRoleplayScenarioId: "cafe-smalltalk"),

            [LearningGoal.Relocation] = new(
                Goal: LearningGoal.Relocation,
                Code: "relocation",
                LocalizedLabels: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = "Переїзд",
                    ["en"] = "Relocation"
                },
                LocalizedTopics: new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = ["оренда житла та побут", "візит до лікаря й аптека", "документи, банки й сервіси", "щоденні покупки та ціни"],
                    ["en"] = ["renting an apartment and daily life", "doctor visits and pharmacy", "paperwork, banking, and services", "shopping and prices"]
                },
                LocalizedKeywords: new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = ["дім", "квартир", "кімнат", "житл", "оренд", "лікар", "здоров", "аптек", "шопінг", "магазин", "банк", "переїзд", "документ", "ціни", "побут"],
                    ["en"] = ["home", "apartment", "housing", "rent", "doctor", "health", "pharmacy", "shopping", "store", "bank", "relocation", "documents", "prices"]
                },
                RelatedInterests: [LearningInterest.DailyLife],
                RecommendedRoleplayScenarioId: "apartment-rental-valencia"),

            [LearningGoal.Culture] = new(
                Goal: LearningGoal.Culture,
                Code: "culture",
                LocalizedLabels: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = "Культура та спілкування",
                    ["en"] = "Culture & conversation"
                },
                LocalizedTopics: new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = ["живі діалоги й знайомство", "іспанське кіно, музика й мистецтво", "традиції, свята та гастрономія", "друзі, родина й хобі"],
                    ["en"] = ["everyday conversation and introductions", "Spanish cinema, music, and art", "traditions, festivals, and gastronomy", "friends, family, and hobbies"]
                },
                LocalizedKeywords: new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["uk"] = ["культур", "мистецтв", "кіно", "гастроном", "традиц", "свята", "музик", "спілкуван", "знайомств", "друз", "родин", "хобі", "вітан"],
                    ["en"] = ["culture", "art", "cinema", "gastronomy", "tradition", "festival", "music", "conversation", "introductions", "friends", "family", "hobby"]
                },
                RelatedInterests: [LearningInterest.Cinema, LearningInterest.Food, LearningInterest.DailyLife],
                RecommendedRoleplayScenarioId: "cafe-smalltalk")
        };

    private static readonly IReadOnlyDictionary<string, LearningGoal> GoalsByCode =
        Descriptors.Values.ToDictionary(d => d.Code, d => d.Goal, StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyDictionary<string, LearningInterest> InterestsByCode =
        new Dictionary<string, LearningInterest>(StringComparer.OrdinalIgnoreCase)
        {
            ["food"] = LearningInterest.Food,
            ["cinema"] = LearningInterest.Cinema,
            ["tech"] = LearningInterest.Tech,
            ["travel"] = LearningInterest.Travel,
            ["daily-life"] = LearningInterest.DailyLife,
            ["business"] = LearningInterest.Business
        };

    public static IReadOnlyList<LearningGoalDescriptor> All { get; } = [.. Descriptors.Values];

    public static LearningGoalDescriptor Get(LearningGoal goal) => Descriptors[goal];

    public static bool TryParseGoal(string? code, out LearningGoal goal)
    {
        if (!string.IsNullOrWhiteSpace(code) && GoalsByCode.TryGetValue(code.Trim(), out goal))
        {
            return true;
        }

        goal = default;
        return false;
    }

    public static bool TryParseInterest(string? code, out LearningInterest interest)
    {
        if (!string.IsNullOrWhiteSpace(code) && InterestsByCode.TryGetValue(code.Trim(), out interest))
        {
            return true;
        }

        interest = default;
        return false;
    }

    public static IReadOnlyList<LearningGoal> ParseGoals(IEnumerable<string>? codes)
    {
        if (codes is null) return [];
        var resolved = new List<LearningGoal>();
        foreach (var code in codes)
        {
            if (TryParseGoal(code, out var goal) && !resolved.Contains(goal))
            {
                resolved.Add(goal);
            }
        }

        return resolved;
    }

    public static IReadOnlyList<LearningInterest> ParseInterests(IEnumerable<string>? codes)
    {
        if (codes is null) return [];
        var resolved = new List<LearningInterest>();
        foreach (var code in codes)
        {
            if (TryParseInterest(code, out var interest) && !resolved.Contains(interest))
            {
                resolved.Add(interest);
            }
        }

        return resolved;
    }

    /// <summary>
    /// Resolves strongly typed goals from explicit user goals and enriches with related goals inferred from interests.
    /// </summary>
    public static IReadOnlyList<LearningGoal> ResolveEffectiveGoals(
        IEnumerable<string>? goalCodes,
        IEnumerable<string>? interestCodes = null)
    {
        var goals = new List<LearningGoal>(ParseGoals(goalCodes));
        var interests = ParseInterests(interestCodes);
        if (interests.Count == 0)
        {
            return goals;
        }

        foreach (var descriptor in Descriptors.Values)
        {
            if (!goals.Contains(descriptor.Goal) &&
                descriptor.RelatedInterests.Any(i => interests.Contains(i)))
            {
                goals.Add(descriptor.Goal);
            }
        }

        return goals;
    }

    public static int ScoreRelevance(
        string? text,
        IEnumerable<LearningGoal> goals,
        string? locale = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        var score = 0;
        foreach (var goal in goals)
        {
            if (Descriptors.TryGetValue(goal, out var descriptor))
            {
                score += descriptor.ScoreTextMatch(text, locale);
            }
        }

        return score;
    }

    public static string FormatGoalsSummary(IEnumerable<LearningGoal> goals, string? locale)
    {
        var labels = goals
            .Distinct()
            .Where(Descriptors.ContainsKey)
            .Select(g => Descriptors[g].GetLabel(locale))
            .ToArray();
        return string.Join(", ", labels);
    }

    public static string FormatTopicsSummary(IEnumerable<LearningGoal> goals, string? locale)
    {
        var topics = goals
            .Distinct()
            .Where(Descriptors.ContainsKey)
            .SelectMany(g => Descriptors[g].GetTopics(locale))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .ToArray();
        return string.Join("; ", topics);
    }
}
