using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class ReorderLessonsCommandHandler(ILessonEditor repository)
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

        if (request.ExpectedVersions is { } versions &&
            lessons.Any(l => !versions.TryGetValue(l.Id, out var version) || version != l.Version))
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.LessonVersionConflict, "Lesson order has changed.");

        var byId = lessons.ToDictionary(l => l.Id);
        if (!lessons.Select(l => l.Id).SequenceEqual(request.OrderedLessonIds))
            moduleCtx.Value.Module.RecordLessonOrderChange();
        for (var i = 0; i < request.OrderedLessonIds.Count; i++)
        {
            var lesson = byId[request.OrderedLessonIds[i]];
            if (lesson.Position != i + 1) lesson.MoveByEditor(moduleId, i + 1);
        }

        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return request.OrderedLessonIds.Select(id => MapLesson(byId[id])).ToArray();
    }
}
