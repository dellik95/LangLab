using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.Cms.CoursePackageFormat;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class ExportCourseQueryHandler(
    ICoursePackages repository,
    IClock clock)
{
    public async Task<Outcome<CoursePackageDto>> HandleAsync(
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindCourseTreeByIdAsync(courseId, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var modules = course.Modules
            .OrderBy(m => m.Position)
            .Select(m => new CoursePackageModuleDto(
                m.Title,
                m.Summary,
                m.Position,
                m.Status.ToString(),
                m.Lessons
                    .OrderBy(l => l.Position)
                    .Select(l => new CoursePackageLessonDto(
                        l.Slug,
                        l.Title,
                        l.Summary,
                        l.TheoryText,
                        l.ExamplesText,
                        l.ContentJson,
                        l.Position,
                        l.Status.ToString(),
                        l.IsDemoPreview))
                    .ToArray()))
            .ToArray();

        return new CoursePackageDto(
            Schema: PackageSchema,
            ExportedAtUtc: clock.UtcNow,
            Slug: course.Slug,
            TargetLanguage: course.TargetLanguage.Value,
            InstructionLocale: course.InstructionLocale,
            LevelScale: course.LevelScale,
            LevelCode: course.LevelCode,
            Title: course.Title,
            Summary: course.Summary,
            CoverUrl: course.CoverUrl,
            Status: course.Status.ToString(),
            Modules: modules);
    }
}
