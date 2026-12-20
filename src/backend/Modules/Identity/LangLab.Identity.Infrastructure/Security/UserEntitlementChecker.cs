using LangLab.Billing.Contracts;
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

    private sealed record CachedDecision(UserEntitlementSnapshot Snapshot, DateTimeOffset? ExpiresAtUtc);
    private DateTimeOffset UtcNow => clock?.UtcNow ?? DateTimeOffset.UtcNow;

    public async Task<UserEntitlementSnapshot> GetUserEntitlementsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = generations is null ? null : await generations.SnapshotKeyAsync(Scope, userId, cancellationToken);
        if (cacheKey is not null && cache.TryGetValue(cacheKey, out CachedDecision? cached)
            && cached is not null && (cached.ExpiresAtUtc is null || cached.ExpiresAtUtc > UtcNow))
        {
            return cached.Snapshot;
        }

        var decision = await ReadCurrentAsync(userId, cancellationToken);
        if (cacheKey is not null) cache.Set(cacheKey, decision, generations!.SnapshotLifetime);
        return decision.Snapshot;
    }

    private async Task<CachedDecision> ReadCurrentAsync(Guid userId, CancellationToken cancellationToken)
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

        var now = UtcNow;
        var planCode = User.ResolvePlan(userState?.PlanCode, userState?.ManualPlanCode,
            userState?.ManualPlanUntilUtc, now);
        var isAdmin = userState?.IsAdmin ?? false;
        var entitlements = PlanEntitlementMatrix.ResolveEntitlements(planCode, isAdmin);
        var snapshot = new UserEntitlementSnapshot(
            userId,
            planCode,
            PlanCodes.GetDisplayName(planCode),
            entitlements);

        var until = userState?.ManualPlanUntilUtc;
        return new CachedDecision(snapshot, until > now ? until : null);
    }

    public async Task<EntitlementCheckResult> CheckAsync(
        Guid userId,
        string entitlementKey,
        CancellationToken cancellationToken = default)
    {
        // A paid operation must see committed revocations even when the Redis writer is offline.
        var snapshot = (await ReadCurrentAsync(userId, cancellationToken)).Snapshot;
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
