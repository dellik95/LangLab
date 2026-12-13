using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class LessonExercise : Entity<Guid>
{
    private LessonExercise() { }

    public Guid LessonId { get; private set; }
    public Guid ExerciseId { get; private set; }
    public int Position { get; private set; } = 1;

    public static LessonExercise Create(Guid lessonId, Guid exerciseId, int position) => new()
    {
        Id = Guid.CreateVersion7(),
        LessonId = lessonId,
        ExerciseId = exerciseId,
        Position = Math.Max(1, position)
    };
}
