using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Contracts;

namespace LangLab.Content.Application.Speech;

public interface ISpeechAudioCacheStore
{
    Task<GenerationTicket?> TryStartAsync(string contentHash, CancellationToken ct);
    Task AbandonAsync(GenerationTicket ticket);
    Task<CachedSpeechAudioDto?> FindByHashAsync(string contentHash, string legacyHash, string provider, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<string>> GetExistingHashesAsync(IEnumerable<string> contentHashes, string provider, CancellationToken cancellationToken = default);
    Task<bool> TryPublishAsync(GenerationTicket ticket, SaveSpeechAudioCommand command, CancellationToken cancellationToken = default);
}
