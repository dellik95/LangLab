using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

internal static class AdminCoursesRules
{
    public static AdminCourseDetailDto MapDetail(Course course) =>
        new(
            course.Id,
            course.Slug,
            course.TargetLanguage.Value,
            course.InstructionLocale,
            course.LevelScale,
            course.LevelCode,
            course.Title,
            course.Summary,
            course.CoverUrl,
            course.Status,
            course.Version,
            course.Modules
                .OrderBy(m => m.Position)
                .Select(m => new AdminModuleDetailDto(
                    m.Id,
                    m.CourseId,
                    m.Title,
                    m.Summary,
                    m.Position,
                    m.Status,
                    m.Version,
                    m.Lessons
                        .OrderBy(l => l.Position)
                        .Select(l => new AdminLessonDetailDto(
                            l.Id,
                            l.ModuleId,
                            l.Slug,
                            l.Title,
                            l.Summary,
                            l.TheoryText,
                            l.ExamplesText,
                            l.Position,
                            l.Status,
                            l.Version,
                            l.ContentJson,
                            l.ReviewStatus,
                            l.ReviewComment,
                            l.IsDemoPreview))
                        .ToArray()))
                .ToArray(),
            course.Program);

    internal static string? NormalizeInstructionLocale(string? value)
    {
        if (string.Equals(value?.Trim(), DefaultLocales.Ukrainian, StringComparison.OrdinalIgnoreCase))
        {
            return DefaultLocales.Ukrainian;
        }

        if (string.Equals(value?.Trim(), DefaultLocales.English, StringComparison.OrdinalIgnoreCase))
        {
            return DefaultLocales.English;
        }

        return null;
    }
}
