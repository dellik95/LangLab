using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.AdminCourses;

public sealed record CreateModuleRequest(string Title, string Summary);

public sealed record UpdateModuleRequest(
    string Title,
    string Summary,
    PublicationStatus Status,
    int ExpectedVersion);

public sealed record ReorderModulesRequest(IReadOnlyList<Guid> OrderedModuleIds);

public sealed class AdminModulesHandler(IAdminContentRepository repository)
{
    public const int ReorderTempOffset = 100_000;

    public async Task<Outcome<AdminModuleDetailDto>> CreateAsync(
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

    public async Task<Outcome<AdminModuleDetailDto>> UpdateAsync(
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

    public async Task<Outcome<IReadOnlyList<AdminModuleDetailDto>>> ReorderAsync(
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

    public async Task<CommandOutcome> DeleteAsync(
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

        var remaining = await repository.GetCourseModulesOrderedAsync(courseId, cancellationToken);
        if (remaining.Count > 0)
        {
            await repository.ReorderModulesAsync(remaining, cancellationToken);
        }

        await repository.InvalidateCatalogCacheAsync(cancellationToken);
        return Success.Value;
    }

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
