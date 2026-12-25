namespace LangLab.Speech.Application.Features.Synthesis;

public interface ISpeechAvailabilityCache
{
    ValueTask<bool> EnsureAvailableAsync(string contentHash, Func<CancellationToken, ValueTask<bool>> ensureAvailable,
        CancellationToken cancellationToken);
}
