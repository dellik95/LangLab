using LangLab.BuildingBlocks.Application.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class UserEntitlementChecker(
    IdentityDbContext dbContext,
    IMemoryCache cache) : IEntitlementChecker
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);

    public async Task<UserEntitlementSnapshot> GetUserEntitlementsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = BuildCacheKey(userId);
        if (cache.TryGetValue(cacheKey, out UserEntitlementSnapshot? cached) && cached is not null)
        {
            return cached;
        }

        var userState = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.PlanCode,
                IsAdmin = u.RoleAssignments.Any(ra => ra.RoleId == IdentityRoleIds.Administrator)
            })
            .SingleOrDefaultAsync(cancellationToken);

        var planCode = PlanCodes.Normalize(userState?.PlanCode);
        var isAdmin = userState?.IsAdmin ?? false;
        var entitlements = PlanEntitlementMatrix.ResolveEntitlements(planCode, isAdmin);
        var snapshot = new UserEntitlementSnapshot(
            userId,
            planCode,
            PlanCodes.GetDisplayName(planCode),
            entitlements);

        cache.Set(cacheKey, snapshot, CacheTtl);
        return snapshot;
    }

    public async Task<EntitlementCheckResult> CheckAsync(
        Guid userId,
        string entitlementKey,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await GetUserEntitlementsAsync(userId, cancellationToken);
        var isAllowed = snapshot.Entitlements.TryGetValue(entitlementKey, out var granted) && granted;
        var requiredPlan = PlanEntitlementMatrix.GetRequiredPlanDisplayName(entitlementKey);

        return new EntitlementCheckResult(
            isAllowed,
            snapshot.PlanCode,
            snapshot.PlanName,
            entitlementKey,
            requiredPlan);
    }

    public void InvalidateCache(Guid userId) => cache.Remove(BuildCacheKey(userId));

    private static string BuildCacheKey(Guid userId) => $"entitlements:v1:{userId:N}";
}
