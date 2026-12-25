using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Curriculum.AdminCourses.AdminModulesRules;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class ReorderAdminModuleCommandHandler(IAdminContentRepository repository)
{
    public async Task<Outcome<IReadOnlyList<AdminModuleDetailDto>>> HandleAsync(
        Guid courseId,
        ReorderModulesRequest request,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindCourseByIdAsync(courseId, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var modules = await repository.GetCourseModulesOrderedAsync(courseId, cancellationToken);
        if (request.OrderedModuleIds.Count != modules.Count ||
            request.OrderedModuleIds.Distinct().Count() != modules.Count)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Position,
                "Ordered module list must contain every module in the course exactly once.");
        }

        var byId = modules.ToDictionary(m => m.Id);
        var ordered = new List<CourseModule>(modules.Count);
        foreach (var id in request.OrderedModuleIds)
        {
            if (!byId.TryGetValue(id, out var module))
            {
                return (DomainFailure)ValidationFailure.ForField(
                    FieldNames.Position,
                    "Ordered module list contains an unknown module id.");
            }

            ordered.Add(module);
        }

        await repository.ReorderModulesAsync(ordered, cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return ordered.Select(MapModule).ToArray();
    }
}
