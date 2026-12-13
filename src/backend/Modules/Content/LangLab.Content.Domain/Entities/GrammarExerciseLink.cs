using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class GrammarExerciseLink : Entity<Guid>
{
    private GrammarExerciseLink() { }

    public Guid GrammarTopicId { get; private set; }
    public Guid ExerciseId { get; private set; }
    public int Position { get; private set; } = 1;

    public static GrammarExerciseLink Create(Guid grammarTopicId, Guid exerciseId, int position) => new()
    {
        Id = Guid.CreateVersion7(),
        GrammarTopicId = grammarTopicId,
        ExerciseId = exerciseId,
        Position = Math.Max(1, position)
    };
}

// --- Achievements & Daily Challenges (#33 [G04]) ---
