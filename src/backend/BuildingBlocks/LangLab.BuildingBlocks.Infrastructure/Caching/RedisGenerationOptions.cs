using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace LangLab.BuildingBlocks.Infrastructure.Caching;

public abstract class RedisGenerationOptions
{
    public string? ConnectionString { get; set; }
    public abstract string Prefix { get; set; }
    public int SnapshotSeconds { get; set; } = 30;
    public int ConnectRetries { get; set; } = 1;
    public int ConnectTimeoutMilliseconds { get; set; } = 1500;
    public int CommandTimeoutMilliseconds { get; set; } = 750;
}

public sealed class ValidateRedisGenerationOptions<T> : IValidateOptions<T> where T : RedisGenerationOptions
{
    public ValidateOptionsResult Validate(string? name, T options)
    {
        if (options.SnapshotSeconds <= 0)
            return ValidateOptionsResult.Fail("Cache snapshot lifetime must be positive.");
        if (string.IsNullOrWhiteSpace(options.ConnectionString))
            return ValidateOptionsResult.Success;
        if (string.IsNullOrWhiteSpace(options.Prefix) || options.ConnectRetries < 0
            || options.ConnectTimeoutMilliseconds <= 0 || options.CommandTimeoutMilliseconds <= 0)
            return ValidateOptionsResult.Fail("Redis requires a prefix, positive timeouts and nonnegative retries.");
        try
        {
            if (ConfigurationOptions.Parse(options.ConnectionString).EndPoints.Count > 0)
                return ValidateOptionsResult.Success;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException) { }
        return ValidateOptionsResult.Fail("ConnectionStrings:Redis is invalid.");
    }
}
