using LangLab.Speech.Application.Features.Synthesis;
using LangLab.Speech.Domain.Entities;
using Xunit;

namespace LangLab.Speech.Tests;

public sealed class SpeechSynthesisUnitTests
{
    [Fact]
    public void ComputeContentHash_IsDeterministicAndProviderScoped()
    {
        var h1 = SpeechSynthesisService.ComputeContentHash("OpenAiCompatible", "es-ES", "voice-a", "Hola");
        var h2 = SpeechSynthesisService.ComputeContentHash("OpenAiCompatible", "ES-ES", "VOICE-A", "Hola");
        var h3 = SpeechSynthesisService.ComputeContentHash("AzureSpeech", "es-ES", "voice-a", "Hola");

        Assert.Equal(h1, h2);
        Assert.NotEqual(h1, h3);
    }

    [Fact]
    public void SpeechAudioAsset_RecordBlob_ClearsInlineAudioAndTracksByteSize()
    {
        var now = DateTimeOffset.UtcNow;
        var asset = SpeechAudioAsset.Create("old-hash", "es-ES", "voice-a", "Hola", "audio/mpeg", [1, 2, 3], "Piper", now);
        asset.RecordBlob("new-hash", 42, now.AddMinutes(1));

        Assert.Equal("new-hash", asset.ContentHash);
        Assert.Equal(42, asset.ByteSize);
        Assert.Empty(asset.AudioData);
    }
}
