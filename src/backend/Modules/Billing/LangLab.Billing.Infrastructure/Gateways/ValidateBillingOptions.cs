using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

internal sealed class ValidateBillingOptions(IPaymentProviderStrategyResolver strategyResolver)
    : IValidateOptions<BillingOptions>
{
    public ValidateOptionsResult Validate(string? name, BillingOptions options)
    {
        if (!System.Net.Mail.MailAddress.TryCreate(options.TeamContactEmail, out _))
            return ValidateOptionsResult.Fail("Billing:TeamContactEmail is invalid.");

        var strategy = strategyResolver.TryResolve(options.Provider);
        if (strategy is null)
        {
            var supported = string.Join(" or ", strategyResolver.All.Select(s => s.ProviderName));
            return ValidateOptionsResult.Fail($"Billing:Provider must select {supported}.");
        }

        var errors = new ValidateOptionsResultBuilder();
        strategy.ValidateOptions(options, errors);
        return errors.Build();
    }
}
