using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Billing.Contracts;

public sealed class PlanTokenLimits
{
    public const string SectionName = "Billing:MonthlyTokensPerAgent";
    public int Pro { get; init; }
    public int Ultra { get; init; }
    public int Team { get; init; }

    public int MonthlyTokensPerAgent(string planCode) => PlanCodes.Normalize(planCode) switch
    {
        PlanCodes.Pro => Pro,
        PlanCodes.Ultra => Ultra,
        PlanCodes.Team => Team,
        _ => 0
    };
}
