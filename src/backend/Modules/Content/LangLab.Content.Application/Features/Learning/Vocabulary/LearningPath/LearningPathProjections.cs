namespace LangLab.Content.Application.Features.Learning.Vocabulary.LearningPaths;

public sealed record PathCourse(Guid Id, string Slug, string Title, string Summary, string LevelCode, IReadOnlyList<PathModule> Modules);
public sealed record PathModule(Guid Id, string Title, string Summary, int Position, IReadOnlyList<PathLesson> Lessons);
public sealed record PathLesson(Guid Id, string Slug, string Title, string Summary, int Position);
public sealed record PathProgress(Guid LessonId, bool IsCompleted, int ProgressPercent);
