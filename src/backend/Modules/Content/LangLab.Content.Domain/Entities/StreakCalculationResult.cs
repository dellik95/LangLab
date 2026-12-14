using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Domain.Entities;

public sealed record StreakCalculationResult(
    int CurrentStreak,
    int LongestStreak,
    DateOnly LastActivityLocalDate,
    int StreakFreezes);
