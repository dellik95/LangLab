using LangLab.Billing.Application;
using LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;
using LangLab.Billing.Application.Features.Webhooks.ReconcileStripeEvent;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Infrastructure.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

public interface IPaymentProviderStrategy
{
    string ProviderName { get; }

    void ValidateOptions(BillingOptions options, ValidateOptionsResultBuilder errors);

    void RegisterServices(IServiceCollection services);
}

public interface IPaymentProviderStrategyResolver
{
    IReadOnlyList<IPaymentProviderStrategy> All { get; }

    IPaymentProviderStrategy? TryResolve(string? providerName);
}

public sealed class PaymentProviderStrategyResolver : IPaymentProviderStrategyResolver
{
    private readonly Dictionary<string, IPaymentProviderStrategy> _byName;

    public PaymentProviderStrategyResolver(IEnumerable<IPaymentProviderStrategy> strategies)
    {
        ArgumentNullException.ThrowIfNull(strategies);
        var list = strategies.ToArray();
        All = list;
        _byName = list.ToDictionary(s => s.ProviderName, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<IPaymentProviderStrategy> All { get; }

    public IPaymentProviderStrategy? TryResolve(string? providerName)
    {
        if (string.IsNullOrWhiteSpace(providerName))
        {
            return null;
        }

        return _byName.TryGetValue(providerName.Trim(), out var strategy) ? strategy : null;
    }
}

public sealed class DisabledPaymentProviderStrategy : IPaymentProviderStrategy
{
    public string ProviderName => BillingOptions.Disabled;

    public void ValidateOptions(BillingOptions options, ValidateOptionsResultBuilder errors)
    {
    }

    public void RegisterServices(IServiceCollection services)
    {
        services.AddSingleton<IPaymentGateway, DisabledPaymentGateway>();
    }
}

public sealed class StripePaymentProviderStrategy : IPaymentProviderStrategy
{
    public string ProviderName => BillingProviders.Stripe;

    public void ValidateOptions(BillingOptions options, ValidateOptionsResultBuilder errors)
    {
        if (string.IsNullOrWhiteSpace(options.Stripe.SecretKey))
            errors.AddError("Billing:Stripe:SecretKey is required.");
        if (string.IsNullOrWhiteSpace(options.Stripe.WebhookSecret))
            errors.AddError("Billing:Stripe:WebhookSecret is required.");
        if (options.Stripe.BillingAddressCollection is not ("auto" or "required"))
            errors.AddError("Billing:Stripe:BillingAddressCollection must be auto or required.");
    }

    public void RegisterServices(IServiceCollection services)
    {
        services.AddScoped<IPaymentGateway, StripePaymentGateway>();
        services.AddScoped<IStripeEventSource, StripePaymentGateway>();
        services.AddScoped<ReconcileStripeEventCommandHandler>();
        services.AddHostedService<WebhookReconciliationWorker>();
    }
}
