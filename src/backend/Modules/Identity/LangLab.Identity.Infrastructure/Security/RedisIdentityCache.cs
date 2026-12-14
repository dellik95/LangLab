using System.Diagnostics.Metrics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace LangLab.Identity.Infrastructure.Security;

/// <summary>Redis holds opaque generations only. Each replica keeps its own short-lived snapshots.</summary>
public sealed class RedisIdentityCache : IAsyncDisposable
{
    private const string DefaultPrefix = "langlab:identity:v1";
    private const string PrefixSetting = "IdentityCache:Prefix";
    private const string ConnectionName = "Redis";
    private const int ConnectRetryCount = 1;
    private const int ConnectTimeoutMilliseconds = 1_500;
    private const int CommandTimeoutMilliseconds = 750;
    internal static readonly TimeSpan SnapshotLifetime = TimeSpan.FromSeconds(30);
    private static readonly Meter Meter = new("LangLab.Identity.Cache");
    private static readonly Counter<long> Failures = Meter.CreateCounter<long>("identity.cache.redis.failures");
    private static readonly TimeSpan GenerationLifetime = TimeSpan.FromMinutes(10);
    private readonly Task<ConnectionMultiplexer>? connection;
    private readonly ILogger<RedisIdentityCache> logger;
    private readonly string prefix;

    public RedisIdentityCache(IConfiguration configuration, ILogger<RedisIdentityCache> logger)
    {
        this.logger = logger;
        prefix = configuration[PrefixSetting] ?? DefaultPrefix;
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

    internal async Task<string?> SnapshotKeyAsync(string scope, Guid userId, CancellationToken ct)
    {
        if (connection is null) return null;
        var key = $"{prefix}:{scope}:{userId:N}";
        try
        {
            var db = (await connection.WaitAsync(ct)).GetDatabase();
            var token = await db.StringGetAsync(key).WaitAsync(ct);
            if (token.IsNull)
            {
                var proposed = Guid.NewGuid().ToString("N");
                if (!await db.StringSetAsync(key, proposed, GenerationLifetime, When.NotExists).WaitAsync(ct))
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

    internal async Task InvalidateAsync(string scope, Guid userId)
    {
        if (connection is null) return;
        try
        {
            // Complete the post-commit invalidation even if the request has disconnected.
            var db = (await connection).GetDatabase();
            await db.KeyDeleteAsync($"{prefix}:{scope}:{userId:N}");
        }
        catch (RedisException ex)
        {
            RecordFailure(ex, "invalidate");
        }
    }

    private void RecordFailure(RedisException ex, string operation)
    {
        Failures.Add(1, new KeyValuePair<string, object?>("operation", operation));
        logger.LogWarning("Identity cache {Operation} failed with {ErrorType}", operation, ex.GetType().Name);
    }

    public async ValueTask DisposeAsync()
    {
        if (connection is null) return;
        try { await (await connection).DisposeAsync(); }
        catch (RedisException ex) { RecordFailure(ex, "dispose"); }
    }
}
