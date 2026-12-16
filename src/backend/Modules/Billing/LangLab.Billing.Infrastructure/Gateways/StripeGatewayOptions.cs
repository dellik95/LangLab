namespace LangLab.Billing.Infrastructure.Gateways;

public sealed class StripeGatewayOptions
{
    public string? SecretKey { get; init; }
    public string? PublishableKey { get; init; }
    public string? WebhookSecret { get; init; }

    /// <summary>
    /// Optional Stripe Payment Method Configuration ID (pmc_...).
    /// Leave null/empty to automatically use the default Payment Method Configuration
    /// managed in Stripe Dashboard (Card, Apple Pay, Google Pay, Link, SEPA, BLIK, etc.).
    /// </summary>
    public string? PaymentMethodConfigurationId { get; init; }

    /// <summary>
    /// Controls address fields shown on Stripe Checkout.
    /// "auto" asks only for fields strictly required by the chosen payment method (minimal UX).
    /// </summary>
    public string BillingAddressCollection { get; init; } = "auto";

    /// <summary>
    /// Allows coupons/promotion codes configured in Stripe Dashboard to be redeemed on Checkout.
    /// </summary>
    public bool AllowPromotionCodes { get; init; } = true;

    /// <summary>
    /// Enables Stripe Tax automatic calculation (requires Stripe Tax head office setup in Dashboard).
    /// </summary>
    public bool AutomaticTaxEnabled { get; init; }

    /// <summary>
    /// Enables optional B2B Tax ID / VAT input directly on Stripe Checkout (off by default for minimal B2C UX).
    /// </summary>
    public bool TaxIdCollectionEnabled { get; init; }

    /// <summary>
    /// Enables phone number collection on Stripe Checkout (off by default for minimal UX).
    /// </summary>
    public bool PhoneNumberCollectionEnabled { get; init; }

    /// <summary>
    /// Shows Stripe's native Terms of Service / consent checkbox on Checkout (requires Terms URL in Stripe Dashboard).
    /// </summary>
    public bool RequireTermsOfServiceConsent { get; init; }
}
