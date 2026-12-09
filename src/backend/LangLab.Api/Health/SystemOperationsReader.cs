using System.Diagnostics;
using System.Net.Sockets;
using LangLab.Ai.Contracts;
using LangLab.Content.Contracts;
using LangLab.Identity.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Api.Health;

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

public sealed class SystemOperationsReader(IIdentityOperations identity, ICatalogStatistics catalog, IAiOperations ai,
    IConfiguration config, IClock clock)
{
    public async Task<SystemHealthSnapshotDto> GetHealthAsync(CancellationToken ct)
    {
        var checks = new List<DependencyHealthDto>();

        // 1. SQL Server live probe
        var sw = Stopwatch.StartNew();
        try
        {
            var canConnect = await identity.CanConnectAsync(ct);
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
            var providers = await ai.GetProviderStatusesAsync(ct);
            foreach (var provider in providers)
            {
                var configured = provider.Name switch
                {
                    "Azure" => !string.IsNullOrWhiteSpace(config["Translation:Azure:Key"]),
                    "Google" => !string.IsNullOrWhiteSpace(config["Translation:Google:Project"]),
                    _ => !string.IsNullOrWhiteSpace(config["Ai:AzureOpenAi:Endpoint"]) || config.GetValue<bool>("Translation:AllowTestProvider")
                };
                var last = provider.LastStatus;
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

        return new(overall, clock.UtcNow, checks);
    }

    public async Task<SystemStorageSnapshotDto> GetStorageAsync(CancellationToken ct)
    {
        var configuredMedia = config["Media:LocalStoragePath"];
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

        var identityCounts = await identity.GetCountsAsync(ct);
        var catalogCounts = await catalog.GetCountsAsync(ct);
        var snapshot = new SystemStorageSnapshotDto(
            mediaBytes,
            mediaFiles,
            identityCounts.Users,
            catalogCounts.Courses,
            catalogCounts.Lessons,
            await ai.CountActiveKnowledgeChunksAsync(ct),
            identityCounts.AuditEntries);

        return snapshot;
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
