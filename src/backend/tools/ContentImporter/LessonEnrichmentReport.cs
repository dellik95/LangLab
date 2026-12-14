namespace LangLab.ContentImporter;

public sealed record LessonEnrichmentReport(
    int CreatedExercises,
    int LinkedLessonExercises,
    int CreatedLexemes,
    int LinkedLessonLexemes);
