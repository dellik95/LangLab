using LangLab.Billing.Domain.Constants;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

internal sealed class ValidateBillingOptions : IValidateOptions<BillingOptions>
{
    public ValidateOptionsResult Validate(string? name, BillingOptions options)
    {
        if (!System.Net.Mail.MailAddress.TryCreate(options.TeamContactEmail, out _))
            return ValidateOptionsResult.Fail("Billing:TeamContactEmail is invalid.");
        if (string.Equals(options.Provider, BillingOptions.Disabled, StringComparison.OrdinalIgnoreCase))
            return ValidateOptionsResult.Success;
        if (!string.Equals(options.Provider, BillingProviders.Stripe, StringComparison.OrdinalIgnoreCase))
            return ValidateOptionsResult.Fail("Billing:Provider must select Stripe or Disabled.");

        var errors = new ValidateOptionsResultBuilder();
        if (string.IsNullOrWhiteSpace(options.Stripe.SecretKey))
            errors.AddError("Billing:Stripe:SecretKey is required.");
        if (string.IsNullOrWhiteSpace(options.Stripe.WebhookSecret))
            errors.AddError("Billing:Stripe:WebhookSecret is required.");
        if (options.Stripe.BillingAddressCollection is not ("auto" or "required"))
            errors.AddError("Billing:Stripe:BillingAddressCollection must be auto or required.");
        return errors.Build();
    }
}
