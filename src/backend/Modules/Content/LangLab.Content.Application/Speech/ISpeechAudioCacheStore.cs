using LangLab.Content.Contracts;

namespace LangLab.Content.Application.Speech;

public interface ISpeechAudioCacheStore
{
    Task<IAsyncDisposable> LockAsync(string contentHash, CancellationToken cancellationToken);
    Task<CachedSpeechAudioDto?> FindByHashAsync(string contentHash, string legacyHash, string provider, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<string>> GetExistingHashesAsync(IEnumerable<string> contentHashes, string provider, CancellationToken cancellationToken = default);
    Task SaveAsync(SaveSpeechAudioCommand command, CancellationToken cancellationToken = default);
}
