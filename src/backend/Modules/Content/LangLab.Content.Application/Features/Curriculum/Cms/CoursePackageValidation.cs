using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using static LangLab.Content.Application.Features.Curriculum.Cms.CoursePackageFormat;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

internal static class CoursePackageValidation
{
    internal static async Task ValidateAsync(CoursePackageDto package, IMediaReferences repository,
        List<string> errors, List<string> warnings, CancellationToken cancellationToken)
    {
        if (package.Title.Trim().Length > ValidationLimits.TitleMaxLength) errors.Add("Invalid course title.");
        var modulesList = package.Modules ?? [];
        if (modulesList.Count == 0)
        {
            warnings.Add("Course package contains no modules.");
        }

        if (package.Schema != PackageSchema) errors.Add("Unsupported course package schema.");
        var positions = new HashSet<int>();
        foreach (var (index, mod) in modulesList.Index())
        {
            if (mod == null || string.IsNullOrWhiteSpace(mod.Title) || mod.Title.Trim().Length > ValidationLimits.TitleMaxLength)
            {
                errors.Add($"Invalid module at index {index}.");
                continue;
            }
            if (!positions.Add(mod.Position > 0 ? mod.Position : index + 1)) errors.Add($"Duplicate module position: {mod.Position}.");
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var order = new HashSet<int>();
            foreach (var (lessonIndex, les) in (mod.Lessons ?? []).Index())
            {
                if (les == null || string.IsNullOrWhiteSpace(les.Title) || les.Title.Trim().Length > ValidationLimits.TitleMaxLength ||
                    string.IsNullOrWhiteSpace(les.Slug) || Slug.Create(les.Slug).Value is not Slug slug ||
                    !keys.Add(slug.Value) || !order.Add(les.Position > 0 ? les.Position : lessonIndex + 1))
                {
                    errors.Add($"Invalid or duplicate lesson at modules[{index}].lessons[{lessonIndex}].");
                    continue;
                }
                if (!string.IsNullOrWhiteSpace(les.ContentJson))
                {
                    var blockErr = await LessonBlocksValidator.ValidateAsync(les.ContentJson, repository, cancellationToken);
                    if (blockErr is not null)
                    {
                        errors.Add($"Lesson '{les.Slug}': {blockErr}");
                    }
                }
            }
        }
    }
}
