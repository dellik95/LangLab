using System.Diagnostics.Metrics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace LangLab.BuildingBlocks.Infrastructure.Caching;

/// <summary>Redis holds opaque generations only. Each replica keeps its own short-lived snapshots.</summary>
public abstract class RedisGenerationStore : IAsyncDisposable
{
    private const string ConnectionName = "Redis";
    private const int ConnectRetryCount = 1;
    private const int ConnectTimeoutMilliseconds = 1_500;
    private const int CommandTimeoutMilliseconds = 750;
    private static readonly Meter Meter = new("LangLab.Cache");
    private static readonly Counter<long> Failures = Meter.CreateCounter<long>("cache.redis.failures");
    private readonly Task<ConnectionMultiplexer>? connection;
    private readonly ILogger logger;
    private readonly TimeSpan lifetime;
    private readonly string prefix;

    protected RedisGenerationStore(IConfiguration configuration, ILogger logger, string prefix, TimeSpan lifetime)
    {
        this.logger = logger;
        this.prefix = prefix;
        this.lifetime = lifetime;
        var value = configuration.GetConnectionString(ConnectionName);
        if (string.IsNullOrWhiteSpace(value)) return;

        var options = ConfigurationOptions.Parse(value);
        options.AbortOnConnectFail = false;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        options.ConnectRetry = ConnectRetryCount;
        options.ConnectTimeout = ConnectTimeoutMilliseconds;
        options.AsyncTimeout = CommandTimeoutMilliseconds;
        connection = ConnectionMultiplexer.ConnectAsync(options);
    }

    public bool IsConfigured => connection is not null;

    public async Task<bool> PingAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (connection is null) return false;
        try
        {
            var database = (await connection.WaitAsync(ct)).GetDatabase();
            await database.PingAsync().WaitAsync(ct);
            return true;
        }
        catch (RedisException ex)
        {
            RecordFailure(ex, "ping");
            return false;
        }
    }

    protected async Task<string?> ReadGenerationAsync(string scope, CancellationToken ct)
    {
        if (connection is null) return null;
        var key = $"{prefix}:{scope}";
        try
        {
            var db = (await connection.WaitAsync(ct)).GetDatabase();
            var token = await db.StringGetAsync(key).WaitAsync(ct);
            if (token.IsNull)
            {
                var proposed = Guid.NewGuid().ToString("N");
                if (!await db.StringSetAsync(key, proposed, lifetime, When.NotExists).WaitAsync(ct))
                    return null; // Another reader won. Bypass this fill instead of waiting.
                token = proposed;
            }

            // Always bind a fill to the generation observed BEFORE reading SQL. A slow
            // fill after an invalidation can only populate a key that no reader uses.
            return $"{key}:{token}";
        }
        catch (RedisException ex)
        {
            RecordFailure(ex, "read");
            return null;
        }
    }

    protected async Task InvalidateGenerationAsync(string scope)
    {
        if (connection is null) return;
        try
        {
            // Complete the post-commit invalidation even if the request has disconnected.
            var db = (await connection).GetDatabase();
            await db.KeyDeleteAsync($"{prefix}:{scope}");
        }
        catch (RedisException ex)
        {
            RecordFailure(ex, "invalidate");
        }
    }

    private void RecordFailure(RedisException ex, string operation)
    {
        Failures.Add(1, new KeyValuePair<string, object?>("operation", operation));
        logger.LogWarning("{Cache} cache {Operation} failed with {ErrorType}", GetType().Name, operation, ex.GetType().Name);
    }

    public async ValueTask DisposeAsync()
    {
        if (connection is null) return;
        try { await (await connection).DisposeAsync(); }
        catch (RedisException ex) { RecordFailure(ex, "dispose"); }
    }
}
