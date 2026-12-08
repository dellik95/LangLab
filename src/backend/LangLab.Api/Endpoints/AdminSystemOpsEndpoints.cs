using System.Diagnostics;
using System.Net.Sockets;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Application.SystemOps;
using LangLab.Identity.Contracts;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Api.Endpoints;

public sealed record DependencyHealthDto(
    string Name,
    string Status, // Healthy | Degraded | Unavailable
    long LatencyMs,
    string Detail);

public sealed record SystemHealthSnapshotDto(
    string OverallStatus,
    DateTimeOffset CheckedAtUtc,
    IReadOnlyList<DependencyHealthDto> Dependencies);

public sealed record SystemStorageSnapshotDto(
    long MediaBytes,
    int MediaFilesCount,
    int UsersCount,
    int CoursesCount,
    int LessonsCount,
    int KnowledgeChunksCount,
    int AuditEntriesCount);

public sealed record SystemAuditEntryDto(
    Guid Id,
    Guid? ActorId,
    Guid? TargetId,
    string Action,
    string? OldValueJson,
    string? NewValueJson,
    string TraceId,
    DateTimeOffset CreatedAtUtc);

public static class AdminSystemOpsEndpoints
{
    public const string HealthRoute = "/api/admin/system/health";
    public const string StorageRoute = "/api/admin/system/storage";
    public const string JobsRoute = "/api/admin/system/jobs";
    public const string RetryJobRoute = "/api/admin/system/jobs/{id:guid}/retry";
    public const string SettingsRoute = "/api/admin/system/settings";
    public const string SettingByKeyRoute = "/api/admin/system/settings/{key}";
    public const string FeatureFlagsRoute = "/api/admin/system/feature-flags";
    public const string FeatureFlagByKeyRoute = "/api/admin/system/feature-flags/{key}";
    public const string AuditRoute = "/api/admin/system/audit";

