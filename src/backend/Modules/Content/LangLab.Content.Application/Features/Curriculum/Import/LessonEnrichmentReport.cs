namespace LangLab.Content.Application.Features.Curriculum.Import;

public sealed record LessonEnrichmentReport(
    int CreatedExercises,
    int LinkedLessonExercises,
    int CreatedLexemes,
    int LinkedLessonLexemes);
