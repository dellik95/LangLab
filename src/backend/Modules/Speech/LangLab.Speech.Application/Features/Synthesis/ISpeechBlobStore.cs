using LangLab.Speech.Contracts;
using LangLab.Content.Contracts;

namespace LangLab.Speech.Application.Features.Synthesis;

public interface ISpeechBlobStore
{
    Task<int?> FindSizeAsync(string hash, CancellationToken ct);
    Task UploadAsync(string hash, byte[] audio, CancellationToken ct);
    Task<SpeechPlaybackUrl> GetPlaybackUrlAsync(string hash, CancellationToken ct);
}
