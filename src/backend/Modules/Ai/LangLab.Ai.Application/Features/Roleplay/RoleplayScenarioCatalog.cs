using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Domain.Learning;

namespace LangLab.Ai.Application.Features.Roleplay;

public sealed record RoleplayMissionDefinition(
    string Id,
    string LabelUk,
    string LabelEn);

public sealed record RoleplayScenarioDefinition(
    string Id,
    int Version,
    string TargetLanguage,
    string LevelCode,
    string TitleUk,
    string TitleEn,
    string DescriptionUk,
    string DescriptionEn,
    string StudentRoleUk,
    string StudentRoleEn,
    string AgentRoleUk,
    string AgentRoleEn,
    string GoalUk,
    string GoalEn,
    string OpeningLine,
    IReadOnlyList<RoleplayMissionDefinition> Missions,
    IReadOnlyList<LearningGoal>? LearningGoals = null);

/// <summary>
/// Versioned catalog of Spanish roleplay scenarios with 3 live communicative missions each (#88 [AI1]).
/// </summary>
public static class RoleplayScenarioCatalog
{
    public static readonly IReadOnlyList<RoleplayScenarioDefinition> All =
    [
        new(
            Id: "restaurant-madrid",
            Version: 1,
            TargetLanguage: "es",
            LevelCode: "A1",
            TitleUk: "У ресторані в Мадриді",
            TitleEn: "At a Restaurant in Madrid",
            DescriptionUk: "Замовте улюблену страву, уточніть інгредієнти або напій і ввічливо попросіть рахунок.",
            DescriptionEn: "Order a dish, clarify an ingredient or drink, and politely ask for the bill.",
            StudentRoleUk: "Гість ресторану",
            StudentRoleEn: "Restaurant guest",
            AgentRoleUk: "Офіціант (Карлос)",
            AgentRoleEn: "Waiter (Carlos)",
            GoalUk: "Успішно замовити обід і попросити рахунок іспанською.",
            GoalEn: "Successfully order lunch and ask for the bill in Spanish.",
            OpeningLine: "¡Buenas tardes! Bienvenido a La Tasca de Madrid. Aquí tiene la carta. ¿Qué desea tomar para empezar?",
            Missions:
            [
                new("greet", "Привітатися та обрати напій", "Greet the waiter and choose a drink"),
                new("order", "Замовити основну страву з уточненням", "Order a main dish with a detail or question"),
                new("bill", "Ввічливо попросити рахунок (la cuenta)", "Politely ask for the bill (la cuenta)")
            ],
            LearningGoals: [LearningGoal.Travel, LearningGoal.Culture]),
        new(
            Id: "hotel-checkin",
            Version: 1,
            TargetLanguage: "es",
            LevelCode: "A2",
            TitleUk: "Заселення в готель у Барселоні",
            TitleEn: "Hotel Check-in in Barcelona",
            DescriptionUk: "Підтвердіть бронювання, уточніть час сніданку та попросіть пароль від Wi-Fi.",
            DescriptionEn: "Confirm your reservation, check breakfast hours, and ask for the Wi-Fi password.",
            StudentRoleUk: "Мандрівник з бронюванням",
            StudentRoleEn: "Traveler with a reservation",
            AgentRoleUk: "Адміністратор рецепції (Лаура)",
            AgentRoleEn: "Hotel receptionist (Laura)",
            GoalUk: "Отримати ключ від номера та дізнатися деталі проживання.",
            GoalEn: "Get your room key and confirm stay details.",
            OpeningLine: "¡Hola, buenas tardes! Bienvenido al Hotel Sol Barcelona. ¿Tiene una reserva con nosotros?",
            Missions:
            [
                new("confirm", "Повідомити про бронювання та своє ім’я", "Confirm your reservation and name"),
                new("breakfast", "Запитати про сніданок або зручності", "Ask about breakfast hours or amenities"),
                new("wifi", "Уточнити Wi-Fi або час виселення", "Ask about Wi-Fi or check-out time")
            ],
            LearningGoals: [LearningGoal.Travel]),
        new(
            Id: "cafe-smalltalk",
            Version: 1,
            TargetLanguage: "es",
            LevelCode: "A1",
            TitleUk: "Знайомство в кав’ярні",
            TitleEn: "Small Talk at a Cafe",
            DescriptionUk: "Познайомтеся з новим співрозмовником, розкажіть про себе та свої плани на вихідні.",
            DescriptionEn: "Introduce yourself to a new friend and talk about your hobbies and weekend plans.",
            StudentRoleUk: "Відвідувач кав’ярні",
            StudentRoleEn: "Cafe visitor",
            AgentRoleUk: "Місцева мешканка (Софія)",
            AgentRoleEn: "Local resident (Sofía)",
            GoalUk: "Підтримати дружню бесіду на 3–4 репліки.",
            GoalEn: "Keep a friendly conversation going across 3–4 turns.",
            OpeningLine: "¡Hola! Qué café tan bueno hacen aquí, ¿verdad? Me llamo Sofía. ¿De dónde eres?",
            Missions:
            [
                new("intro", "Представитися та сказати, звідки ви", "Introduce yourself and say where you are from"),
                new("hobby", "Поділитися хобі або улюбленою справою", "Share a hobby or favorite activity"),
                new("question", "Поставити зустрічне запитання Софії", "Ask Sofía a follow-up question")
            ],
            LearningGoals: [LearningGoal.Culture, LearningGoal.Study]),
        new(
            Id: "doctor-visit",
            Version: 1,
            TargetLanguage: "es",
            LevelCode: "B1",
            TitleUk: "Візит до лікаря",
            TitleEn: "Doctor Appointment",
            DescriptionUk: "Опишіть симптоми, дайте відповіді на запитання лікаря та уточніть прийом ліків.",
            DescriptionEn: "Describe your symptoms, answer the doctor's questions, and clarify medication instructions.",
            StudentRoleUk: "Пацієнт",
            StudentRoleEn: "Patient",
            AgentRoleUk: "Лікар (Д-р Мендес)",
            AgentRoleEn: "Doctor (Dr. Méndez)",
            GoalUk: "Чітко пояснити самопочуття й зрозуміти рекомендації лікаря.",
            GoalEn: "Clearly explain your symptoms and confirm treatment advice.",
            OpeningLine: "Buenos días, pase por favor. Soy el doctor Méndez. Cuénteme, ¿qué síntomas tiene y desde cuándo?",
            Missions:
            [
                new("symptoms", "Описати симптоми та їх тривалість", "Describe your symptoms and how long they lasted"),
                new("allergies", "Відповісти щодо алергій чи температури", "Answer about allergies or fever"),
                new("prescription", "Уточнити дозування або рекомендації", "Clarify medication dosage or recovery advice")
            ],
            LearningGoals: [LearningGoal.Relocation, LearningGoal.Travel]),
        new(
            Id: "job-interview-madrid",
            Version: 1,
            TargetLanguage: "es",
            LevelCode: "B1",
            TitleUk: "Співбесіда в міжнародній компанії",
            TitleEn: "Job Interview at an International Company",
            DescriptionUk: "Розкажіть про свій досвід, сильні сторони та запитайте про команду й формат роботи.",
            DescriptionEn: "Present your experience, highlight key strengths, and ask about the team and work format.",
            StudentRoleUk: "Кандидат на позицію",
            StudentRoleEn: "Job candidate",
            AgentRoleUk: "HR-менеджерка (Елена)",
            AgentRoleEn: "HR manager (Elena)",
            GoalUk: "Упевнено презентувати свій досвід і поставити професійне запитання.",
            GoalEn: "Confidently present your background and ask a thoughtful role question.",
            OpeningLine: "¡Buenos días! Gracias por conectarte. Soy Elena, responsable de talento. Para empezar, cuéntame un poco sobre tu experiencia profesional.",
            Missions:
            [
                new("experience", "Коротко описати свій досвід або проєкт", "Briefly describe your background or a project"),
                new("strengths", "Назвати 1–2 сильні сторони для ролі", "Highlight 1–2 strengths relevant to the role"),
                new("role-question", "Поставити запитання про команду чи процеси", "Ask a question about the team or workflow")
            ],
            LearningGoals: [LearningGoal.Work, LearningGoal.Study]),
        new(
            Id: "apartment-rental-valencia",
            Version: 1,
            TargetLanguage: "es",
            LevelCode: "A2",
            TitleUk: "Оренда квартири у Валенсії",
            TitleEn: "Renting an Apartment in Valencia",
            DescriptionUk: "Уточніть умови оренди, комунальні платежі, депозит і домовтеся про перегляд житла.",
            DescriptionEn: "Clarify rent terms, utility bills, deposit, and schedule an apartment viewing.",
            StudentRoleUk: "Орендар",
            StudentRoleEn: "Prospective tenant",
            AgentRoleUk: "Рієлтор (Хав’єр)",
            AgentRoleEn: "Real estate agent (Javier)",
            GoalUk: "З’ясувати умови договору й призначити дату перегляду квартири.",
            GoalEn: "Clarify contract details and book a viewing time.",
            OpeningLine: "¡Hola! Soy Javier de Inmobiliaria Turia. He visto tu mensaje sobre el piso de dos habitaciones en Ruzafa. ¿Qué te gustaría saber?",
            Missions:
            [
                new("price-bills", "Запитати про комунальні платежі та депозит", "Ask about utility bills and deposit"),
                new("contract", "Уточнити термін договору та умови", "Clarify contract duration and terms"),
                new("viewing", "Домовитися про день і час перегляду", "Agree on a day and time for a viewing")
            ],
            LearningGoals: [LearningGoal.Relocation])
    ];

