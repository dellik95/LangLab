using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Speech.Application.Features.Synthesis;
using Microsoft.Extensions.Options;

namespace LangLab.Speech.Infrastructure.Providers;

public interface ISpeechProviderStrategy
{
    SpeechProviderKind ProviderKind { get; }

    bool IsConfigured(SpeechOptions options);

    void Validate(SpeechOptions options, ValidateOptionsResultBuilder errors);

    Task<byte[]> SynthesizeAsync(
        SpeechOptions options,
        string locale,
        string voice,
        string text,
        CancellationToken cancellationToken);

    Task<ModuleDependencyHealth> ProbeHealthAsync(
        SpeechOptions options,
        string dependencyName,
        CancellationToken cancellationToken);
}

public interface ISpeechProviderStrategyResolver
{
    ISpeechProviderStrategy? TryResolve(SpeechProviderKind providerKind);
}

public sealed class SpeechProviderStrategyResolver : ISpeechProviderStrategyResolver
{
    private readonly Dictionary<SpeechProviderKind, ISpeechProviderStrategy> _byKind;

    public SpeechProviderStrategyResolver(IEnumerable<ISpeechProviderStrategy> strategies)
    {
        ArgumentNullException.ThrowIfNull(strategies);
        _byKind = strategies.ToDictionary(s => s.ProviderKind);
    }

    public ISpeechProviderStrategy? TryResolve(SpeechProviderKind providerKind) =>
        _byKind.TryGetValue(providerKind, out var strategy) ? strategy : null;
}
