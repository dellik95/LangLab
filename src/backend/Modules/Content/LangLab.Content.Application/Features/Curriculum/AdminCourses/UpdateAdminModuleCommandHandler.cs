using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.AdminCourses.AdminModulesRules;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class UpdateAdminModuleCommandHandler(IAdminContentRepository repository)
{
    public async Task<Outcome<AdminModuleDetailDto>> HandleAsync(
        Guid moduleId,
        UpdateModuleRequest request,
        CancellationToken cancellationToken = default)
    {
        var module = await repository.FindModuleWithLessonsAsync(moduleId, cancellationToken);
        if (module is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ModuleNotFound, "Module not found.");
        }

        var outcome = module.Update(request.Title, request.Summary, request.Status, request.ExpectedVersion);
        if (outcome.Value is DomainFailure failure)
        {
            return failure;
        }

        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapModule(module);
    }
}
