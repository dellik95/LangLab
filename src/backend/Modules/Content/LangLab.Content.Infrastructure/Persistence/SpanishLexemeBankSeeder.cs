using LangLab.Content.Application.Features.Curriculum.Import;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Persistence;

/// <summary>
/// Idempotently seeds authentic Spanish A1 & A2 Lexemes with Ukrainian & English translations,
/// IPA phonetics, grammar attributes, and links them to published Spanish lessons.
/// </summary>
public static class SpanishLexemeBankSeeder
{
    public static async Task<int> SeedAsync(ContentDbContext dbContext, CancellationToken cancellationToken = default,
        IReadOnlyList<ImportLesson>? package = null)
    {
        var normalizer = new SpanishTextNormalizer();
        var lang = LanguageCode.FromTrusted(SpanishLanguageSeed.Code);

        var existingKeys = await dbContext.Lexemes
            .AsNoTracking()
            .Where(l => l.TargetLanguage == lang)
            .Select(l => new { l.Id, l.NormalizedLemma, l.PartOfSpeech })
            .ToListAsync(cancellationToken);

        var existingByKey = existingKeys
            .ToDictionary(k => $"{k.NormalizedLemma}|{k.PartOfSpeech}", k => k.Id, StringComparer.OrdinalIgnoreCase);

        var linkedLexemeIds = await dbContext.LessonLexemes
            .AsNoTracking()
            .Select(ll => ll.LexemeId)
            .ToHashSetAsync(cancellationToken);

        var lessonsByLevel = package is null ? await (
            from l in dbContext.Lessons.AsNoTracking()
            join m in dbContext.Modules.AsNoTracking() on l.ModuleId equals m.Id
            join c in dbContext.Courses.AsNoTracking() on m.CourseId equals c.Id
            where c.TargetLanguage == lang &&
                  c.Status == PublicationStatus.Published &&
                  m.Status == PublicationStatus.Published &&
                  l.Status == PublicationStatus.Published
            orderby c.LevelCode, m.Position, l.Position
            select new { c.LevelCode, l.Id }).ToListAsync(cancellationToken)
            : package.Where(l => l.Published).Select(l => new { l.LevelCode, l.Id }).ToList();

        var a1Lessons = lessonsByLevel.Where(x => x.LevelCode == "A1").Select(x => x.Id).ToArray();
        var a2Lessons = lessonsByLevel.Where(x => x.LevelCode == "A2").Select(x => x.Id).ToArray();

        var defs = GetSeedLexemes();
        var added = 0;
        var linked = 0;

        for (var i = 0; i < defs.Length; i++)
        {
            var d = defs[i];
            var norm = normalizer.Normalize(d.Lemma);
            var key = $"{norm}|{d.PartOfSpeech}";
            var pool = d.LevelCode == "A2" ? a2Lessons : a1Lessons;

            if (package is not null && pool.Length == 0) continue;
            if (existingByKey.TryGetValue(key, out var existingLexemeId))
            {
                if (pool.Length > 0 && !linkedLexemeIds.Contains(existingLexemeId))
                {
                    var targetLessonId = pool[i % Math.Min(pool.Length, 4)];
                    dbContext.LessonLexemes.Add(LessonLexeme.Create(targetLessonId, existingLexemeId, i + 1, d.Example));
                    linkedLexemeIds.Add(existingLexemeId);
                    linked++;
                }

                continue;
            }

            if (Lexeme.Create(lang, d.Lemma, norm, d.PartOfSpeech, d.LevelCode, d.GrammarJson, d.Ipa).Value is not Lexeme lexeme)
            {
                continue;
            }

            lexeme.UpsertTranslation(DefaultLocales.Ukrainian, d.Uk, d.Notes);
            lexeme.UpsertTranslation(DefaultLocales.English, d.En, d.Notes);
            dbContext.Lexemes.Add(lexeme);

            if (pool.Length > 0)
            {
                var targetLessonId = pool[i % Math.Min(pool.Length, 4)];
                dbContext.LessonLexemes.Add(LessonLexeme.Create(targetLessonId, lexeme.Id, i + 1, d.Example));
                linkedLexemeIds.Add(lexeme.Id);
            }

            existingByKey[key] = lexeme.Id;
            added++;
        }

        if (package is null && (added > 0 || linked > 0))
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return added;
    }

    private sealed record LexemeSeed(
        string Lemma,
        string PartOfSpeech,
        string LevelCode,
        string Ipa,
        string GrammarJson,
        string Uk,
        string En,
        string Example,
        string? Notes = null);

