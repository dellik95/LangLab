using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class DeleteAdminModuleCommandHandler(IAdminContentRepository repository)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid moduleId,
        CancellationToken cancellationToken = default)
    {
        var module = await repository.FindModuleWithLessonsAsync(moduleId, cancellationToken);
        if (module is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ModuleNotFound, "Module not found.");
        }

        var courseId = module.CourseId;
        await repository.RemoveModuleAsync(module, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        if (module.Status != PublicationStatus.Archived)
        {
            var remaining = await repository.GetCourseModulesOrderedAsync(courseId, cancellationToken);
            if (remaining.Count > 0) await repository.ReorderModulesAsync(remaining, cancellationToken);
        }

        await repository.InvalidateCatalogCacheAsync(cancellationToken);
        return Success.Value;
    }
}
