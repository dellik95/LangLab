using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Learning;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Placement;

internal static class PlacementAssessment
{
    internal const int AdaptiveTotalQuestions = 18;
    internal const int ObjectivePhaseQuestions = 16;

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    internal static readonly string[] OrderedBands = ["A1", "A2", "B1", "B2", "C1"];

    internal sealed record QuestionDef(
        string Id,
        string LevelBand,
        string Skill,
        string PromptUk,
        string PromptEn,
        string? Context,
        IReadOnlyList<string> Options,
        int CorrectIndex,
        string Kind = "choice",
        string? Expected = null,
        IReadOnlyList<LearningGoal>? Goals = null);

    // 38 Objective Adaptive Questions across A1 (8), A2 (8), B1 (8), B2 (7), C1 (7)
    // Skills covered: vocabulary, grammar, tenses, reading, dialogue, gap
    internal static readonly IReadOnlyList<QuestionDef> ObjectiveAdaptiveBank =
    [
        // ==================== A1 (8 questions) ====================
        new("es-a1-voc-1", "A1", "vocabulary",
            "Виберіть картку з привітанням.",
            "Pick the greeting card.",
            null, ["Agua", "Hola", "Pan", "Calle"], 1, "cards", Goals: [LearningGoal.Travel, LearningGoal.Culture]),
        new("es-a1-voc-2", "A1", "vocabulary",
            "Яку фразу використати, щоб ввічливо подякувати?",
            "Which phrase do you use to politely say thank you?",
            null, ["Muchas gracias", "Hasta mañana", "Lo siento", "Con permiso"], 0, "cards", Goals: [LearningGoal.Travel, LearningGoal.Culture]),
        new("es-a1-grm-1", "A1", "grammar",
            "Оберіть правильну форму дієслова ser:",
            "Choose the correct form of ser:",
            "Hola, me llamo Olena y ___ de Ucrania.", ["estoy", "soy", "eres", "son"], 1, "choice", Goals: [LearningGoal.Study, LearningGoal.Relocation]),
        new("es-a1-grm-2", "A1", "grammar",
            "Оберіть правильний артикль:",
            "Choose the correct article:",
            "___ problema es muy sencillo.", ["La", "El", "Las", "Unas"], 1, "choice", Goals: [LearningGoal.Study, LearningGoal.Work]),
        new("es-a1-gap-1", "A1", "grammar",
            "Вставте правильну форму дієслова tener (yo):",
            "Insert the correct form of tener (yo):",
            "Yo ___ veintiocho años y vivo en Valencia.", [], -1, "gap", "tengo", Goals: [LearningGoal.Relocation, LearningGoal.Culture]),
        new("es-a1-dlg-1", "A1", "dialogue",
            "Як ввічливо замовити каву з молоком у кав’ярні?",
            "How do you politely order a coffee with milk at a café?",
            "Camarero: ¡Buenos días! ¿Qué desea tomar?",
            ["Un café con leche, por favor.", "Yo es café con leche.", "Dónde está leche café.", "Quiero pagar mañana."], 0, "choice", Goals: [LearningGoal.Travel, LearningGoal.Culture]),
        new("es-a1-tns-1", "A1", "tenses",
            "Оберіть правильну форму теперішнього часу:",
            "Choose the correct present tense form:",
            "Nosotros ___ español tres veces por semana.", ["estudias", "estudian", "estudiamos", "estudio"], 2, "choice", Goals: [LearningGoal.Study]),
        new("es-a1-rdg-1", "A1", "reading",
            "Прочитайте оголошення та оберіть правильну відповідь: коли зачинено аптеку?",
            "Read the sign and choose the right answer: when is the pharmacy closed?",
            "FARMACIA CENTRAL · Horario: lunes a sábado de 9:00 a 21:00. Domingos cerrado.",
            ["У суботу ввечері", "У неділю", "З понеділка по п’ятницю", "Щодня після 18:00"], 1, "choice", Goals: [LearningGoal.Relocation, LearningGoal.Travel]),

        // ==================== A2 (8 questions) ====================
        new("es-a2-gap-1", "A2", "grammar",
            "Вставте пропущену форму дієслова gustar:",
            "Insert the missing form of gustar:",
            "A mí me ___ mucho los viajes en tren por España.", [], -1, "gap", "gustan", Goals: [LearningGoal.Travel, LearningGoal.Culture]),
        new("es-a2-tns-1", "A2", "tenses",
            "Оберіть правильну форму в минулому часі (Pretérito Indefinido):",
            "Choose the correct simple past form:",
            "Ayer nosotros ___ a una entrevista muy importante.", ["vamos", "fuimos", "íbamos", "iremos"], 1, "choice", Goals: [LearningGoal.Work]),
        new("es-a2-grm-1", "A2", "grammar",
            "Доповніть речення зворотним дієсловом:",
            "Complete the sentence with a reflexive verb:",
            "Todos los días yo ___ a las siete y media.", ["despierto me", "me despierto", "se despierta", "nos despertamos"], 1, "choice", Goals: [LearningGoal.Relocation, LearningGoal.Study]),
        new("es-a2-grm-2", "A2", "grammar",
            "Оберіть правильний вибір між ser, estar та hay:",
            "Choose the right option between ser, estar, and hay:",
            "En mi barrio ___ una estación de metro y el supermercado ___ muy cerca.",
            ["está / hay", "hay / está", "es / está", "hay / es"], 1, "choice", Goals: [LearningGoal.Relocation, LearningGoal.Travel]),
        new("es-a2-voc-1", "A2", "vocabulary",
            "Оберіть правильний прийменник:",
            "Choose the correct preposition:",
            "Este informe es ___ la reunión del lunes.", ["por", "para", "en", "desde"], 1, "choice", Goals: [LearningGoal.Work, LearningGoal.Study]),
        new("es-a2-dlg-1", "A2", "dialogue",
            "Ви на рецепції готелю і хочете уточнити час сніданку. Яка репліка природна?",
            "You are at hotel reception and want to check breakfast hours. Which line is natural?",
            "Recepcionista: Aquí tiene la llave de la habitación 304.",
            [
                "¿A qué hora sirven el desayuno, por favor?",
                "¿Cuántos años tiene el desayuno?",
                "El desayuno está muy tarde ayer.",
                "Yo desayuno nunca en hotel."
            ], 0, "choice", Goals: [LearningGoal.Travel]),
        new("es-a2-tns-2", "A2", "tenses",
            "Оберіть правильну форму майбутнього плану (ir a + інфінітив):",
            "Choose the right near-future form (ir a + infinitive):",
            "El próximo mes mis amigos ___ un piso cerca del centro.",
            ["van a alquilar", "alquilaron", "han alquilado ayer", "iban alquilar"], 0, "choice", Goals: [LearningGoal.Relocation]),
        new("es-a2-rdg-1", "A2", "reading",
            "Прочитайте повідомлення колеги. Що потрібно зробити сьогодні?",
            "Read your colleague's message. What needs to be done today?",
            "«Hola, hoy no puedo ir a la oficina porque tengo fiebre. ¿Puedes enviar la presentación al cliente antes de las cinco?»",
            [
                "Прийти в офіс о 17:00",
                "Надіслати презентацію клієнту до 17:00",
                "Купити ліки для колеги",
                "Перенести презентацію на наступний тиждень"
            ], 1, "choice", Goals: [LearningGoal.Work]),

        // ==================== B1 (8 questions) ====================
        new("es-b1-gap-1", "B1", "tenses",
            "Вставте правильну форму дієслова tener у Presente de Subjuntivo:",
            "Insert the right Present Subjunctive form of tener:",
            "Espero que tú ___ un buen viaje y descanses mucho.", [], -1, "gap", "tengas", Goals: [LearningGoal.Travel, LearningGoal.Culture]),
        new("es-b1-tns-1", "B1", "tenses",
            "Оберіть правильну пару минулих часів (Imperfecto vs Indefinido):",
            "Pick the correct past tense pair (Imperfecto vs Indefinido):",
            "Cuando ___ por el aeropuerto, ___ a mi antiguo jefe.",
            ["caminaba / encontré", "caminé / encontraba", "camino / encontraré", "había caminado / encuentro"], 0, "choice", Goals: [LearningGoal.Travel, LearningGoal.Work]),
        new("es-b1-grm-1", "B1", "grammar",
            "Оберіть правильні прийменники por / para:",
            "Choose the correct por / para pair:",
            "Gracias ___ tu ayuda; necesito terminar este proyecto ___ el viernes.",
            ["para / por", "por / para", "por / por", "para / para"], 1, "choice", Goals: [LearningGoal.Work, LearningGoal.Study]),
        new("es-b1-grm-2", "B1", "grammar",
            "Оберіть правильну комбінацію займенників:",
            "Choose the correct object pronoun pair:",
            "¿Le enviaste el contrato a Ana? — Sí, ___ envié esta mañana.",
            ["le lo", "se lo", "me la", "nos lo"], 1, "choice", Goals: [LearningGoal.Work, LearningGoal.Relocation]),
        new("es-b1-tns-2", "B1", "tenses",
            "Оберіть правильний спосіб дієслова для поради:",
            "Choose the correct verb form for giving advice:",
            "Te aconsejo que ___ todos los documentos antes de ir a extranjería.",
            ["revisas", "revises", "revisaste", "revisarás"], 1, "choice", Goals: [LearningGoal.Relocation, LearningGoal.Study]),
        new("es-b1-rdg-1", "B1", "reading",
            "Що означає фразеологізм «estar en las nubes» у цьому контексті?",
            "What does the idiom 'estar en las nubes' mean in this context?",
            "Durante toda la reunión, Carlos estaba en las nubes y no escuchó la fecha de entrega.",
            ["Бути перевантаженим задачами", "Витати в хмарах / бути неуважним", "Летіти у відрядження", "Не погоджуватися з командою"], 1, "choice", Goals: [LearningGoal.Work, LearningGoal.Culture]),
        new("es-b1-dlg-1", "B1", "dialogue",
            "Вам потрібно ввічливо перенести зустріч з викладачем. Який варіант найкращий?",
            "You need to politely reschedule a meeting with your professor. Which option is best?",
            "Situación: no puedes asistir a la tutoría del jueves.",
            [
                "Disculpe, ¿sería posible cambiar nuestra tutoría al viernes por la tarde?",
                "No voy el jueves, ven el viernes.",
                "Quise cambiar ayer pero tú no puedes.",
                "Dame otra hora ahora mismo."
            ], 0, "choice", Goals: [LearningGoal.Study, LearningGoal.Work]),
        new("es-b1-voc-1", "B1", "vocabulary",
            "Оберіть правильний конектор причини/наслідку:",
            "Choose the right discourse connector:",
            "El alquiler en el centro subió mucho; ___, decidimos buscar piso en un barrio más tranquilo.",
            ["por lo tanto", "aunque", "sin embargo", "a pesar de"], 0, "choice", Goals: [LearningGoal.Relocation]),

        // ==================== B2 (7 questions) ====================
        new("es-b2-tns-1", "B2", "tenses",
            "Оберіть правильну форму умовного речення II типу:",
            "Choose the correct second conditional verb form:",
            "Si ___ más presupuesto, ampliaríamos el equipo este trimestre.",
            ["tenemos", "tendremos", "tuviéramos", "habríamos tenido"], 2, "choice", Goals: [LearningGoal.Work]),
        new("es-b2-tns-2", "B2", "tenses",
            "Оберіть правильну форму для нереальної умови в минулому:",
            "Choose the correct third conditional form:",
            "Si hubiera reservado los billetes con antelación, no ___ tanto dinero.",
            ["habría gastado", "gasté", "gastaría ahora", "haya gastado"], 0, "choice", Goals: [LearningGoal.Travel]),
        new("es-b2-grm-1", "B2", "grammar",
            "Оберіть правильний спосіб дієслова після «aunque» (гіпотетична ситуація):",
            "Choose the right mood after 'aunque' (hypothetical concession):",
            "Aunque mañana ___ todo el día, no cancelaremos la excursión a Toledo.",
            ["llueve", "llueva", "llovió", "ha llovido"], 1, "choice", Goals: [LearningGoal.Travel, LearningGoal.Culture]),
        new("es-b2-gap-1", "B2", "grammar",
            "Вставте правильну форму дієслова poder у Condicional Simple (nosotros):",
            "Insert the right Conditional Simple form of poder (nosotros):",
            "Si ajustamos el calendario, nosotros ___ entregar el informe mañana mismo.", [], -1, "gap", "podríamos", Goals: [LearningGoal.Work, LearningGoal.Study]),
        new("es-b2-rdg-1", "B2", "reading",
            "Прочитайте уривок статті. Який головний висновок автора?",
            "Read the article excerpt. What is the author's main conclusion?",
            "«El teletrabajo ha reducido los desplazamientos diarios, pero sin límites claros entre la jornada y el descanso, aumenta el agotamiento digital.»",
            [
                "Віддалена робота повністю усуває втому",
                "Віддалена робота економить час на дорогу, але без чітких меж підвищує вигорання",
                "Потрібно повернути всіх працівників в офіси",
                "Дорога на роботу корисніша за відпочинок"
            ], 1, "choice", Goals: [LearningGoal.Work, LearningGoal.Relocation]),
        new("es-b2-dlg-1", "B2", "dialogue",
            "Як дипломатично не погодитися з колегою на нараді?",
            "How do you diplomatically disagree with a colleague in a meeting?",
            "Colega: «Creo que deberíamos lanzar la campaña sin probarla antes.»",
            [
                "Entiendo tu punto de vista, pero convendría hacer una prueba piloto antes de invertir todo el presupuesto.",
                "Eso es completamente absurdo y no sabes nada.",
                "Sí, totalmente de acuerdo, nunca hay que probar.",
                "No quiero hablar sobre campañas hoy."
            ], 0, "choice", Goals: [LearningGoal.Work]),
        new("es-b2-voc-1", "B2", "vocabulary",
            "Оберіть точне дієслово для сталого виразу:",
            "Choose the exact verb for this collocation:",
            "Antes de firmar el contrato de alquiler, conviene ___ en cuenta todos los gastos de comunidad.",
            ["hacer", "poner", "tener", "llevar"], 2, "choice", Goals: [LearningGoal.Relocation]),

        // ==================== C1 (7 questions) ====================
        new("es-c1-tns-1", "C1", "tenses",
            "Оберіть природний академічний зворот із Subjuntivo:",
            "Choose the natural academic subjunctive construction:",
            "Por mucho que ___, no lograron convencer al comité evaluador.",
            ["insistieran", "insisten", "insistirán", "insistieron"], 0, "choice", Goals: [LearningGoal.Study, LearningGoal.Work]),
        new("es-c1-grm-1", "C1", "grammar",
            "Доповніть складну умовну конструкцію з «de + інфінітив»:",
            "Complete the advanced conditional with 'de + infinitive':",
            "De haberlo sabido con antelación, no ___ aquella decisión tan precipitada.",
            ["tomaría", "habría tomado", "haya tomado", "tomé"], 1, "choice", Goals: [LearningGoal.Work, LearningGoal.Relocation]),
        new("es-c1-voc-1", "C1", "vocabulary",
            "Оберіть точний синонім до «imprescindible» у діловому контексті:",
            "Choose the exact synonym for 'imprescindible' in a formal context:",
            "Su coordinación resulta imprescindible para la viabilidad del proyecto.",
            ["prescindible", "ineludible", "circunstancial", "superflua"], 1, "choice", Goals: [LearningGoal.Work, LearningGoal.Study]),
        new("es-c1-rdg-1", "C1", "reading",
            "Який відтінок значення має вираз «no dar abasto» у реченні?",
            "What nuance does 'no dar abasto' convey in this sentence?",
            "«Tras la publicación del nuevo decreto, las oficinas de extranjería no dan abasto con las solicitudes.»",
            [
                "Установи зачинилися на ремонт",
                "Установи не встигають опрацьовувати наплив заявок",
                "Заявники відмовилися подавати документи",
                "Новий закон спростив усі процедури"
            ], 1, "choice", Goals: [LearningGoal.Relocation]),
        new("es-c1-grm-2", "C1", "grammar",
            "Оберіть правильний відносний займенник високого регістру:",
            "Choose the formal relative pronoun:",
            "La normativa, ___ alcance todavía se debate en el Parlamento, entrará en vigor en otoño.",
            ["cuyo", "cuya", "el cual", "quien"], 0, "choice", Goals: [LearningGoal.Study, LearningGoal.Culture]),
        new("es-c1-dlg-1", "C1", "dialogue",
            "Яка фраза найприродніше пом’якшує критику під час академічної дискусії?",
            "Which phrase most naturally hedges criticism in an academic debate?",
            "Contexto: respondes a una ponencia universitaria con datos incompletos.",
            [
                "Sin restar mérito al análisis, cabría matizar las conclusiones a la luz de la muestra disponible.",
                "El análisis está mal hecho y no sirve.",
                "A mí me gusta mucho todo, sin preguntas.",
                "Creo que la muestra es un poco rara."
            ], 0, "choice", Goals: [LearningGoal.Study]),
        new("es-c1-voc-2", "C1", "vocabulary",
            "Що означає розмовна ідіома «tomar el pelo a alguien»?",
            "What does the colloquial Spanish idiom 'tomar el pelo a alguien' mean?",
            "¡No te lo creas, solo te está tomando el pelo!",
            ["Зробити комплімент зачісці", "Піддражнювати або жартувати над кимось", "Раптово образитися", "Допомогти у скрутній ситуації"], 1, "choice", Goals: [LearningGoal.Culture])
    ];

