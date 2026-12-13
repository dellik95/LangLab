using LangLab.Content.Contracts;

namespace LangLab.Content.Application.Speech;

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
public sealed record LexemeAudioSourceDto(
    Guid LexemeId,
    string Text,
    string TargetLanguage);
public sealed record CourseAudioPrewarmSourceDto(
    string TargetLanguage,
    IReadOnlyList<string> Texts);
