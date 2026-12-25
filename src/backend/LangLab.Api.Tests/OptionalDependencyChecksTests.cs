using System.Net;
using System.Net.Sockets;
using LangLab.Ai.Infrastructure.Health;
using LangLab.Ai.Infrastructure.Options;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Speech.Application.Features.Synthesis;
using LangLab.Speech.Infrastructure.Health;
using LangLab.Identity.Infrastructure.Email;
using LangLab.Identity.Infrastructure.Health;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class OptionalDependencyChecksTests
{
    private static readonly AiProviderRegistration Mock = new(false, true);

    [Fact]
    public async Task Missing_integrations_are_disabled_and_do_not_probe_default_ports()
    {
        var config = new ConfigurationBuilder().Build();
        await using var redis = new RedisIdentityCache(
            Options.Create(new IdentityCacheOptions { ConnectionString = config.GetConnectionString("Redis") }),
            NullLogger<RedisIdentityCache>.Instance);
        var probes = CreateProbes(config, redis, new SpeechOptions(), Mock);
        var result = await RunAllAsync(probes, default);
        Assert.False(redis.IsConfigured);
        Assert.All(result, item => Assert.Equal(HealthStatusValues.Disabled, item.Status));

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAllAsync(probes, cancelled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => redis.PingAsync(cancelled.Token));
    }

    [Fact]
    public async Task Local_probes_use_the_configured_ports_and_never_report_endpoint_credentials()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var address = (IPEndPoint)listener.LocalEndpoint;
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Smtp:Host"] = address.Address.ToString(),
            ["Smtp:Port"] = address.Port.ToString(System.Globalization.CultureInfo.InvariantCulture)
        }).Build();
        await using var redis = new RedisIdentityCache(
            Options.Create(new IdentityCacheOptions { ConnectionString = config.GetConnectionString("Redis") }),
            NullLogger<RedisIdentityCache>.Instance);
        var probes = CreateProbes(config, redis, new SpeechOptions
        {
            Provider = SpeechProviderKind.OpenAiCompatible,
            Endpoint = $"http://{address}/speech?token=sensitive"
        }, new(true, false));
        var active = await RunAllAsync(probes, default);
        Assert.Equal(HealthStatusValues.Healthy, Find(active, IdentityDependencyHealthProbe.MailName).Status);
        Assert.Equal(HealthStatusValues.Healthy, Find(active, SpeechDependencyHealthProbe.SpeechName).Status);
        Assert.Equal(HealthStatusValues.Configured, Find(active, AiDependencyHealthProbe.ChatName).Status);
        listener.Stop();

        var stopped = await RunAllAsync(probes, default);
        Assert.Equal(HealthStatusValues.Unavailable, Find(stopped, IdentityDependencyHealthProbe.MailName).Status);
        Assert.Equal(HealthStatusValues.Unavailable, Find(stopped, SpeechDependencyHealthProbe.SpeechName).Status);
        Assert.All(active.Concat(stopped), x => Assert.DoesNotContain("sensitive", x.Detail));
    }

    [Fact]
    public async Task Silent_tcp_listener_is_not_a_healthy_Redis_and_caller_cancellation_interrupts_the_probe()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Redis"] = listener.LocalEndpoint.ToString()
        }).Build();
        await using var redis = new RedisIdentityCache(
            Options.Create(new IdentityCacheOptions { ConnectionString = config.GetConnectionString("Redis") }),
            NullLogger<RedisIdentityCache>.Instance);
        var probes = CreateProbes(config, redis, new SpeechOptions(), Mock);
        using var cancelled = new CancellationTokenSource();
        var probing = RunAllAsync(probes, cancelled.Token);
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => probing);

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var result = await RunAllAsync(probes, deadline.Token);
        Assert.Equal(HealthStatusValues.Unavailable, Find(result, IdentityDependencyHealthProbe.RedisName).Status);
    }

    [Theory]
    [InlineData(SpeechProviderKind.AzureSpeech, null, null, HealthStatusValues.Unconfigured)]
    [InlineData(SpeechProviderKind.AzureSpeech, null, "dummy", HealthStatusValues.Configured)]
    [InlineData(SpeechProviderKind.OpenAiCompatible, "file:///audio", null, HealthStatusValues.Unconfigured)]
    [InlineData(SpeechProviderKind.OpenAiCompatible, "invalid", null, HealthStatusValues.Unconfigured)]
    public async Task Invalid_settings_and_configuration_only_are_distinct_from_a_successful_probe(
        SpeechProviderKind provider, string? url, string? key, string expected)
    {
        var config = new ConfigurationBuilder().Build();
        await using var redis = new RedisIdentityCache(
            Options.Create(new IdentityCacheOptions { ConnectionString = config.GetConnectionString("Redis") }),
            NullLogger<RedisIdentityCache>.Instance);
        var voice = new SpeechOptions { Provider = provider, Endpoint = url, AzureKey = key, AzureRegion = "region" };
        var result = await RunAllAsync(CreateProbes(config, redis, voice, new(false, false)), default);
        Assert.Equal(expected, Find(result, SpeechDependencyHealthProbe.SpeechName).Status);
        Assert.Equal(expected == HealthStatusValues.Configured, voice.IsConfigured);
        Assert.Equal(HealthStatusValues.Unconfigured, Find(result, AiDependencyHealthProbe.ChatName).Status);
    }

    private static ModuleDependencyHealth Find(ModuleDependencyHealth[] items, string name) =>
        Assert.Single(items, x => x.Name == name);

    private static IModuleDependencyHealthProbe[] CreateProbes(IConfiguration config, RedisIdentityCache redis,
        SpeechOptions speech, AiProviderRegistration ai)
    {
        var smtp = config.GetSection(SmtpOptions.SectionName).Get<SmtpOptions>();
        if (smtp is not null) smtp.Configured = true;
        return
        [
            new IdentityDependencyHealthProbe(redis, Options.Create(smtp ?? new SmtpOptions())),
            new SpeechDependencyHealthProbe(Options.Create(speech)),
            new AiDependencyHealthProbe(ai)
        ];
    }

    private static async Task<ModuleDependencyHealth[]> RunAllAsync(IModuleDependencyHealthProbe[] probes, CancellationToken ct) =>
        (await Task.WhenAll(probes.Select(p => p.ProbeAsync(ct)))).SelectMany(x => x).ToArray();
}
