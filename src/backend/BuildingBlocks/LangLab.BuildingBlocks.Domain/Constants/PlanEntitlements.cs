namespace LangLab.BuildingBlocks.Domain.Constants;

public static class PlanCodes
{
    public const string Free = "free";
    public const string Premium = "premium";
    public const string Team = "team";

    public static string Normalize(string? planCode) =>
        (planCode ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            Premium => Premium,
            Team => Team,
            _ => Free
        };

    public static bool IsValid(string? planCode) =>
        (planCode ?? string.Empty).Trim().ToLowerInvariant() is Free or Premium or Team;

    public static string GetDisplayName(string planCode) =>
        Normalize(planCode) switch
        {
            Premium => "Premium",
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
        var isPremiumOrHigher = isAdministrator || normalized is PlanCodes.Premium or PlanCodes.Team;
        var isTeam = isAdministrator || normalized == PlanCodes.Team;

        return new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
        {
            [EntitlementKeys.CoursesAllLevels] = isPremiumOrHigher,
            [EntitlementKeys.PracticeUnlimited] = isPremiumOrHigher,
            [EntitlementKeys.VocabTapTranslate] = isPremiumOrHigher,
            [EntitlementKeys.SrsFlashcards] = isPremiumOrHigher,
            [EntitlementKeys.AiTranslator] = isPremiumOrHigher,
            [EntitlementKeys.AiTutor] = isPremiumOrHigher,
            [EntitlementKeys.AiExerciseGenerator] = isPremiumOrHigher,
            [EntitlementKeys.AiRoleplay] = isPremiumOrHigher,
            [EntitlementKeys.AiWritingReview] = isPremiumOrHigher,
            [EntitlementKeys.AiPronunciation] = isPremiumOrHigher,
            [EntitlementKeys.AnalyticsAdvanced] = isPremiumOrHigher,
            [EntitlementKeys.MobileOffline] = isPremiumOrHigher,
            [EntitlementKeys.TeamManage] = isTeam
        };
    }

    public static string GetRequiredPlanDisplayName(string entitlementKey) =>
        string.Equals(entitlementKey, EntitlementKeys.TeamManage, StringComparison.OrdinalIgnoreCase)
            ? PlanCodes.GetDisplayName(PlanCodes.Team)
            : PlanCodes.GetDisplayName(PlanCodes.Premium);
}