    // 12 Adaptive Open-Production Tasks (1 phrase + 1 writing per band A1..C1, plus goal-specific variants)
    internal static readonly IReadOnlyList<QuestionDef> OpenProductionBank =
    [
        // A1 open tasks
        new("es-open-a1-phrase", "A1", "writing",
            "Завершіть коротке знайомство іспанською (1–2 простих речення):",
            "Complete this short self-introduction in Spanish (1–2 simple sentences):",
            "Hola, me llamo … Soy de … y me gusta …", [], -1, "phrase", Goals: [LearningGoal.Culture, LearningGoal.Study, LearningGoal.Relocation]),
        new("es-open-a1-writing", "A1", "writing",
            "Напишіть 2–3 прості речення іспанською про свій типовий день або що ви замовляєте в кав’ярні.",
            "Write 2–3 simple sentences in Spanish about your typical day or what you order at a café.",
            null, [], -1, "writing", Goals: [LearningGoal.Travel, LearningGoal.Culture]),

        // A2 open tasks
        new("es-open-a2-phrase", "A2", "writing",
            "Доповніть повідомлення другу іспанською про ваші плани на вихідні (2–3 речення):",
            "Finish this message to a friend in Spanish about your weekend plans (2–3 sentences):",
            "Este fin de semana voy a … porque …", [], -1, "phrase", Goals: [LearningGoal.Travel, LearningGoal.Culture]),
        new("es-open-a2-writing-travel", "A2", "writing",
            "Ви бронюєте номер у готелі в Іспанії. Напишіть короткий запит (3–4 речення): дати, кількість людей і одне запитання.",
            "You are booking a hotel room in Spain. Write a short message (3–4 sentences): dates, guests, and one question.",
            null, [], -1, "writing", Goals: [LearningGoal.Travel, LearningGoal.Relocation]),
        new("es-open-a2-writing-work", "A2", "writing",
            "Напишіть коротке повідомлення колезі іспанською (3–4 речення): розкажіть про свій графік і запропонуйте час зустрічі.",
            "Write a short message to a colleague in Spanish (3–4 sentences): share your schedule and suggest a meeting time.",
            null, [], -1, "writing", Goals: [LearningGoal.Work, LearningGoal.Study]),

        // B1 open tasks
        new("es-open-b1-phrase", "B1", "writing",
            "Завершіть фразу іспанською та поясніть свою думку (2–3 речення):",
            "Finish the sentence in Spanish and explain your reason (2–3 sentences):",
            "Si pudiera viajar o mudarme a España el año que viene, …", [], -1, "phrase", Goals: [LearningGoal.Travel, LearningGoal.Relocation, LearningGoal.Culture]),
        new("es-open-b1-writing-work", "B1", "writing",
            "Друг хоче змінити роботу або сферу діяльності. Напишіть йому пораду іспанською (4–5 речень) і порівняйте два варіанти.",
            "A friend wants to change jobs or careers. Write advice in Spanish (4–5 sentences) comparing two options.",
            null, [], -1, "writing", Goals: [LearningGoal.Work, LearningGoal.Study]),
        new("es-open-b1-writing-travel", "B1", "writing",
            "Опишіть іспанською подорож або місто, яке вам запам’яталося (4–5 речень): що сталося і чому радите там побувати.",
            "Describe a memorable trip or city in Spanish (4–5 sentences): what happened and why you recommend visiting.",
            null, [], -1, "writing", Goals: [LearningGoal.Travel, LearningGoal.Culture, LearningGoal.Relocation]),

        // B2 open tasks
        new("es-open-b2-phrase", "B2", "writing",
            "Продовжте аргумент іспанською, навівши умову або приклад (2–3 речення):",
            "Continue the argument in Spanish with a condition or example (2–3 sentences):",
            "Aunque trabajar a distancia ofrece mayor flexibilidad, considero que …", [], -1, "phrase", Goals: [LearningGoal.Work, LearningGoal.Study, LearningGoal.Relocation]),
        new("es-open-b2-writing", "B2", "writing",
            "Напишіть обґрунтовану думку іспанською (5–6 речень): які переваги й виклики має життя в новому місті або робота в міжнародній команді?",
            "Write a structured opinion in Spanish (5–6 sentences): what are the pros and challenges of moving to a new city or working in an international team?",
            null, [], -1, "writing", Goals: [LearningGoal.Relocation, LearningGoal.Work, LearningGoal.Travel, LearningGoal.Study, LearningGoal.Culture]),

        // C1 open tasks
        new("es-open-c1-phrase", "C1", "writing",
            "Доповніть аналітичну тезу іспанською, використавши точний сполучник протиставлення чи поступки:",
            "Complete this analytical thesis in Spanish using a nuanced concession or contrast connector:",
            "Por mucho que la inteligencia artificial transforme el aprendizaje de idiomas, …", [], -1, "phrase", Goals: [LearningGoal.Study, LearningGoal.Work, LearningGoal.Culture]),
        new("es-open-c1-writing", "C1", "writing",
            "Чи варто обмежувати автомобільний рух і короткострокову оренду житла в історичних центрах міст? Сформулюйте позицію іспанською, розгляньте контраргумент і запропонуйте компроміс.",
            "Should cities restrict cars and short-term rentals in historic centers? Argue your position in Spanish, address a counterargument, and propose a compromise.",
            null, [], -1, "writing", Goals: [LearningGoal.Relocation, LearningGoal.Travel, LearningGoal.Culture, LearningGoal.Work, LearningGoal.Study])
    ];

