using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class RewardRuleVersion : Entity<Guid>
{
    private RewardRuleVersion() { }

    public int Version { get; private set; } = 1;
    public int LessonCompletedXp { get; private set; } = 20;
    public int PracticeCompletedXp { get; private set; } = 15;
    public int SrsSessionCompletedXp { get; private set; } = 10;
    public int DailyGoalBonusXp { get; private set; } = 10;
    public string Notes { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static RewardRuleVersion Create(
        int version,
        int lessonXp,
        int practiceXp,
        int srsXp,
        int dailyGoalBonusXp,
        string notes,
        DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        Version = Math.Max(1, version),
        LessonCompletedXp = Math.Max(0, lessonXp),
        PracticeCompletedXp = Math.Max(0, practiceXp),
        SrsSessionCompletedXp = Math.Max(0, srsXp),
        DailyGoalBonusXp = Math.Max(0, dailyGoalBonusXp),
        Notes = (notes ?? string.Empty).Trim(),
        IsActive = true,
        CreatedAtUtc = nowUtc
    };

    public void Deactivate() => IsActive = false;
}

// --- Persistent Adaptive Placement Test (#37 [V04]) ---
