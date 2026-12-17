using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Bootstrap;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class BootstrapAdminServiceTests
{
    [Fact]
    public async Task EnsureFirstAdminAsync_CreatesOnceAndIsIdempotentOnRerun()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"bootstrap-test-{Guid.NewGuid()}")
            .Options;

        await using var db = new IdentityDbContext(dbOptions);
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var service = new BootstrapAdminService(db, new AspNetPasswordHasherService(), clock);

        var first = await service.EnsureFirstAdminAsync(
            new BootstrapAdminInput("admin@langlab.eu", "AdminPass12345!", "Root Admin"));
        Assert.Equal(BootstrapAdminStatus.Created, Assert.IsType<BootstrapAdminStatus>(first.Value));

        var second = await service.EnsureFirstAdminAsync(
            new BootstrapAdminInput("admin2@langlab.eu", "AdminPass12345!", "Second Admin"));
        Assert.Equal(BootstrapAdminStatus.SkippedAlreadyExists, Assert.IsType<BootstrapAdminStatus>(second.Value));

        db.ChangeTracker.Clear();
        var user = await db.Users.SingleAsync();
        Assert.Equal(PlanCodes.Free, user.PlanCode);
        Assert.Equal(PlanCodes.Pro, user.ManualPlanCode);
        Assert.Equal(0, user.BillingPlanRevision);
        Assert.Equal(PlanCodes.Pro, user.EffectivePlan(clock.UtcNow));
        var audit = Assert.Single(db.AuditEntries);
        Assert.Equal(AuditAction.AdminBootstrapped, audit.Action);
        Assert.DoesNotContain("AdminPass12345!", audit.NewValueJson ?? string.Empty);
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
