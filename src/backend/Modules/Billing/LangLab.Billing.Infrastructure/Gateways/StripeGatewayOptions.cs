using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Application;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

public sealed class StripeGatewayOptions
{
    public string? SecretKey { get; init; }
    public string? WebhookSecret { get; init; }
    public bool AutomaticTaxEnabled { get; init; }
}
