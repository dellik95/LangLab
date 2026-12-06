using LangLab.BuildingBlocks.Application.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class UserBillingPlanSyncService(
    IdentityDbContext dbContext,
    IEntitlementChecker entitlementChecker) : IUserBillingPlanSync
{
    public async Task SyncUserPlanAsync(Guid userId, string planCode, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return;
        }

        user.ChangePlan(PlanCodes.Normalize(planCode));
        await dbContext.SaveChangesAsync(cancellationToken);
        entitlementChecker.InvalidateCache(userId);
    }
}
