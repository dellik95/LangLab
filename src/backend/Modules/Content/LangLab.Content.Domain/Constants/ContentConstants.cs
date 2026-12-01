namespace LangLab.Content.Domain.Constants;

public static class ContentSchema
{
    public const string Name = "content";
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";
}

public static class ContentLimits
{
    public const int LanguageCodeMaxLength = 16;
    public const int DefaultVariantMaxLength = 32;
    public const int NativeNameMaxLength = 64;
    public const int LevelScaleMaxLength = 32;
    public const int AccentColorMaxLength = 16;
    public const int VoiceNameMaxLength = 128;
    public const int SttLocaleMaxLength = 32;
    public const int NormalizationProfileMaxLength = 64;
    public const int CoverUrlMaxLength = 512;
    public const int SourceKeyMaxLength = 256;
    public const int SourceHashMaxLength = 128;
    public const int InitialPosition = 1;
    public const int MinProgressPercent = 0;
    public const int MaxProgressPercent = 100;
    public const int MaxProgressStateJsonLength = 65536;
}

public static class SpanishLanguageSeed
{
    public const string Code = "es";
    public const string DefaultVariant = "es-ES";
    public const string NativeName = "Español";
    public const string DisplayNamesJson = """{"uk":"Іспанська","en":"Spanish"}""";
    public const string LevelScale = "CEFR";
    public const string AccentColor = "#F5A623";
    public const string SpecialCharsJson = """["ñ","á","é","í","ó","ú","ü","¿","¡"]""";
    public const string TtsVoice = "es-ES-ElviraNeural";
    public const string SttLocale = "es-ES";
    public const string NormalizationProfile = "es-default";
}

public static class ContentErrorCodes
{
    public const string LanguageNotFound = "content.language.not_found";
    public const string LanguageDisabled = "content.language.disabled";
    public const string CourseNotFound = "content.course.not_found";
    public const string CourseDuplicateSlug = "content.course.duplicate_slug";
    public const string CourseCannotPublishWithoutVisibleLesson = "content.course.no_visible_lesson";
    public const string CourseVersionConflict = "content.course.version_conflict";
    public const string ModuleNotFound = "content.module.not_found";
    public const string ModuleVersionConflict = "content.module.version_conflict";
    public const string LessonNotFound = "content.lesson.not_found";
    public const string LessonDuplicateSlug = "content.lesson.duplicate_slug";
    public const string LessonVersionConflict = "content.lesson.version_conflict";
}
