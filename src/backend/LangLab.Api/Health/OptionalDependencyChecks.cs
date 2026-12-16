using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Api.Constants;
using LangLab.Content.Application.Speech;
using LangLab.Identity.Infrastructure.Email;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace LangLab.Api.Health;

public sealed class OptionalDependencyChecks(
    RedisIdentityCache redis,
    IOptions<SmtpOptions> smtp,
    IOptions<SpeechOptions> speech,
    AiProviderRegistration ai,
    IConfiguration config)
{
    public const string Redis = "Redis Cache";
    public const string Mail = "SMTP";
    public const string Speech = "Speech";
    public const string Chat = "AI chat";
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(2);

    public async Task<DependencyHealthDto[]> ReadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var cache = redis.IsConfigured
            ? ProbeAsync(Redis, redis.PingAsync, "Redis PING succeeded", ct)
            : Inactive(Redis);
        var mail = config.GetSection(SmtpOptions.SectionName).Exists()
            ? CheckTcpAsync(Mail, smtp.Value.Host, smtp.Value.Port, ct)
            : Inactive(Mail);
        var voice = speech.Value;
        var synthesis = voice.Provider switch
        {
            SpeechProviderKind.Disabled => Inactive(Speech),
            SpeechProviderKind.OpenAiCompatible when voice.TryGetEndpoint(out var endpoint) =>
                CheckTcpAsync(Speech, endpoint.IdnHost, endpoint.Port, ct),
            SpeechProviderKind.AzureSpeech when voice.IsConfigured => ConfigurationOnly(Speech),
            _ => Missing(Speech)
        };
        var chat = ai.ChatConfigured ? ConfigurationOnly(Chat) : ai.MockSelected ? Inactive(Chat) : Missing(Chat);
        return await Task.WhenAll(cache, mail, synthesis, chat);
    }

    private static Task<DependencyHealthDto> CheckTcpAsync(string name, string host, int port, CancellationToken ct)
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

    private static async Task<DependencyHealthDto> ProbeAsync(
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

    private static Task<DependencyHealthDto> Inactive(string name) =>
        Task.FromResult(new DependencyHealthDto(name, HealthStatusValues.Disabled, 0, "Integration disabled"));

    private static Task<DependencyHealthDto> ConfigurationOnly(string name) =>
        Task.FromResult(new DependencyHealthDto(name, HealthStatusValues.Configured, 0, "Configuration present, no live request"));

    private static Task<DependencyHealthDto> Missing(string name) =>
        Task.FromResult(new DependencyHealthDto(name, HealthStatusValues.Unconfigured, 0, "Configuration incomplete"));
}
