using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class ExerciseOption : Entity<Guid>
{
    private ExerciseOption() { }

    public Guid ExerciseId { get; private set; }
    public string Text { get; private set; } = string.Empty;
    public int Position { get; private set; } = 1;

    public static ExerciseOption Create(Guid exerciseId, string text, int position) => new()
    {
        Id = Guid.CreateVersion7(),
        ExerciseId = exerciseId,
        Text = text.Trim(),
        Position = Math.Max(1, position)
    };
}
