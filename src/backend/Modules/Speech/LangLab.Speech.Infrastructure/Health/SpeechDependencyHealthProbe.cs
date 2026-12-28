using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Speech.Application.Features.Synthesis;
using LangLab.Speech.Infrastructure.Providers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LangLab.Speech.Infrastructure.Health;

public sealed class SpeechDependencyHealthProbe : IModuleDependencyHealthProbe
{
    public const string SpeechName = "Speech";
    private readonly IOptions<SpeechOptions> _speech;
    private readonly ISpeechProviderStrategyResolver _strategyResolver;

    [ActivatorUtilitiesConstructor]
    public SpeechDependencyHealthProbe(
        IOptions<SpeechOptions> speech,
        ISpeechProviderStrategyResolver strategyResolver)
    {
        _speech = speech;
        _strategyResolver = strategyResolver;
    }

    public SpeechDependencyHealthProbe(IOptions<SpeechOptions> speech)
        : this(speech, SpeechAudioProvider.CreateDefaultResolver(NullHttpClientFactory.Instance))
    {
    }

    public async Task<IReadOnlyList<ModuleDependencyHealth>> ProbeAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var voice = _speech.Value;
        var strategy = _strategyResolver.TryResolve(voice.Provider);
        var synthesis = strategy is null
            ? new ModuleDependencyHealth(SpeechName, HealthStatusValues.Unconfigured, 0, "Configuration incomplete")
            : await strategy.ProbeHealthAsync(voice, SpeechName, ct);
        return [synthesis];
    }

    private sealed class NullHttpClientFactory : IHttpClientFactory
    {
        public static readonly NullHttpClientFactory Instance = new();
        public HttpClient CreateClient(string name) => new();
    }
}
