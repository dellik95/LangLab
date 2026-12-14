using LangLab.BuildingBlocks.Domain.Helpers;
using LangLab.Content.Contracts;
using Microsoft.Extensions.Options;

namespace LangLab.Content.Application.Speech;

public sealed record SpeechVoiceOptionDto(string Id, string Label, string Language);
public sealed record SpeechVoicesResponseDto(
    bool Enabled,
    string Provider,
    string DefaultVoice,
    IReadOnlyList<SpeechVoiceOptionDto> Voices);
public sealed record SynthesizeSpeechRequest(
    string Text,
    string? Language = null,
    string? Voice = null)
{
    public bool HasText() => !string.IsNullOrWhiteSpace(Text);
}
public sealed record SpeechPrewarmResultDto(
    int TotalTexts,
    int AlreadyCached,
    int Synthesized,
    int Failed);