    // Legacy 8-item mixed bank preserved strictly for safe completion of any pre-existing in-progress DB attempts.
    internal static readonly QuestionDef[] LegacyMixedBank =
    [
        new("mix-1", "A1", "vocabulary", "Виберіть картку з привітанням.", "Pick the greeting card.", null, ["Agua", "Hola", "Pan"], 1, "cards"),
        new("mix-2", "A1", "vocabulary", "Яку картку ви показали б, щоб подякувати?", "Which card would you use to say thank you?", null, ["Gracias", "Adiós", "Perdón"], 0, "cards"),
        new("mix-3", "A1", "grammar", "Оберіть правильну відповідь.", "Choose the correct answer.", "Yo ___ estudiante.", ["es", "son", "soy"], 2),
        new("mix-4", "A2", "grammar", "Вставте пропущену форму gustar.", "Insert the missing form of gustar.", "A mí me ___ mucho los viajes.", [], -1, "gap", "gustan"),
        new("mix-5", "B1", "grammar", "Вставте пропущену форму tener.", "Insert the missing form of tener.", "Espero que tú ___ un buen viaje.", [], -1, "gap", "tengas"),
        new("mix-6", "B1", "writing", "Завершіть фразу іспанською та поясніть свою думку.", "Finish the phrase in Spanish and give a reason.", "Si pudiera viajar mañana, …", [], -1, "phrase"),
        new("mix-7", "B2", "writing", "Друг хоче змінити роботу. Напишіть йому пораду іспанською та порівняйте два варіанти.", "A friend wants to change jobs. Write advice in Spanish and compare two options.", null, [], -1, "writing"),
        new("mix-8", "C1", "writing", "Чи варто обмежити автомобільний рух у центрі міста? Сформулюйте позицію іспанською, розгляньте заперечення й запропонуйте компроміс.", "Should cities restrict cars downtown? Argue your position in Spanish, consider an objection and propose a compromise.", null, [], -1, "writing")
    ];

