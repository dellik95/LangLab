using LangLab.Translation.Domain.Entities;

namespace LangLab.Translation.Application.Features.Translation;

public record TranslationProviderConfiguration
{
    public required string Name { get; init; }
    public bool Enabled { get; init; } = true;
    public bool AllowFallback { get; init; } = true;
    public string Endpoint { get; init; } = "";
    public int Priority { get; init; }
    public int TimeoutSeconds { get; init; } = 15;
    public int RetryCount { get; init; }
    public int RequestsPerMinute { get; init; }
    public int CircuitFailures { get; init; } = 5;
    public int CircuitSeconds { get; init; } = 30;
    public string Languages { get; init; } = "uk,en,es";
    public string Region { get; init; } = "";
    public long MonthlyCharacterLimit { get; init; }
    public decimal PricePerMillion { get; init; }
    public Guid PolicyRevision { get; init; }
    public DateTimeOffset? UpdatedAtUtc { get; init; }

    public static TranslationProviderConfiguration From(TranslationProviderSettings settings) => new()
    {
        Name = settings.Name,
        Enabled = settings.Enabled,
        AllowFallback = settings.AllowFallback,
        Endpoint = settings.Endpoint,
        Priority = settings.Priority,
        TimeoutSeconds = settings.TimeoutSeconds,
        RetryCount = settings.RetryCount,
        RequestsPerMinute = settings.RequestsPerMinute,
        CircuitFailures = settings.CircuitFailures,
        CircuitSeconds = settings.CircuitSeconds,
        Languages = settings.Languages,
        Region = settings.Region,
        MonthlyCharacterLimit = settings.MonthlyCharacterLimit,
        PricePerMillion = settings.PricePerMillion,
        PolicyRevision = settings.PolicyRevision,
        UpdatedAtUtc = settings.UpdatedAtUtc
    };

    public bool SettingsEqual(TranslationProviderConfiguration other) =>
        Name == other.Name && Enabled == other.Enabled && AllowFallback == other.AllowFallback &&
        Endpoint == other.Endpoint && Priority == other.Priority && TimeoutSeconds == other.TimeoutSeconds &&
        RetryCount == other.RetryCount && RequestsPerMinute == other.RequestsPerMinute &&
        CircuitFailures == other.CircuitFailures && CircuitSeconds == other.CircuitSeconds &&
        Languages == other.Languages && Region == other.Region &&
        MonthlyCharacterLimit == other.MonthlyCharacterLimit && PricePerMillion == other.PricePerMillion;
}

public sealed record TranslationProviderUpdate : TranslationProviderConfiguration
{
    // Old clients submit the flat configuration. New editors also supply their unmodified baseline.
    public TranslationProviderConfiguration? Original { get; init; }
}
