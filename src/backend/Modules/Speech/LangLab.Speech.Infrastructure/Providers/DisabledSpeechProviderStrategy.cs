using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Speech.Application.Features.Synthesis;
using Microsoft.Extensions.Options;

namespace LangLab.Speech.Infrastructure.Providers;

public sealed class DisabledSpeechProviderStrategy : ISpeechProviderStrategy
{
    public SpeechProviderKind ProviderKind => SpeechProviderKind.Disabled;

    public bool IsConfigured(SpeechOptions options) => false;

    public void Validate(SpeechOptions options, ValidateOptionsResultBuilder errors)
    {
    }

    public Task<byte[]> SynthesizeAsync(
        SpeechOptions options,
        string locale,
        string voice,
        string text,
        CancellationToken cancellationToken) =>
        Task.FromResult(Array.Empty<byte>());

    public Task<ModuleDependencyHealth> ProbeHealthAsync(
        SpeechOptions options,
        string dependencyName,
        CancellationToken cancellationToken) =>
        Task.FromResult(new ModuleDependencyHealth(dependencyName, HealthStatusValues.Disabled, 0, "Integration disabled"));
}
