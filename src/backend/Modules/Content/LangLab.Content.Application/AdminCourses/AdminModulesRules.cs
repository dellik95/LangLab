using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.AdminCourses;

public static class AdminModulesRules
{
    public const int ReorderTempOffset = 100_000;

    public static AdminModuleDetailDto MapModule(CourseModule module) =>
        new(
            module.Id,
            module.CourseId,
            module.Title,
            module.Summary,
            module.Position,
            module.Status,
            module.Version,
            module.Lessons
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
                    l.Version))
                .ToArray());
}
