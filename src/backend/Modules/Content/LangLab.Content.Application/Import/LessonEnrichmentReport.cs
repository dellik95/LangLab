namespace LangLab.Content.Application.Import;

public sealed record LessonEnrichmentReport(
    int CreatedExercises,
    int LinkedLessonExercises,
    int CreatedLexemes,
    int LinkedLessonLexemes);
