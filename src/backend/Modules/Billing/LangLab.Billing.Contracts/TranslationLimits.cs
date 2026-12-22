using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Billing.Contracts;

public sealed class TranslationLimits
{
    public const string SectionName = "Billing:MonthlyTranslationCharacters";
    public int Free { get; init; }
    public int Pro { get; init; }
    public int Ultra { get; init; }
    public int Team { get; init; }

    public int ForPlan(string planCode) => PlanCodes.Normalize(planCode) switch
    {
        PlanCodes.Pro => Pro,
        PlanCodes.Ultra => Ultra,
        PlanCodes.Team => Team,
        _ => Free
    };
}
