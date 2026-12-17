namespace LangLab.BuildingBlocks.Domain.Constants;

public static class PlanCodes
{
    public const string Free = "free";
    public const string Pro = "pro";
    public const string Ultra = "ultra";
    public const string Team = "team";

    // Previous checkout requests, subscriptions, grants and signed events keep their original code.
    public const string LegacyPremium = "premium";

    public static string Normalize(string? planCode) =>
        planCode?.Trim().ToLowerInvariant() switch
        {
            LegacyPremium or Pro => Pro,
            Ultra => Ultra,
            Team => Team,
            _ => Free
        };

    public static bool IsValid(string? planCode) =>
        planCode?.Trim().ToLowerInvariant() is Free or LegacyPremium or Pro or Ultra or Team;

    public static string Highest(string? first, string? second)
    {
        var left = Normalize(first);
        var right = Normalize(second);
        return (left, right) switch
        {
            (Team, _) or (_, Team) => Team,
            (Ultra, _) or (_, Ultra) => Ultra,
            (Pro, _) or (_, Pro) => Pro,
            _ => Free
        };
    }

    public static string GetDisplayName(string planCode) =>
        Normalize(planCode) switch
        {
            Pro => "Pro",
            Ultra => "Ultra",
            Team => "Team",
            _ => "Free"
        };
}

/// <summary>
/// Canonical feature entitlement keys matching docs/features/public/pricing-and-subscriptions.md (#50, #101).
/// Enforced on both server API endpoints (403 ENTITLEMENT_REQUIRED) and UI navigation/guards.
/// </summary>
public static class EntitlementKeys
{
    public const string CoursesAllLevels = "courses.all_levels";
    public const string PracticeUnlimited = "practice.unlimited";
    public const string VocabTapTranslate = "vocab.tap_translate";
    public const string SrsFlashcards = "srs.flashcards";
    public const string AiTranslator = "ai.translator";
    public const string AiTutor = "ai.tutor";
    public const string AiExerciseGenerator = "ai.exercise_generator";
    public const string AiRoleplay = "ai.roleplay";
    public const string AiWritingReview = "ai.writing_review";
    public const string AiPronunciation = "ai.pronunciation";
    public const string AnalyticsAdvanced = "analytics.advanced";
    public const string MobileOffline = "mobile.offline";
    public const string TeamManage = "team.manage";

    public const string EntitlementRequiredErrorCode = "ENTITLEMENT_REQUIRED";

    public static readonly IReadOnlyList<string> All =
    [
        CoursesAllLevels,
        PracticeUnlimited,
        VocabTapTranslate,
        SrsFlashcards,
        AiTranslator,
        AiTutor,
        AiExerciseGenerator,
        AiRoleplay,
        AiWritingReview,
        AiPronunciation,
        AnalyticsAdvanced,
        MobileOffline,
        TeamManage
    ];
}

public static class PlanEntitlementMatrix
{
    public static IReadOnlyDictionary<string, bool> ResolveEntitlements(string? planCode, bool isAdministrator = false)
    {
        var normalized = PlanCodes.Normalize(planCode);
        var isPaid = isAdministrator || normalized != PlanCodes.Free;
        var isTeam = isAdministrator || normalized == PlanCodes.Team;

        return new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
        {
            [EntitlementKeys.CoursesAllLevels] = isPaid,
            [EntitlementKeys.PracticeUnlimited] = isPaid,
            [EntitlementKeys.VocabTapTranslate] = isPaid,
            [EntitlementKeys.SrsFlashcards] = isPaid,
            [EntitlementKeys.AiTranslator] = isPaid,
            [EntitlementKeys.AiTutor] = isPaid,
            [EntitlementKeys.AiExerciseGenerator] = isPaid,
            [EntitlementKeys.AiRoleplay] = isPaid,
            [EntitlementKeys.AiWritingReview] = isPaid,
            [EntitlementKeys.AiPronunciation] = isPaid,
            [EntitlementKeys.AnalyticsAdvanced] = isPaid,
            [EntitlementKeys.MobileOffline] = isPaid,
            [EntitlementKeys.TeamManage] = isTeam
        };
    }

    public static string GetRequiredPlanDisplayName(string entitlementKey) =>
        string.Equals(entitlementKey, EntitlementKeys.TeamManage, StringComparison.OrdinalIgnoreCase)
            ? PlanCodes.GetDisplayName(PlanCodes.Team)
            : PlanCodes.GetDisplayName(PlanCodes.Pro);
}
