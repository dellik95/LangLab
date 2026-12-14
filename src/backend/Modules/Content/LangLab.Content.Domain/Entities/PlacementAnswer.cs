using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class PlacementAnswer : Entity<Guid>
{
    private PlacementAnswer() { }

    public Guid AttemptId { get; private set; }
    public string QuestionId { get; private set; } = string.Empty;
    public string LevelBand { get; private set; } = "A1";
    public string Skill { get; private set; } = "grammar";
    public int SelectedOptionIndex { get; private set; }
    public string? ResponseText { get; private set; }
    public bool IsCorrect { get; private set; }
    public DateTimeOffset AnsweredAtUtc { get; private set; }

    public static PlacementAnswer Create(
        Guid attemptId,
        string questionId,
        string levelBand,
        string skill,
        int selectedOptionIndex,
        bool isCorrect,
        DateTimeOffset nowUtc,
        string? responseText = null) => new()
    {
        Id = Guid.CreateVersion7(),
        AttemptId = attemptId,
        QuestionId = questionId.Trim(),
        LevelBand = levelBand.Trim().ToUpperInvariant(),
        Skill = skill.Trim().ToLowerInvariant(),
        SelectedOptionIndex = selectedOptionIndex,
        ResponseText = responseText,
        IsCorrect = isCorrect,
        AnsweredAtUtc = nowUtc
    };
}
