using LangLab.Speech.Application.Features.Synthesis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace LangLab.Speech.Infrastructure.Providers;

public sealed class SpeechAudioProvider : ISpeechAudioProvider
{
    public const string HttpClientName = "LangLabSpeechTts";
    private readonly ISpeechProviderStrategyResolver _strategyResolver;

    [ActivatorUtilitiesConstructor]
    public SpeechAudioProvider(ISpeechProviderStrategyResolver strategyResolver)
    {
        _strategyResolver = strategyResolver;
    }

    public SpeechAudioProvider(IHttpClientFactory httpClientFactory, ILogger<SpeechAudioProvider> logger)
        : this(CreateDefaultResolver(httpClientFactory))
    {
        _ = logger;
    }

    public Task<byte[]> GenerateAsync(
        SpeechOptions opts,
        string locale,
        string voice,
        string text,
        CancellationToken ct)
    {
        var strategy = _strategyResolver.TryResolve(opts.Provider);
        return strategy is null
            ? Task.FromResult(Array.Empty<byte>())
            : strategy.SynthesizeAsync(opts, locale, voice, text, ct);
    }

    internal static ISpeechProviderStrategyResolver CreateDefaultResolver(IHttpClientFactory httpClientFactory) =>
        new SpeechProviderStrategyResolver([
            new DisabledSpeechProviderStrategy(),
            new OpenAiCompatibleSpeechProviderStrategy(httpClientFactory, NullLogger<OpenAiCompatibleSpeechProviderStrategy>.Instance),
            new AzureSpeechProviderStrategy(httpClientFactory, NullLogger<AzureSpeechProviderStrategy>.Instance)
        ]);
}
