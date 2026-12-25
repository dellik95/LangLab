using LangLab.Billing.Contracts;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Ai.Tests;

internal sealed class TestEntitlements : IEntitlementChecker
{
    internal string Plan { get; set; } = PlanCodes.Pro;

    public Task<EntitlementCheckResult> CheckAsync(Guid userId, string entitlementKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(new EntitlementCheckResult(PlanEntitlementMatrix.ResolveEntitlements(Plan)[entitlementKey],
            Plan, PlanCodes.GetDisplayName(Plan), entitlementKey, PlanEntitlementMatrix.GetRequiredPlanDisplayName(entitlementKey)));

    public Task<UserEntitlementSnapshot> GetUserEntitlementsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new UserEntitlementSnapshot(
            userId, Plan, PlanCodes.GetDisplayName(Plan),
            PlanEntitlementMatrix.ResolveEntitlements(Plan)));

    public Task InvalidateCacheAsync(Guid userId) => Task.CompletedTask;
}
