using DotNet.Testcontainers.Builders;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using StackExchange.Redis;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class BillingWebhookSqlTests
{
    [Fact]
    public async Task RedisGenerations_InvalidateAcrossHosts_AndPaidChecksSurviveMissedSignals()
    {
        await using var redis = new ContainerBuilder("redis:7-alpine")
            .WithPortBinding(6379, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(6379))
            .Build();
        await redis.StartAsync();
        var address = $"{redis.Hostname}:{redis.GetMappedPublicPort(6379)}";
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Redis"] = address
        }).Build();

        var user = await RegisterAsync();
        using var a = new MemoryCache(new MemoryCacheOptions());
        using var b = new MemoryCache(new MemoryCacheOptions());
        await using var source = database.OpenIdentity();
        await using var replica = database.OpenIdentity();
        await using var first = new RedisIdentityCache(
            Options.Create(new IdentityCacheOptions { ConnectionString = config.GetConnectionString("Redis") }),
            NullLogger<RedisIdentityCache>.Instance);
        await using var second = new RedisIdentityCache(
            Options.Create(new IdentityCacheOptions { ConnectionString = config.GetConnectionString("Redis") }),
            NullLogger<RedisIdentityCache>.Instance);
        Assert.True(first.IsConfigured);
        Assert.True(await first.PingAsync(default));
        await using var observer = await ConnectionMultiplexer.ConnectAsync(address);
        var key = $"langlab:identity:v1:entitlements:{user:N}";
        var writer = new UserEntitlementChecker(source, a, first);
        var reader = new UserEntitlementChecker(replica, b, second, clock);
        var sync = new UserBillingPlanSyncService(source, clock, writer);
        var subscriptionId = Guid.NewGuid();
        var grant = new BillingPlanUpdate(Guid.NewGuid(), user, subscriptionId, 1, PlanCodes.Pro);
        Assert.Equal(PlanCodes.Free, (await reader.GetUserEntitlementsAsync(user)).PlanCode);
        var old = await observer.GetDatabase().StringGetAsync(key);
        Assert.False(old.IsNull);
        Assert.Equal(BillingPlanResult.Applied, await sync.ApplyAsync(grant));
        Assert.False(await observer.GetDatabase().KeyExistsAsync(key));
        Assert.Equal(PlanCodes.Pro, (await reader.GetUserEntitlementsAsync(user)).PlanCode);
        Assert.NotEqual(old, await observer.GetDatabase().StringGetAsync(key));

        var profileA = new CachedUserSessionProfileReader(source, a, first);
        var profileB = new CachedUserSessionProfileReader(replica, b, second);
        Assert.Equal("uk", (await profileB.GetAsync(user))!.UiLocale);
        var profile = await source.UserProfiles.SingleAsync(p => p.UserId == user);
        profile.Update(null, "en", null, null, null, null);
        await source.SaveChangesAsync();
        await profileA.InvalidateCacheAsync(user);
        Assert.Equal("en", (await profileB.GetAsync(user))!.UiLocale);

        var revoke = new BillingPlanUpdate(Guid.NewGuid(), user, subscriptionId, 2, PlanCodes.Free);
        Assert.Equal(BillingPlanResult.Applied, await sync.ApplyAsync(revoke));
        Assert.Equal(BillingPlanResult.AlreadyHandled, await sync.ApplyAsync(grant));
        Assert.Equal(PlanCodes.Free, (await reader.GetUserEntitlementsAsync(user)).PlanCode);

        await sync.ApplyAsync(grant with { MessageId = Guid.NewGuid(), Revision = 3 });
        Assert.Equal(PlanCodes.Pro, (await reader.GetUserEntitlementsAsync(user)).PlanCode);
        // Model a writer isolated from Redis. The protected operation must still read SQL.
        await Receiver(source, a).ApplyAsync(revoke with { MessageId = Guid.NewGuid(), Revision = 4 });
        Assert.False((await reader.CheckAsync(user, EntitlementKeys.MobileOffline)).IsAllowed);

        source.ChangeTracker.Clear();
        var account = await source.Users.SingleAsync(u => u.Id == user);
        var expiresAt = clock.UtcNow.AddMinutes(1);
        account.SetManualPlan(PlanCodes.Team, expiresAt);
        await source.SaveChangesAsync();
        await writer.InvalidateCacheAsync(user);
        Assert.Equal(PlanCodes.Team, (await reader.GetUserEntitlementsAsync(user)).PlanCode);
        clock.UtcNow = expiresAt;
        Assert.Equal(PlanCodes.Free, (await reader.GetUserEntitlementsAsync(user)).PlanCode);
        await redis.StopAsync();
        Assert.False(await first.PingAsync(default));
        Assert.Equal(PlanCodes.Free, (await reader.GetUserEntitlementsAsync(user)).PlanCode);
    }
}