    public static IEndpointRouteBuilder MapAdminSystemOpsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(HealthRoute, async (
            AiDbContext aiDb,
            IdentityDbContext identityDb,
            IConfiguration config,
            IClock clock,
            CancellationToken ct) =>
        {
            var checks = new List<DependencyHealthDto>();

            // 1. SQL Server live probe
            var sw = Stopwatch.StartNew();
            try
            {
                var canConnect = await identityDb.Database.CanConnectAsync(ct);
                sw.Stop();
                checks.Add(new DependencyHealthDto("SQL Server", canConnect ? "Healthy" : "Unavailable", sw.ElapsedMilliseconds, canConnect ? "Connected" : "Cannot connect"));
            }
            catch (Exception ex)
            {
                sw.Stop();
                checks.Add(new DependencyHealthDto("SQL Server", "Unavailable", sw.ElapsedMilliseconds, ex.Message));
            }

            // 2. Redis TCP probe
            checks.Add(await ProbeTcpAsync("Redis Cache", "localhost", 6379, ct));

            // 3. SMTP / Mailpit TCP probe
            var smtpHost = config["Smtp:Host"] ?? "localhost";
            var smtpPort = int.TryParse(config["Smtp:Port"], out var p) ? p : 1025;
            checks.Add(await ProbeTcpAsync("SMTP / Mailpit", smtpHost, smtpPort, ct));

            // 4. Piper TTS HTTP probe
            checks.Add(await ProbeTcpAsync("Piper TTS", "localhost", 5002, ct));

            if (checks[0].Status == "Healthy")
            {
                var providers = await aiDb.Set<LangLab.Ai.Domain.Entities.TranslationProviderSettings>().AsNoTracking().ToListAsync(ct);
                foreach (var provider in providers)
                {
                    var configured = provider.Name switch
                    {
                        "Azure" => !string.IsNullOrWhiteSpace(config["Translation:Azure:Key"]),
                        "Google" => !string.IsNullOrWhiteSpace(config["Translation:Google:Project"]),
                        _ => !string.IsNullOrWhiteSpace(config["Ai:AzureOpenAi:Endpoint"]) || config.GetValue<bool>("Translation:AllowTestProvider")
                    };
                    var last = await aiDb.Set<LangLab.Ai.Domain.Entities.TranslationAttempt>().Where(x => x.Provider == provider.Name)
                        .OrderByDescending(x => x.StartedAtUtc).Select(x => x.Status).FirstOrDefaultAsync(ct);
                    var status = !provider.Enabled ? "Disabled" : !configured ? "Unconfigured" :
                        last is null or "pending" ? "Configured" : last == "success" ? "Healthy" : "Degraded";
                    checks.Add(new DependencyHealthDto($"Translation · {provider.Name}", status, 0, last ?? status));
                }
            }

            // 5. Azure OpenAI configuration check
            var aiEndpoint = config["Ai:AzureOpenAi:Endpoint"] ?? config["AzureOpenAi:Endpoint"];
            var hasAzure = !string.IsNullOrWhiteSpace(aiEndpoint) && string.Equals(config["Ai:Provider"], "AzureOpenAI", StringComparison.OrdinalIgnoreCase);
            checks.Add(new DependencyHealthDto(
                "Azure OpenAI",
                hasAzure ? "Healthy" : "Degraded",
                1,
                hasAzure ? $"Configured ({config["Ai:AzureOpenAi:DeploymentName"] ?? "gpt-4.1-nano"})" : "Fallback MockLlmProvider active"));

            var overall = checks.Any(c => c.Status == "Unavailable")
                ? "Degraded"
                : checks.Any(c => c.Status == "Degraded")
                    ? "Degraded"
                    : "Healthy";

            return Results.Ok(new SystemHealthSnapshotDto(overall, clock.UtcNow, checks));
        })
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapGet(StorageRoute, async (
            IdentityDbContext identityDb,
            ContentDbContext contentDb,
            AiDbContext aiDb,
            IConfiguration configuration,
            CancellationToken ct) =>
        {
            var configuredMedia = configuration["Media:LocalStoragePath"];
            var mediaDir = string.IsNullOrWhiteSpace(configuredMedia)
                ? Path.Combine(AppContext.BaseDirectory, "App_Data", "media")
                : configuredMedia;
            long mediaBytes = 0;
            var mediaFiles = 0;
            if (Directory.Exists(mediaDir))
            {
                foreach (var file in Directory.EnumerateFiles(mediaDir, "*", SearchOption.AllDirectories))
                {
                    mediaFiles++;
                    mediaBytes += new FileInfo(file).Length;
                }
            }

            var snapshot = new SystemStorageSnapshotDto(
                mediaBytes,
                mediaFiles,
                await identityDb.Users.AsNoTracking().CountAsync(ct),
                await contentDb.Courses.AsNoTracking().CountAsync(ct),
                await contentDb.Lessons.AsNoTracking().CountAsync(ct),
                await aiDb.KnowledgeChunks.AsNoTracking().CountAsync(c => c.IsActive, ct),
                await identityDb.AuditEntries.AsNoTracking().CountAsync(ct));

            return Results.Ok(snapshot);
        })
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapGet(JobsRoute, async (int? limit, SystemOpsHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.ListJobsAsync(limit ?? 30, ct)))
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapPost(RetryJobRoute, async (
            Guid id,
            ICurrentUser currentUser,
            SystemOpsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.RetryJobAsync(id, actorId, ApiOutcomeMapper.ResolveTraceId(httpContext), ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapGet(SettingsRoute, async (SystemOpsHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.ListSettingsAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapPatch(SettingByKeyRoute, async (
            string key,
            UpdateSystemSettingRequest request,
            ICurrentUser currentUser,
            SystemOpsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.UpdateSettingAsync(key, request, actorId, ApiOutcomeMapper.ResolveTraceId(httpContext), ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapGet(FeatureFlagsRoute, async (SystemOpsHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.ListFeatureFlagsAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapPatch(FeatureFlagByKeyRoute, async (
            string key,
            UpdateFeatureFlagRequest request,
            ICurrentUser currentUser,
            SystemOpsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.UpdateFeatureFlagAsync(key, request, actorId, ApiOutcomeMapper.ResolveTraceId(httpContext), ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapGet(AuditRoute, async (
            string? traceId,
            string? action,
            int? limit,
            IdentityDbContext identityDb,
            CancellationToken ct) =>
        {
            var query = identityDb.AuditEntries.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(traceId))
            {
                var trimmedTrace = traceId.Trim();
                query = query.Where(a => a.TraceId.Contains(trimmedTrace));
            }

            if (!string.IsNullOrWhiteSpace(action))
            {
                var trimmedAction = action.Trim();
                var matchingActions = Enum.GetValues<LangLab.Identity.Domain.Enums.AuditAction>()
                    .Where(v => v.ToString().Contains(trimmedAction, StringComparison.OrdinalIgnoreCase))
                    .ToArray();
                if (matchingActions.Length == 0)
                {
                    return Results.Ok(Array.Empty<SystemAuditEntryDto>());
                }

                query = query.Where(a => matchingActions.Contains(a.Action));
            }

            var take = Math.Clamp(limit ?? 50, 1, 200);
            var rows = await query
                .OrderByDescending(a => a.CreatedAtUtc)
                .Take(take)
                .Select(a => new SystemAuditEntryDto(
                    a.Id,
                    a.ActorId,
                    a.TargetId,
                    a.Action.ToString(),
                    a.OldValueJson,
                    a.NewValueJson,
                    a.TraceId,
                    a.CreatedAtUtc))
                .ToListAsync(ct);

            return Results.Ok(rows);
        })
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        return app;
    }

    private static async Task<DependencyHealthDto> ProbeTcpAsync(string name, string host, int port, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var client = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(900));
            await client.ConnectAsync(host, port, timeoutCts.Token);
            sw.Stop();
            return new DependencyHealthDto(name, "Healthy", sw.ElapsedMilliseconds, $"{host}:{port} reachable");
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new DependencyHealthDto(name, "Unavailable", sw.ElapsedMilliseconds, $"{host}:{port} unreachable ({ex.GetType().Name})");
        }
    }
}
