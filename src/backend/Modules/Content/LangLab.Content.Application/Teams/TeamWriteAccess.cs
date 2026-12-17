using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Teams;
using LangLab.Identity.Contracts.Authorization;

namespace LangLab.Content.Application.Teams;

public sealed class TeamWriteAccess(IEntitlementChecker entitlements)
{
    // A manager's or invitee's own subscription cannot keep a downgraded team writable.
    public async Task<bool> IsReadOnlyAsync(Team team, CancellationToken ct) =>
        team.OwnerUserId == Guid.Empty || !(await entitlements.CheckAsync(team.OwnerUserId, EntitlementKeys.TeamManage, ct)).IsAllowed;

    public static ForbiddenFailure ReadOnly() =>
        new("TEAM_READ_ONLY", "The owner needs an active Team plan to make changes.");
}
