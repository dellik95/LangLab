using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Reporting;

public sealed class GetPlansQueryHandler(IBillingRepository repository)
{
    public async Task<IReadOnlyList<BillingPlanDto>> HandleAsync(CancellationToken cancellationToken = default)
    {
        var plans = await repository.GetActivePlansAsync(cancellationToken);
        return plans.Select(MapPlan).ToArray();
    }
}
