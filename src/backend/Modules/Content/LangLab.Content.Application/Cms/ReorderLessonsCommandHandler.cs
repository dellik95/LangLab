using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Cms;

public sealed class ReorderLessonsCommandHandler(ICmsRepository repository)
{
    public async Task<Outcome<IReadOnlyList<LessonCmsDetailDto>>> HandleAsync(
        Guid moduleId,
        ReorderLessonsRequest request,
        CancellationToken cancellationToken = default)
    {
        var moduleCtx = await repository.FindModuleWithCourseAsync(moduleId, cancellationToken);
        if (moduleCtx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ModuleNotFound, "Module not found.");
        }

        var lessons = await repository.GetModuleLessonsOrderedAsync(moduleId, cancellationToken);
        if (request.OrderedLessonIds.Count != lessons.Count
            || !lessons.Select(l => l.Id).ToHashSet().SetEquals(request.OrderedLessonIds))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "orderedLessonIds",
                "Ordered lesson IDs must match all lessons in the module.");
        }

        var byId = lessons.ToDictionary(l => l.Id);
        for (var i = 0; i < request.OrderedLessonIds.Count; i++)
        {
            byId[request.OrderedLessonIds[i]].SetPosition(i + 1);
        }

        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return request.OrderedLessonIds.Select(id => MapLesson(byId[id])).ToArray();
    }
}
