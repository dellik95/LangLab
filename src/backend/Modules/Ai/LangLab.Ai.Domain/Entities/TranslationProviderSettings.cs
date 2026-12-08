namespace LangLab.Ai.Domain.Entities;

public sealed class TranslationProviderSettings
{
    public required string Name { get; init; }
    public bool Enabled { get; set; } = true;
    public bool AllowFallback { get; set; } = true;
    public string Endpoint { get; set; } = "";
    public int Priority { get; set; }
    public int TimeoutSeconds { get; set; } = 15;
    public int RetryCount { get; set; }
    public int RequestsPerMinute { get; set; }
    public int CircuitFailures { get; set; } = 5;
    public int CircuitSeconds { get; set; } = 30;
    public string Languages { get; set; } = "uk,en,es";
    public string Region { get; set; } = "";
    public long MonthlyCharacterLimit { get; set; }
    public decimal PricePerMillion { get; set; }
}

public sealed class TranslationAttempt
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Provider { get; init; }
    public DateTimeOffset StartedAtUtc { get; init; }
    public int Characters { get; init; }
    public string Status { get; set; } = "pending";
    public decimal CostUsd { get; set; }
    public int DurationMs { get; set; }
}

public static class TranslationEndpoints
{
    // Exact EU service origins prevent credential forwarding to arbitrary hosts.
    private static readonly Dictionary<string, string> Origins = new()
    {
        ["Azure"] = "https://api-eur.cognitive.microsofttranslator.com",
        ["Google"] = "https://translate-eu.googleapis.com"
    };

    public static bool IsAllowed(string provider, string? endpoint) => endpoint == "" ||
        Origins.TryGetValue(provider, out var origin) && origin == endpoint;

    public static string Resolve(string provider, string endpoint) => IsAllowed(provider, endpoint)
        ? Origins[provider] : throw new InvalidOperationException("Unsupported translation endpoint.");
}
