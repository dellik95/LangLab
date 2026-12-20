using LangLab.Billing.Domain.Constants;

namespace LangLab.Billing.Infrastructure.Gateways;

public sealed class BillingOptions
{
    public const string SectionName = "Billing";
    public string TeamContactEmail { get; init; } = "teams@langlab.eu";
    public string Provider { get; init; } = Disabled;
    public const string Disabled = "Disabled";
    public StripeGatewayOptions Stripe { get; init; } = new();
}
