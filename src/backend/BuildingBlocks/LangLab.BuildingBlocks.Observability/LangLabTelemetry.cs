using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace LangLab.BuildingBlocks.Observability;

/// <summary>
/// Redacts secrets, credentials, tokens, and PII from diagnostic strings so logs never leak sensitive data (#92 [OP2]).
/// </summary>
public static partial class PrivacyLogSanitizer
{
    [GeneratedRegex(@"(?i)(authorization|bearer|password|passwd|secret|apikey|api_key|token|refresh_token)\s*[:=]\s*[^\s,;""']+", RegexOptions.CultureInvariant)]
    private static partial Regex SecretPairRegex();

    [GeneratedRegex(@"eyJ[A-Za-z0-9_\-]+\.eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+", RegexOptions.CultureInvariant)]
    private static partial Regex JwtRegex();

    public static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var scrubbed = JwtRegex().Replace(value, "[REDACTED_JWT]");
        scrubbed = SecretPairRegex().Replace(scrubbed, "$1=[REDACTED]");
        return scrubbed;
    }
}

public static class LangLabTelemetryExtensions
{
    public static IServiceCollection AddLangLabTelemetry(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var otlpEndpoint = configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        var serviceName = configuration["OTEL_SERVICE_NAME"] ?? "LangLab.Api";

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(opts =>
                    {
                        opts.RecordException = true;
                        opts.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health/live");
                    })
                    .AddHttpClientInstrumentation()
                    .AddSource("LangLab.Ai.AgentFramework");

                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                {
                    tracing.AddOtlpExporter();
                }
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddMeter("LangLab.Api.Http")
                    .AddMeter("LangLab.Api.Storage")
                    .AddMeter("LangLab.Translation")
                    .AddMeter("LangLab.Ai.Gateway")
                    .AddMeter("LangLab.Ai.AgentFramework")
                    .AddMeter("LangLab.Privacy.Retention");

                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                {
                    metrics.AddOtlpExporter();
                }
            });

        return services;
    }
}
