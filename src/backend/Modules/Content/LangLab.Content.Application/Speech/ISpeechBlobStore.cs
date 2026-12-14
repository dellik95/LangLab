using LangLab.Content.Contracts;

namespace LangLab.Content.Application.Speech;

public interface ISpeechBlobStore
{
    Task<int?> FindSizeAsync(string hash, CancellationToken ct);
    Task UploadAsync(string hash, byte[] audio, CancellationToken ct);
    Task<SpeechPlaybackUrl> GetPlaybackUrlAsync(string hash, CancellationToken ct);
}
