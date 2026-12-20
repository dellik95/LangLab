using System.Threading.RateLimiting;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Domain.Constants;
using Microsoft.Extensions.Options;

namespace LangLab.Api.Middleware;

public static class RateLimitPolicies
{
    public const string PublicAuth = "public-auth";
    public const string PublicDemo = "public-demo";
    public const string SectionName = "RateLimiting";
    public const int DefaultAuthPermitLimit = 20;
    public const int DefaultAuthWindowSeconds = 60;
    public const int DefaultDemoPermitLimit = 10;
    public const int DefaultDemoWindowSeconds = 600;
    public const int DefaultSegmentsPerWindow = 4;
}

public sealed class RateLimitingOptions
{
    public int DemoPermitLimit { get; init; } = RateLimitPolicies.DefaultDemoPermitLimit;
    public int DemoWindowSeconds { get; init; } = RateLimitPolicies.DefaultDemoWindowSeconds;
    public int SegmentsPerWindow { get; init; } = RateLimitPolicies.DefaultSegmentsPerWindow;
    public int AuthPermitLimit { get; init; } = RateLimitPolicies.DefaultAuthPermitLimit;
    public int AuthWindowSeconds { get; init; } = RateLimitPolicies.DefaultAuthWindowSeconds;
}

public static class RateLimitingExtensions
{
    public static IServiceCollection AddLangLabRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptionsWithValidateOnStart<RateLimitingOptions, ValidateRateLimitingOptions>()
            .Bind(configuration.GetSection(RateLimitPolicies.SectionName));

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            limiter.AddPolicy(RateLimitPolicies.PublicAuth, httpContext =>
            {
                var opts = httpContext.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
                var ipKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetSlidingWindowLimiter(
                    ipKey,
                    _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = opts.AuthPermitLimit,
                        Window = TimeSpan.FromSeconds(opts.AuthWindowSeconds),
                        SegmentsPerWindow = opts.SegmentsPerWindow,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });

            limiter.AddPolicy(RateLimitPolicies.PublicDemo, httpContext =>
            {
                var opts = httpContext.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
                var ipKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetSlidingWindowLimiter(
                    $"demo:{ipKey}",
                    _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = opts.DemoPermitLimit,
                        Window = TimeSpan.FromSeconds(opts.DemoWindowSeconds),
                        SegmentsPerWindow = opts.SegmentsPerWindow,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    });
            });

            limiter.OnRejected = async (context, cancellationToken) =>
            {
                var opts = context.HttpContext.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
                var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
                    : opts.AuthWindowSeconds;

                var traceId = ApiOutcomeMapper.ResolveTraceId(context.HttpContext);
                context.HttpContext.Response.Headers[ApiHeaders.RetryAfter] = retryAfterSeconds.ToString();
                context.HttpContext.Response.Headers[ApiHeaders.TraceId] = traceId;
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.ContentType = ProblemDetailsConstants.ContentType;

                var problem = ApiOutcomeMapper.BuildProblemDetails(
                    StatusCodes.Status429TooManyRequests,
                    ProblemDetailsConstants.RateLimitedType,
                    ProblemDetailsConstants.RateLimitedTitle,
                    "Too many requests. Please retry later.",
                    ErrorCodes.RateLimited,
                    traceId);

                await context.HttpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
            };
        });

        return services;
    }
}
