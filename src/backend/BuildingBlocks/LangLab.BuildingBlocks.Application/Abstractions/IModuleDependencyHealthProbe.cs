namespace LangLab.BuildingBlocks.Application.Abstractions;

public sealed record ModuleDependencyHealth(
    string Name,
    string Status,
    long LatencyMs,
    string? Detail);

/// <summary>
/// Allows each module to report health status for its external integrations
/// without exposing module-internal options or infrastructure types to Host.
/// </summary>
public interface IModuleDependencyHealthProbe
{
    Task<IReadOnlyList<ModuleDependencyHealth>> ProbeAsync(CancellationToken ct);
}
