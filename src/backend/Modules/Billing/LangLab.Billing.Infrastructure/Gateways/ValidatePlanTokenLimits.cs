using LangLab.Billing.Contracts;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

internal sealed class ValidatePlanTokenLimits : IValidateOptions<PlanTokenLimits>
{
    public ValidateOptionsResult Validate(string? name, PlanTokenLimits options) =>
        options.Pro > 0 && options.Ultra > options.Pro && options.Team > options.Ultra
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"{PlanTokenLimits.SectionName} must satisfy 0 < Pro < Ultra < Team.");
}
