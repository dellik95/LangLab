namespace LangLab.Identity.Contracts;

/// <summary>
/// Public onboarding defaults exposed to other modules without exposing Identity.Domain internals.
/// </summary>
public static class IdentityOnboardingDefaults
{
    public const int DefaultDailyGoalPoints = 50;
    public static IReadOnlyList<int> AllowedDailyGoalPoints { get; } = [30, 50, 100, 150, 200];
    public static IReadOnlyList<string> SuggestedGoals { get; } = ["travel", "work", "study", "relocation", "culture"];
    public static IReadOnlyList<string> SuggestedInterests { get; } = ["food", "cinema", "tech", "travel", "daily-life", "business"];
}
