namespace LangLab.Content.Application.Speech;

public interface ISpeechAvailabilityCache
{
    ValueTask<bool> EnsureAvailableAsync(string contentHash, Func<CancellationToken, ValueTask<bool>> ensureAvailable,
        CancellationToken cancellationToken);
}
