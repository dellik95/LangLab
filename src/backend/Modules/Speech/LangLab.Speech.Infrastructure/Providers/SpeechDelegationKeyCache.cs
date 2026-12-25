using Azure.Storage.Blobs.Models;

namespace LangLab.Speech.Infrastructure.Providers;

/// <summary>One key refresh per replica. Each caller can cancel only its own wait.</summary>
public sealed class SpeechDelegationKeyCache
{
    private static readonly TimeSpan RefreshTimeout = TimeSpan.FromMinutes(1);
    private Task<UserDelegationKey>? current;

    public async Task<UserDelegationKey> GetAsync(DateTimeOffset requiredThrough,
        Func<CancellationToken, Task<UserDelegationKey>> fetch, CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var observed = Volatile.Read(ref current);
            if (observed is { IsCompletedSuccessfully: true } && observed.Result.SignedExpiresOn >= requiredThrough)
                return observed.Result;

            if (observed is { IsCompleted: false })
            {
                var shared = await observed.WaitAsync(ct);
                if (shared.SignedExpiresOn >= requiredThrough) return shared;
                continue;
            }

            var source = new TaskCompletionSource<UserDelegationKey>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (Interlocked.CompareExchange(ref current, source.Task, observed) != observed) continue;
            _ = RefreshAsync(source, fetch, requiredThrough);
            return await source.Task.WaitAsync(ct);
        }
    }

    private static async Task RefreshAsync(TaskCompletionSource<UserDelegationKey> source,
        Func<CancellationToken, Task<UserDelegationKey>> fetch, DateTimeOffset requiredThrough)
    {
        using var limit = new CancellationTokenSource(RefreshTimeout);
        try
        {
            var key = await fetch(limit.Token).WaitAsync(limit.Token);
            if (key.SignedExpiresOn < requiredThrough)
                throw new InvalidOperationException("The Azure delegation key expires before the playback URL.");
            source.TrySetResult(key);
        }
        catch (OperationCanceledException ex) { source.TrySetCanceled(ex.CancellationToken); }
        catch (Exception ex) { source.TrySetException(ex); }
    }
}
