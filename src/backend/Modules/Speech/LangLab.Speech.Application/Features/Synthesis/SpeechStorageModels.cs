using LangLab.Content.Contracts;

namespace LangLab.Speech.Application.Features.Synthesis;

public sealed record CachedSpeechAudioDto(
    string ContentHash,
    string ContentType,
    byte[] AudioData);
public sealed record SaveSpeechAudioCommand(
    string ContentHash,
    string Language,
    string Voice,
    string NormalizedText,
    string ContentType,
    int ByteSize,
    string Provider,
    string? ExistingHash);
