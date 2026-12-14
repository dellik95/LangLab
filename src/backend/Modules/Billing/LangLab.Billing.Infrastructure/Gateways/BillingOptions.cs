using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Application;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

public sealed class BillingOptions
{
    public const string SectionName = "Billing";
    public string Provider { get; init; } = "Stripe";
    public bool AllowDevPayments { get; init; } = false;
    public StripeGatewayOptions Stripe { get; init; } = new();
}