    private static LexemeSeed[] GetSeedLexemes() =>
    [
        // A1 Essential Vocabulary
        new("¡Buenos días!", "phrase", "A1", "/ˈbwenos ˈdias/", """{"register":"neutral"}""",
            "Доброго ранку!", "Good morning!", "¡Buenos días! ¿Cómo estás hoy?"),
        new("muchas gracias", "phrase", "A1", "/ˈmutʃas ˈɡɾaθjas/", """{"register":"polite"}""",
            "Щиро дякую", "Thank you very much", "Muchas gracias por tu ayuda."),
        new("por favor", "phrase", "A1", "/poɾ faˈβoɾ/", """{"register":"polite"}""",
            "Будь ласка", "Please", "Un café con leche, por favor."),
        new("el agua", "noun", "A1", "/el ˈaɣwa/", """{"gender":"feminine","article":"el (sg) / las (pl)"}""",
            "вода", "water", "El agua fría es muy refrescante en verano.", "Жіночий рід, але артикль el в однині"),
        new("el café", "noun", "A1", "/el kaˈfe/", """{"gender":"masculine","plural":"los cafés"}""",
            "кава", "coffee", "Tomo el café cada mañana a las ocho."),
        new("la comida", "noun", "A1", "/la koˈmiða/", """{"gender":"feminine","plural":"las comidas"}""",
            "їжа, обід", "food, meal", "La comida española es deliciosa."),
        new("la ciudad", "noun", "A1", "/la θjuˈðað/", """{"gender":"feminine","plural":"las ciudades"}""",
            "місто", "city", "Madrid es una ciudad llena de vida."),
        new("viajar", "verb", "A1", "/bjaˈxaɾ/", """{"conjugation":"regular -ar"}""",
            "подорожувати", "to travel", "Me encanta viajar por España en tren."),
        new("hablar", "verb", "A1", "/aˈβlaɾ/", """{"conjugation":"regular -ar"}""",
            "розмовляти, говорити", "to speak", "Quiero hablar español con fluidez."),
        new("vivir", "verb", "A1", "/biˈβiɾ/", """{"conjugation":"regular -ir"}""",
            "жити", "to live", "Mis amigos viven cerca del mar."),
        new("el año", "noun", "A1", "/el ˈaɲo/", """{"gender":"masculine","plural":"los años"}""",
            "рік", "year", "Tengo veinticinco años y vivo en Kyiv."),
        new("la mañana", "noun", "A1", "/la maˈɲana/", """{"gender":"feminine","plural":"las mañanas"}""",
            "ранок", "morning", "Por la mañana estudio veinte minutos."),

        // A2 Everyday & Travel Vocabulary
        new("despertarse", "verb", "A2", "/despeɾˈtaɾse/", """{"reflexive":true,"stemChange":"e→ie"}""",
            "прокидатися", "to wake up", "Yo me despierto a las siete de la mañana."),
        new("levantarse", "verb", "A2", "/leβanˈtaɾse/", """{"reflexive":true,"conjugation":"regular -ar"}""",
            "вставати (з ліжка)", "to get up", "Me levanto temprano todos los días laborales."),
        new("desayunar", "verb", "A2", "/desaʝuˈnaɾ/", """{"conjugation":"regular -ar"}""",
            "снідати", "to have breakfast", "Siempre desayuno tostadas con tomate y café."),
        new("recordar", "verb", "A2", "/rekoɾˈðaɾ/", """{"stemChange":"o→ue"}""",
            "пам'ятати, пригадувати", "to remember", "Necesito recordar esta fecha importante."),
        new("entender", "verb", "A2", "/entenˈdeɾ/", """{"stemChange":"e→ie"}""",
            "розуміти", "to understand", "Ahora entiendo mucho mejor las conversaciones."),
        new("interesante", "adjective", "A2", "/inteɾeˈsante/", """{"invariableGender":true}""",
            "цікавий", "interesting", "Es un libro muy interesante sobre historia."),
        new("cerca", "adverb", "A2", "/ˈθeɾka/", """{"antonym":"lejos"}""",
            "поруч, близько", "near, close", "Mi casa está cerca de la estación de tren."),
        new("la estación", "noun", "A2", "/la estaˈθjon/", """{"gender":"feminine","plural":"las estaciones"}""",
            "станція, вокзал / пора року", "station / season", "¿Dónde está la estación de tren más cercana?"),
        new("el billete", "noun", "A2", "/el biˈʎete/", """{"gender":"masculine","plural":"los billetes"}""",
            "квиток / банкнота", "ticket / banknote", "Necesito comprar un billete de ida y vuelta."),
        new("la costumbre", "noun", "A2", "/la kosˈtumbɾe/", """{"gender":"feminine","plural":"las costumbres"}""",
            "звичка, традиція", "habit, custom", "En España es una costumbre cenar tarde."),
        new("aunque", "conjunction", "A2", "/ˈauŋke/", """{"usage":"concessive"}""",
            "хоча, попри те що", "although, even though", "Estudio cada día, aunque esté cansado."),
        new("el desafío", "noun", "A2", "/el desaˈfio/", """{"gender":"masculine","plural":"los desafíos"}""",
            "виклик, завдання", "challenge", "Aprender un idioma nuevo es un gran desafío.")
    ];
}
