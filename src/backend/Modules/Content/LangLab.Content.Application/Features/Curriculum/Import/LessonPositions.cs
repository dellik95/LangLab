using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Import;

internal sealed class LessonPositions(IReadOnlyList<Lesson> lessons)
{
    private readonly Dictionary<Guid, (Guid Module, int Position)> occupied = lessons
        .Where(l => l.Status != PublicationStatus.Archived)
        .ToDictionary(l => l.Id, l => (l.ModuleId, l.Position));

    private readonly HashSet<Guid> changedModules = [];

    public void Archive(Lesson lesson)
    {
        if (occupied.Remove(lesson.Id)) changedModules.Add(lesson.ModuleId);
    }

    public void Assign(Guid id, Guid moduleId, int position)
    {
        if (occupied.TryGetValue(id, out var previous))
        {
            if (previous == (moduleId, position)) return;
            changedModules.Add(previous.Module);
        }
        occupied[id] = (moduleId, position);
        changedModules.Add(moduleId);
    }

    public void ValidateAndRecord(IReadOnlyList<CourseModule> existing, ContentImportPlan plan)
    {
        // Check the final order, allowing swaps but protecting slots held by omitted or edited lessons.
        if (occupied.Values.Where(p => changedModules.Contains(p.Module)).GroupBy(p => p).Any(g => g.Count() > 1))
            throw new InvalidDataException("Lesson position belongs to an omitted or manually edited lesson.");

        foreach (var module in existing.Where(m => changedModules.Contains(m.Id)))
            plan.Add(_ => { module.RecordLessonOrderChange(); return Task.CompletedTask; });
    }
}
