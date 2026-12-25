using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Curriculum.AdminCourses.AdminModulesRules;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class CreateAdminModuleCommandHandler(IAdminContentRepository repository)
{
    public async Task<Outcome<AdminModuleDetailDto>> HandleAsync(
        Guid courseId,
        CreateModuleRequest request,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindCourseByIdAsync(courseId, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var existing = await repository.GetCourseModulesOrderedAsync(courseId, cancellationToken);
        var nextPosition = existing.Count == 0
            ? ContentLimits.InitialPosition
            : existing.Max(m => m.Position) + 1;

        var createOutcome = CourseModule.Create(courseId, request.Title, request.Summary, nextPosition);
        if (createOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var module = (CourseModule)createOutcome.Value!;
        await repository.AddModuleAsync(module, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapModule(module);
    }
}
