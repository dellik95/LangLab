namespace LangLab.Ai.Application.Common.Abstractions;

/// <summary>
/// Reports whether the active AI inference provider is configured and currently reachable.
/// </summary>
public interface IAiAvailabilityChecker
{
    Task<bool> IsProviderAvailableAsync(CancellationToken cancellationToken = default);
    void InvalidateCache();
}
