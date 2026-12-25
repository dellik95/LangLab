namespace LangLab.Speech.Application.Features.Synthesis;

public sealed record SpeechVoiceOptionDto(string Id, string Label, string Language);
public sealed record SpeechVoicesResponseDto(
    bool Enabled,
    string Provider,
    string DefaultVoice,
    IReadOnlyList<SpeechVoiceOptionDto> Voices);