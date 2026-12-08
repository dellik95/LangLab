namespace LangLab.Content.Domain.Entities;

/// <summary>
/// Persistent content-addressed TTS audio asset stored in SQL DB (or Blob-backed cache).
/// Keyed by SHA-256 of normalized (voice + text) so TTS providers are only called when text changes
/// and audio playback never consumes user AI quotas.
/// </summary>
public sealed class SpeechAudioAsset
{
    public Guid Id { get; private set; }
    public string ContentHash { get; private set; } = string.Empty;
    public string Language { get; private set; } = "es-ES";
    public string Voice { get; private set; } = string.Empty;
    public string NormalizedText { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = "audio/mpeg";
    public byte[] AudioData { get; private set; } = [];
    public int ByteSize { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private SpeechAudioAsset() { }

    public void RecordBlob(string hash, int byteSize, DateTimeOffset now)
    {
        ContentHash = hash;
        ByteSize = byteSize;
        AudioData = [];
        UpdatedAtUtc = now;
    }

    public static SpeechAudioAsset Create(
        string contentHash,
        string language,
        string voice,
        string normalizedText,
        string contentType,
        byte[] audioData,
        string provider,
        DateTimeOffset nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            ContentHash = contentHash,
            Language = string.IsNullOrWhiteSpace(language) ? "es-ES" : language.Trim(),
            Voice = voice.Trim(),
            NormalizedText = normalizedText.Length > 500 ? normalizedText[..500] : normalizedText,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "audio/mpeg" : contentType.Trim(),
            AudioData = audioData,
            ByteSize = audioData.Length,
            Provider = string.IsNullOrWhiteSpace(provider) ? "Unknown" : provider.Trim(),
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };
}