    public static RoleplayScenarioDefinition? FindById(string? scenarioId) =>
        string.IsNullOrWhiteSpace(scenarioId)
            ? null
            : All.FirstOrDefault(s => string.Equals(s.Id, scenarioId.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<RoleplayScenarioDto> ListLocalized(string targetLanguage, string instructionLocale)
    {
        var lang = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant();
        var isEn = string.Equals(instructionLocale?.Trim(), "en", StringComparison.OrdinalIgnoreCase);

        return All
            .Where(s => string.Equals(s.TargetLanguage, lang, StringComparison.OrdinalIgnoreCase))
            .Select(s => ToDto(s, isEn, new HashSet<string>()))
            .ToArray();
    }

    public static RoleplayScenarioDto ToDto(
        RoleplayScenarioDefinition def,
        bool isEn,
        IReadOnlySet<string> completedMissionIds) =>
        new(
            Id: def.Id,
            Version: def.Version,
            TargetLanguage: def.TargetLanguage,
            LevelCode: def.LevelCode,
            Title: isEn ? def.TitleEn : def.TitleUk,
            Description: isEn ? def.DescriptionEn : def.DescriptionUk,
            StudentRole: isEn ? def.StudentRoleEn : def.StudentRoleUk,
            AgentRole: isEn ? def.AgentRoleEn : def.AgentRoleUk,
            Goal: isEn ? def.GoalEn : def.GoalUk,
            OpeningLine: def.OpeningLine,
            Missions: def.Missions
                .Select(m => new RoleplayMissionDto(
                    m.Id,
                    isEn ? m.LabelEn : m.LabelUk,
                    completedMissionIds.Contains(m.Id)))
                .ToArray());
}
