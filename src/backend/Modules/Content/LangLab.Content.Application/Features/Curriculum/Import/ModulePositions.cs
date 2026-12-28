using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.Import;

internal sealed class ModulePositions
{
    private readonly Dictionary<int, CourseModule> occupied;
    private readonly HashSet<int> targets = [];
    private readonly HashSet<int> reserved;
    private int next = ContentLimits.InitialPosition;

    public ModulePositions(IReadOnlyList<CourseModule> existing, IReadOnlyList<ImportedModuleInput> requested)
    {
        occupied = existing.ToDictionary(m => m.Position);
        foreach (var item in requested)
            if (item.Position < ContentLimits.InitialPosition || !targets.Add(item.Position))
                throw new InvalidDataException($"Invalid or duplicate module position for '{item.SourceKey}'.");
        reserved = [.. occupied.Keys, .. targets];
    }

    public int Allocate()
    {
        while (!reserved.Add(next)) next = checked(next + 1);
        return next;
    }

    public int Vacate(CourseModule module)
    {
        occupied.Remove(module.Position);
        return Allocate();
    }

    public void Validate()
    {
        // A missing module in a partial package still owns its position.
        if (occupied.Values.Any(m => targets.Contains(m.Position) && !retained.Contains(m.Id)))
            throw new InvalidDataException("Module position belongs to an omitted or manually edited module.");
    }

    private readonly HashSet<Guid> retained = [];
    public void Retain(CourseModule module) => retained.Add(module.Id);
}
