using LangLab.Billing.Domain.Constants;

namespace LangLab.Billing.Infrastructure.Gateways;

public sealed class BillingOptions
{
    public const string SectionName = "Billing";
    public string Provider { get; init; } = BillingProviders.Stripe;
    public StripeGatewayOptions Stripe { get; init; } = new();
}
