using LangLab.Billing.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Features.Reporting.GetPlans;

public sealed class GetPlansQueryHandler(PlanTokenLimits limits, TranslationLimits translations, IBillingReports repository)
{
    public async Task<IReadOnlyList<BillingPlanDto>> HandleAsync(CancellationToken cancellationToken = default)
    {
        var plans = await repository.GetActivePlansAsync(cancellationToken);
        return plans.Select(plan => MapPlan(plan, limits, translations)).ToArray();
    }
}
