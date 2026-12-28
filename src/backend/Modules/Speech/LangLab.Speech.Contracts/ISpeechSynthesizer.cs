namespace LangLab.Speech.Contracts;

public sealed record SpeechPlaybackUrl(Uri Url, DateTimeOffset ExpiresAt);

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

public interface ISpeechSynthesizer
{
    Task<SpeechPlaybackUrl?> SynthesizeAsync(
        SynthesizeSpeechRequest request,
        CancellationToken cancellationToken = default);

    Task<SpeechPrewarmResultDto> PrewarmTextsAsync(
        IEnumerable<string> rawTexts,
        string language = "es-ES",
        string? requestedVoice = null,
        CancellationToken cancellationToken = default);
}
