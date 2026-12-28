using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

internal static class AdminLessonMapping
{
    public static AdminLessonDetailDto MapLesson(Lesson lesson) =>
        new(
            lesson.Id,
            lesson.ModuleId,
            lesson.Slug,
            lesson.Title,
            lesson.Summary,
            lesson.TheoryText,
            lesson.ExamplesText,
            lesson.Position,
            lesson.Status,
            lesson.Version,
            lesson.ContentJson,
            lesson.ReviewStatus,
            lesson.ReviewComment,
            lesson.IsDemoPreview);
}
