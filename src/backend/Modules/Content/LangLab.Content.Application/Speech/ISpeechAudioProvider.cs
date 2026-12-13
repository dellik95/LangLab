using LangLab.BuildingBlocks.Domain.Helpers;
using LangLab.Content.Contracts;
using Microsoft.Extensions.Options;

namespace LangLab.Content.Application.Speech;

public interface ISpeechAudioProvider
{
    Task<byte[]> GenerateAsync(SpeechOptions options, string locale, string voice, string text, CancellationToken ct);
}
