using LangLab.Content.Domain.Entities;

namespace LangLab.ContentImporter;

public static class ImportConstants
{
    public const string SpanishLessonsReaderName = "spanish-lessons";
    public const int StarterCourseLastUnitNumber = 16;

    public const string DefaultStarterCourseSlug = "spanish-starter-a1";
    public const string DefaultStarterCourseTitle = "Іспанська з нуля (A1)";
    public const string DefaultStarterCourseSummary = "Повний курс іспанської з нуля (8 модулів · 39 інтерактивних уроків): алфавіт, читання, займенники та дієвідмінювання, ключові дієслова, питання, родина, дім, місто, гастрономія, шопінг, здоров’я, плани, культура Іспанії та фінальний чеклист A1.";
    public const string DefaultStarterLevelCode = "A1";
    public const string DefaultStarterCoverUrl = "/images/course-cover-spain.jpg";

    public const string DefaultEverydayCourseSlug = "spanish-everyday-a2";
    public const string DefaultEverydayCourseTitle = "Іспанська для життя та подорожей (A2)";
    public const string DefaultEverydayCourseSummary = "Повний ілюстрований курс розмовної іспанської рівня A2 (8 модулів · 30 інтерактивних уроків): Pretérito Perfecto, Indefinido та Imperfecto, герундій, оренда житла, стосунки, ввічливість і voseo, рецепти, реклама й Imperativo, Futuro Imperfecto та жива мова Іспанії.";
    public const string DefaultEverydayLevelCode = "A2";
    public const string DefaultEverydayCoverUrl = "/images/onboarding-arch.jpg";

    public const string DefaultFluencyCourseSlug = "spanish-fluency-b1";
    public const string DefaultFluencyCourseTitle = "Впевнена іспанська для життя й роботи (B1)";
    public const string DefaultFluencyCourseSummary = "Повний ілюстрований курс середнього рівня (8 модулів · 24 інтерактивні уроки): перифрази змін, Indefinido/Imperfecto/Pluscuamperfecto, культурний шок, Presente de Subjuntivo, непряма мова, дизайн, екологія, гіпотези та кар’єра іспанською.";
    public const string DefaultFluencyLevelCode = "B1";
    public const string DefaultFluencyCoverUrl = "/images/auth-tower.jpg";
    public const string HandbookSchemaVersion = LangLab.Content.Application.Features.Curriculum.Import.ImportLesson.HandbookSchema;
    public const int DefaultLessonXpReward = 50;
}
