using LangLab.Translation.Application.Features.Translation;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Translation.Infrastructure.Translation;

public sealed class TranslationEndpoints : ITranslationEndpointPolicy
{
    private static readonly ITranslationProviderPolicyStrategy[] DefaultPolicies =
    [
        new AzureTranslationEndpointPolicy(),
        new GoogleTranslationEndpointPolicy()
    ];

    private static readonly Dictionary<string, ITranslationProviderPolicyStrategy> DefaultByName =
        DefaultPolicies.ToDictionary(p => p.ProviderName, StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, ITranslationProviderPolicyStrategy> _policies;

    [ActivatorUtilitiesConstructor]
    public TranslationEndpoints(IEnumerable<ITranslationProviderPolicyStrategy> policies)
    {
        ArgumentNullException.ThrowIfNull(policies);
        _policies = policies.ToDictionary(p => p.ProviderName, StringComparer.OrdinalIgnoreCase);
    }

    public TranslationEndpoints()
        : this(DefaultPolicies)
    {
    }

    public bool IsAllowed(string provider, string? endpoint, string? region = null) =>
        MatchesCore(_policies, provider, endpoint) && RegionAllowedCore(_policies, provider, region);

    internal static bool RegionAllowed(string provider, string? region) =>
        RegionAllowedCore(DefaultByName, provider, region);

    internal static bool Matches(string provider, string? endpoint) =>
        MatchesCore(DefaultByName, provider, endpoint);

    public static string Resolve(string provider, string endpoint) =>
        MatchesCore(DefaultByName, provider, endpoint) && DefaultByName.TryGetValue(provider, out var policy)
            ? policy.AllowedOrigin
            : throw new InvalidOperationException("Unsupported translation endpoint.");

    private static bool RegionAllowedCore(
        IReadOnlyDictionary<string, ITranslationProviderPolicyStrategy> policies,
        string provider,
        string? region) =>
        string.IsNullOrEmpty(region)
        || (policies.TryGetValue(provider, out var policy) && policy.IsRegionAllowed(region));

    private static bool MatchesCore(
        IReadOnlyDictionary<string, ITranslationProviderPolicyStrategy> policies,
        string provider,
        string? endpoint) =>
        endpoint == ""
        || (policies.TryGetValue(provider, out var policy) && policy.AllowedOrigin == endpoint);
}