    internal static IReadOnlyList<QuestionDef> AllQuestions { get; } =
        [.. ObjectiveAdaptiveBank, .. OpenProductionBank, .. LegacyMixedBank];

    internal static QuestionDef? FindQuestion(string? questionId) =>
        string.IsNullOrWhiteSpace(questionId)
            ? null
            : AllQuestions.FirstOrDefault(q => string.Equals(q.Id, questionId.Trim(), StringComparison.OrdinalIgnoreCase));

    internal static bool IsOpenProduction(QuestionDef q) => q.Kind is "phrase" or "writing";

    internal static PlacementAttemptDto MapDto(PlacementAttempt attempt, IReadOnlyList<string>? userGoals = null)
    {
        var answeredIds = attempt.Answers
            .Select(a => a.QuestionId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var isLegacyAttempt = attempt.TotalPlannedQuestions == LegacyMixedBank.Length
            && (attempt.Answers.Count == 0
                ? !attempt.UsesMixedTest
                : attempt.Answers.Any(a => a.QuestionId.StartsWith("mix-", StringComparison.OrdinalIgnoreCase)));

        var readyToFinish = attempt.Status == PlacementAttemptStatus.InProgress &&
                            answeredIds.Count >= attempt.TotalPlannedQuestions;

        AdaptivePlacementQuestionDto? nextQuestion = null;
        if (attempt.Status == PlacementAttemptStatus.InProgress && !readyToFinish)
        {
            var nextDef = isLegacyAttempt
                ? LegacyMixedBank.FirstOrDefault(q => !answeredIds.Contains(q.Id))
                : SelectNextAdaptiveQuestion(attempt, answeredIds, userGoals);

            if (nextDef is not null)
            {
                var isEn = string.Equals(attempt.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase);
                nextQuestion = new AdaptivePlacementQuestionDto(
                    nextDef.Id,
                    nextDef.LevelBand,
                    nextDef.Skill,
                    isEn ? nextDef.PromptEn : nextDef.PromptUk,
                    nextDef.Context,
                    nextDef.Options,
                    nextDef.Kind,
                    CanSkip: attempt.UsesMixedTest);
            }
            else
            {
                readyToFinish = true;
            }
        }

        var strengths = DeserializeOrEmpty<string>(attempt.StrengthsJson);
        var focusAreas = DeserializeOrEmpty<string>(attempt.FocusAreasJson);
        var breakdown = DeserializeOrEmpty<AdaptivePlacementBandScoreDto>(attempt.BreakdownJson);

        return new PlacementAttemptDto(
            attempt.Id,
            attempt.TargetLanguage.Value,
            attempt.InstructionLocale,
            attempt.Status,
            attempt.CurrentBand,
            answeredIds.Count,
            attempt.TotalPlannedQuestions,
            nextQuestion,
            readyToFinish,
            attempt.RecommendedLevel,
            attempt.ScorePercent,
            attempt.CorrectCount,
            attempt.Summary,
            strengths,
            focusAreas,
            breakdown,
            attempt.StartedAtUtc,
            attempt.CompletedAtUtc,
            attempt.UsesMixedTest && attempt.Status == PlacementAttemptStatus.Completed);
    }

    internal static QuestionDef? SelectNextAdaptiveQuestion(
        PlacementAttempt attempt,
        HashSet<string> answeredIds,
        IReadOnlyList<string>? userGoals)
    {
        var objectiveCap = Math.Max(1, attempt.TotalPlannedQuestions - 2);
        var answeredCount = answeredIds.Count;

        // Final 2 questions (17 = phrase, 18 = writing): adapted to demonstrated CEFR band AND user goals!
        if (attempt.UsesMixedTest && attempt.TotalPlannedQuestions >= 6 && answeredCount >= objectiveCap)
        {
            var desiredKind = answeredCount == objectiveCap ? "phrase" : "writing";
            var openPool = OpenProductionBank
                .Where(q => q.Kind == desiredKind && !answeredIds.Contains(q.Id))
                .ToList();

            var bandOrder = GetBandPreferenceOrder(attempt.CurrentBand);
            foreach (var band in bandOrder)
            {
                var inBand = openPool.Where(q => q.LevelBand.Equals(band, StringComparison.OrdinalIgnoreCase)).ToList();
                if (inBand.Count == 0) continue;

                var goalMatched = PickBestGoalMatch(inBand, userGoals);
                if (goalMatched is not null) return goalMatched;
                return inBand[0];
            }

            return openPool.FirstOrDefault();
        }

        // Questions 1..16: Computer-Adaptive Objective Selection balancing skills & matching user goals
        var usedSkillsInBand = attempt.Answers
            .Where(a => a.LevelBand.Equals(attempt.CurrentBand, StringComparison.OrdinalIgnoreCase))
            .Select(a => a.Skill)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var skillCounts = attempt.Answers
            .GroupBy(a => a.Skill, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        foreach (var band in GetBandPreferenceOrder(attempt.CurrentBand))
        {
            var candidates = ObjectiveAdaptiveBank
                .Where(q => q.LevelBand.Equals(band, StringComparison.OrdinalIgnoreCase) && !answeredIds.Contains(q.Id))
                .ToList();

            if (candidates.Count == 0) continue;

            return candidates
                .OrderByDescending(q => !usedSkillsInBand.Contains(q.Skill) ? 1 : 0)
                .ThenBy(q => skillCounts.GetValueOrDefault(q.Skill, 0))
                .ThenByDescending(q => GoalMatchScore(q, userGoals))
                .First();
        }

        return ObjectiveAdaptiveBank.FirstOrDefault(q => !answeredIds.Contains(q.Id));
    }

    internal static string EstimateObjectiveBand(IReadOnlyCollection<PlacementAnswer> answers)
    {
        var objective = answers
            .Where(a => FindQuestion(a.QuestionId) is { } q && !IsOpenProduction(q))
            .ToArray();

        if (objective.Length == 0)
        {
            return "A1";
        }

        var breakdown = OrderedBands
            .Select(band =>
            {
                var inBand = objective.Where(a => a.LevelBand.Equals(band, StringComparison.OrdinalIgnoreCase)).ToArray();
                return new AdaptivePlacementBandScoreDto(band, inBand.Count(a => a.IsCorrect), inBand.Length);
            })
            .Where(b => b.Total > 0)
            .ToArray();

        return DetermineObjectiveCefrLevel(breakdown, objective.Count(a => a.IsCorrect), objective.Length);
    }

    internal static string DetermineObjectiveCefrLevel(
        IReadOnlyList<AdaptivePlacementBandScoreDto> breakdown,
        int totalCorrect,
        int totalObjective)
    {
        if (totalObjective <= 0 || totalCorrect <= 0)
        {
            return "A1";
        }

        var overallPct = totalCorrect * 100.0 / totalObjective;
        var byBand = breakdown.ToDictionary(b => b.LevelCode, StringComparer.OrdinalIgnoreCase);

        // Require demonstrated mastery at a band (>= 60% accuracy in band, or 1/1 when higher band also attempted)
        // combined with a sensible overall score floor so one lucky guess never inflates placement.
        bool Mastered(string band, double minOverallPct)
        {
            if (overallPct < minOverallPct || !byBand.TryGetValue(band, out var score) || score.Total == 0)
            {
                return false;
            }

            var bandPct = score.Correct * 100.0 / score.Total;
            return score.Total >= 2 ? bandPct >= 60.0 : score.Correct == 1;
        }

        if (Mastered("C1", 72)) return "C1";
        if (Mastered("B2", 60)) return "B2";
        if (Mastered("B1", 48)) return "B1";
        if (Mastered("A2", 35)) return "A2";

        return "A1";
    }

    private static IReadOnlyList<string> GetBandPreferenceOrder(string currentBand)
    {
        var idx = Array.IndexOf(OrderedBands, currentBand.Trim().ToUpperInvariant());
        if (idx < 0) idx = 1; // A2

        var order = new List<string>(OrderedBands.Length) { OrderedBands[idx] };
        for (var offset = 1; offset < OrderedBands.Length; offset++)
        {
            if (idx + offset < OrderedBands.Length) order.Add(OrderedBands[idx + offset]);
            if (idx - offset >= 0) order.Add(OrderedBands[idx - offset]);
        }

        return order;
    }

    private static QuestionDef? PickBestGoalMatch(IReadOnlyList<QuestionDef> candidates, IReadOnlyList<string>? userGoals)
    {
        var parsed = LearningGoalCatalog.ParseGoals(userGoals);
        if (parsed.Count == 0)
        {
            return null;
        }

        return candidates
            .OrderByDescending(q => GoalMatchScore(q, parsed))
            .FirstOrDefault(q => GoalMatchScore(q, parsed) > 0);
    }

    private static int GoalMatchScore(QuestionDef question, IReadOnlyList<string>? userGoals) =>
        GoalMatchScore(question, LearningGoalCatalog.ParseGoals(userGoals));

    private static int GoalMatchScore(QuestionDef question, IReadOnlyList<LearningGoal> parsedGoals)
    {
        if (parsedGoals.Count == 0 || question.Goals is null || question.Goals.Count == 0)
        {
            return 0;
        }

        var matches = 0;
        foreach (var goal in parsedGoals)
        {
            if (question.Goals.Contains(goal))
            {
                matches++;
            }
        }

        return matches;
    }

    internal static IReadOnlyList<T> DeserializeOrEmpty<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(string.IsNullOrWhiteSpace(json) ? "[]" : json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();
}
