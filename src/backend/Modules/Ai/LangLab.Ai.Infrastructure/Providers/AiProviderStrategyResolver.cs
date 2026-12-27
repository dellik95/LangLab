namespace LangLab.Ai.Infrastructure.Providers;

public sealed class AiProviderStrategyResolver : IAiProviderStrategyResolver
{
    private readonly Dictionary<string, IAiProviderStrategy> _byName;

    public AiProviderStrategyResolver(IEnumerable<IAiProviderStrategy> strategies)
    {
        ArgumentNullException.ThrowIfNull(strategies);
        var ordered = strategies
            .OrderBy(s => s.DisplayOrder)
            .ThenBy(s => s.ProviderName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        All = ordered;
        _byName = ordered.ToDictionary(s => s.ProviderName, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<IAiProviderStrategy> All { get; }

    public IAiProviderStrategy? TryResolve(string? providerName)
    {
        if (string.IsNullOrWhiteSpace(providerName))
        {
            return null;
        }

        return _byName.TryGetValue(providerName.Trim(), out var strategy) ? strategy : null;
    }

    public IAiProviderStrategy ResolveRequired(string providerName) =>
        TryResolve(providerName)
        ?? throw new InvalidOperationException($"Unsupported AI provider '{providerName}'.");
}
