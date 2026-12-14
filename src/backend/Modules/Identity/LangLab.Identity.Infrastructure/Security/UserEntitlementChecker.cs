using LangLab.Identity.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class UserEntitlementChecker(
    IdentityDbContext dbContext,
    IMemoryCache cache,
    RedisIdentityCache? generations = null,
    IClock? clock = null) : IEntitlementChecker
{
    private const string Scope = "entitlements";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);

    public async Task<UserEntitlementSnapshot> GetUserEntitlementsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = generations is null ? null : await generations.SnapshotKeyAsync(Scope, userId, cancellationToken);
        if (cacheKey is not null && cache.TryGetValue(cacheKey, out UserEntitlementSnapshot? cached) && cached is not null)
        {
            return cached;
        }

        var snapshot = await ReadCurrentAsync(userId, cancellationToken);
        if (cacheKey is not null) cache.Set(cacheKey, snapshot, CacheTtl);
        return snapshot;
    }

    private async Task<UserEntitlementSnapshot> ReadCurrentAsync(Guid userId, CancellationToken cancellationToken)
    {
        var userState = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.PlanCode, u.ManualPlanCode, u.ManualPlanUntilUtc,
                IsAdmin = u.RoleAssignments.Any(ra => ra.RoleId == IdentityRoleIds.Administrator)
            })
            .SingleOrDefaultAsync(cancellationToken);

        var planCode = User.ResolvePlan(userState?.PlanCode, userState?.ManualPlanCode,
            userState?.ManualPlanUntilUtc, clock?.UtcNow ?? DateTimeOffset.UtcNow);
        var isAdmin = userState?.IsAdmin ?? false;
        var entitlements = PlanEntitlementMatrix.ResolveEntitlements(planCode, isAdmin);
        var snapshot = new UserEntitlementSnapshot(
            userId,
            planCode,
            PlanCodes.GetDisplayName(planCode),
            entitlements);

        return snapshot;
    }

    public async Task<EntitlementCheckResult> CheckAsync(
        Guid userId,
        string entitlementKey,
        CancellationToken cancellationToken = default)
    {
        // A paid operation must see committed revocations even when the Redis writer is offline.
        var snapshot = await ReadCurrentAsync(userId, cancellationToken);
        var isAllowed = snapshot.Entitlements.TryGetValue(entitlementKey, out var granted) && granted;
        var requiredPlan = PlanEntitlementMatrix.GetRequiredPlanDisplayName(entitlementKey);

        return new EntitlementCheckResult(
            isAllowed,
            snapshot.PlanCode,
            snapshot.PlanName,
            entitlementKey,
            requiredPlan);
    }

    public Task InvalidateCacheAsync(Guid userId) =>
        generations?.InvalidateAsync(Scope, userId) ?? Task.CompletedTask;
}
