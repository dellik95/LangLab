using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Identity.Infrastructure.Email;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace LangLab.Identity.Infrastructure.Health;

public sealed class IdentityDependencyHealthProbe(
    RedisIdentityCache redis,
    IOptions<SmtpOptions> smtp) : IModuleDependencyHealthProbe
{
    public const string RedisName = "Redis Cache";
    public const string MailName = "SMTP";
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(2);

    public async Task<IReadOnlyList<ModuleDependencyHealth>> ProbeAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var cache = redis.IsConfigured
            ? ProbeAsync(RedisName, redis.PingAsync, "Redis PING succeeded", ct)
            : Inactive(RedisName);
        var mail = smtp.Value.Configured
            ? CheckTcpAsync(MailName, smtp.Value.Host, smtp.Value.Port, ct)
            : Inactive(MailName);
        return await Task.WhenAll(cache, mail);
    }

    private static Task<ModuleDependencyHealth> CheckTcpAsync(string name, string host, int port, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(host) || port is <= IPEndPoint.MinPort or > IPEndPoint.MaxPort)
            return Missing(name);

        return ProbeAsync(name, async token =>
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, token);
            return true;
        }, "TCP connection established", ct);
    }

    private static async Task<ModuleDependencyHealth> ProbeAsync(
        string name, Func<CancellationToken, Task<bool>> probe, string success, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ProbeTimeout);
        var timer = Stopwatch.StartNew();
        try
        {
            var reached = await probe(timeout.Token);
            ct.ThrowIfCancellationRequested();
            return reached
                ? new(name, HealthStatusValues.Healthy, timer.ElapsedMilliseconds, success)
                : new(name, HealthStatusValues.Unavailable, timer.ElapsedMilliseconds, "Probe failed");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new(name, HealthStatusValues.Unavailable, timer.ElapsedMilliseconds, "Probe timed out");
        }
        catch (Exception ex) when (ex is SocketException or IOException or TimeoutException or ArgumentException)
        {
            ct.ThrowIfCancellationRequested();
            return new(name, HealthStatusValues.Unavailable, timer.ElapsedMilliseconds, "Connection failed");
        }
    }

    private static Task<ModuleDependencyHealth> Inactive(string name) =>
        Task.FromResult(new ModuleDependencyHealth(name, HealthStatusValues.Disabled, 0, "Integration disabled"));

    private static Task<ModuleDependencyHealth> Missing(string name) =>
        Task.FromResult(new ModuleDependencyHealth(name, HealthStatusValues.Unconfigured, 0, "Configuration incomplete"));
}
