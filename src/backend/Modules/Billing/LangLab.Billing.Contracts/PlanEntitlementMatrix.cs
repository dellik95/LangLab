using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Billing.Contracts;

public static class PlanEntitlementMatrix
{
    public static IReadOnlyDictionary<string, bool> ResolveEntitlements(string? planCode, bool isAdministrator = false)
    {
        var normalized = PlanCodes.Normalize(planCode);
        var isPaid = isAdministrator || normalized != PlanCodes.Free;
        var isTeam = isAdministrator || normalized == PlanCodes.Team;

        return new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
        {
            [EntitlementKeys.CoursesAllLevels] = true,
            [EntitlementKeys.PracticeUnlimited] = true,
            [EntitlementKeys.VocabTapTranslate] = true,
            [EntitlementKeys.SrsFlashcards] = true,
            [EntitlementKeys.SpeechNeuralTts] = isPaid,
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
