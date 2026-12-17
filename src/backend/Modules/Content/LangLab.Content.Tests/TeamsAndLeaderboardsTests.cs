using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Leaderboards;
using LangLab.Content.Application.Teams;
using LangLab.Content.Domain.Leaderboards;
using LangLab.Content.Domain.Teams;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts.Authorization;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class TeamsAndLeaderboardsTests
{
    private sealed class FakeClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private sealed class TeamEntitlements : IEntitlementChecker
    {
        public Guid? DowngradedOwner { get; set; }
        public Task<EntitlementCheckResult> CheckAsync(Guid userId, string entitlementKey, CancellationToken cancellationToken = default)
        {
            Assert.Equal(EntitlementKeys.TeamManage, entitlementKey);
            var allowed = userId != DowngradedOwner;
            var plan = allowed ? PlanCodes.Team : PlanCodes.Ultra;
            return Task.FromResult(new EntitlementCheckResult(allowed, plan, PlanCodes.GetDisplayName(plan), entitlementKey, "Team"));
        }

        public Task<UserEntitlementSnapshot> GetUserEntitlementsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task InvalidateCacheAsync(Guid userId) => Task.CompletedTask;
    }

    private sealed class InMemoryTeamRepo : ITeamRepository
    {
        public List<Team> Teams { get; } = [];
        public List<TeamMember> Members { get; } = [];
        public List<TeamInvitation> Invitations { get; } = [];
        public List<TeamCourseAssignment> Assignments { get; } = [];
        public Dictionary<Guid, MemberActivitySlice> Slices { get; } = [];

        public Task<IReadOnlyList<(Team Team, string Role, int ActiveMemberCount)>> ListTeamsForUserAsync(Guid userId, CancellationToken ct)
        {
            var my = Members.Where(m => m.UserId == userId && m.IsActive).ToList();
            var res = my.Select(m => (Teams.Single(t => t.Id == m.TeamId), m.Role, Members.Count(x => x.TeamId == m.TeamId && x.IsActive))).ToList();
            return Task.FromResult<IReadOnlyList<(Team, string, int)>>(res);
        }

        public Task<Team?> FindTeamAsync(Guid teamId, CancellationToken ct) => Task.FromResult(Teams.FirstOrDefault(t => t.Id == teamId));
        public Task<TeamMember?> FindActiveMembershipAsync(Guid teamId, Guid userId, CancellationToken ct) => Task.FromResult(Members.FirstOrDefault(m => m.TeamId == teamId && m.UserId == userId && m.IsActive));
        public Task<TeamMember?> FindAnyMembershipAsync(Guid teamId, Guid userId, CancellationToken ct) => Task.FromResult(Members.FirstOrDefault(m => m.TeamId == teamId && m.UserId == userId));
        public Task<IReadOnlyList<TeamMember>> ListActiveMembersAsync(Guid teamId, CancellationToken ct) => Task.FromResult<IReadOnlyList<TeamMember>>(Members.Where(m => m.TeamId == teamId && m.IsActive).ToList());
        public Task<int> CountActiveMembersAsync(Guid teamId, CancellationToken ct) => Task.FromResult(Members.Count(m => m.TeamId == teamId && m.IsActive));
        public Task AddTeamAsync(Team team, TeamMember ownerMember, CancellationToken ct) { Teams.Add(team); Members.Add(ownerMember); return Task.CompletedTask; }
        public Task AddInvitationAsync(TeamInvitation invitation, CancellationToken ct) { Invitations.Add(invitation); return Task.CompletedTask; }
        public Task<TeamInvitation?> FindInvitationByTokenHashAsync(string tokenHash, CancellationToken ct) => Task.FromResult(Invitations.FirstOrDefault(i => i.TokenHash == tokenHash));
        public Task AddMemberAsync(TeamMember member, CancellationToken ct) { Members.Add(member); return Task.CompletedTask; }
        public Task<TeamCourseAssignment?> FindAssignmentAsync(Guid teamId, Guid courseId, CancellationToken ct) => Task.FromResult(Assignments.FirstOrDefault(a => a.TeamId == teamId && a.CourseId == courseId));
        public Task AddAssignmentAsync(TeamCourseAssignment assignment, CancellationToken ct) { Assignments.Add(assignment); return Task.CompletedTask; }
        public Task<IReadOnlyList<TeamCourseAssignment>> ListAssignmentsAsync(Guid teamId, CancellationToken ct) => Task.FromResult<IReadOnlyList<TeamCourseAssignment>>(Assignments.Where(a => a.TeamId == teamId).ToList());
        public Task<IReadOnlyDictionary<Guid, CourseBasicInfo>> GetCoursesInfoAsync(IReadOnlyCollection<Guid> courseIds, string targetLanguage, CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<Guid, CourseBasicInfo>>(courseIds.ToDictionary(id => id, id => new CourseBasicInfo(id, "Spanish A1", "A1")));
        public Task<bool> TrySaveTeamAsync(CancellationToken ct) => Task.FromResult(true);
        public Task<IReadOnlyDictionary<Guid, MemberActivitySlice>> ComputeMembershipBoundedActivityAsync(IReadOnlyList<TeamMember> members, string targetLanguage, DateTimeOffset nowUtc, CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<Guid, MemberActivitySlice>>(Slices);
        public Task<IReadOnlyDictionary<Guid, int>> CountCourseCompletionsByMembersAsync(IReadOnlyList<TeamCourseAssignment> assignments, IReadOnlyList<TeamMember> members, DateTimeOffset nowUtc, CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<Guid, int>>(new Dictionary<Guid, int>());
        public Task<bool> TryAcceptInvitationAtomicallyAsync(TeamInvitation invitation, Team team, Guid userId, string displayName, string email, DateTimeOffset nowUtc, CancellationToken ct)
        {
            if (!invitation.IsUsableAt(nowUtc)) return Task.FromResult(false);
            if (Members.Count(m => m.TeamId == team.Id && m.IsActive) >= team.SeatLimit) return Task.FromResult(false);
            Members.Add(TeamMember.Create(team.Id, userId, displayName, email, "Member", nowUtc));
            invitation.MarkAccepted(nowUtc);
            return Task.FromResult(true);
        }
        public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class InMemoryLeaderboardRepo : ILeaderboardRepository
    {
        public List<LeaderboardOptIn> Prefs { get; } = [];
        public List<UserPeriodXpRow> XpRows { get; } = [];
        public List<GroupChallenge> Challenges { get; } = [];

        public Task<LeaderboardOptIn?> FindPreferenceAsync(Guid userId, string targetLanguage, CancellationToken ct) =>
            Task.FromResult(Prefs.FirstOrDefault(p => p.UserId == userId && p.TargetLanguage == targetLanguage));
        public Task AddPreferenceAsync(LeaderboardOptIn preference, CancellationToken ct) { Prefs.Add(preference); return Task.CompletedTask; }
        public Task<IReadOnlyList<UserPeriodXpRow>> QueryOptedInPeriodXpAsync(string targetLanguage, DateTimeOffset fromUtc, DateTimeOffset toUtc, Guid? teamId, CancellationToken ct)
        {
            var optedIds = Prefs.Where(p => p.TargetLanguage == targetLanguage && p.IsOptedIn).Select(p => p.UserId).ToHashSet();
            var rows = XpRows.Where(r => optedIds.Contains(r.UserId)).ToList();
            return Task.FromResult<IReadOnlyList<UserPeriodXpRow>>(rows);
        }
        public Task<int> GetUserPeriodXpAsync(Guid userId, string targetLanguage, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct) =>
            Task.FromResult(XpRows.FirstOrDefault(r => r.UserId == userId)?.PeriodXp ?? 0);
        public Task<IReadOnlyList<GroupChallenge>> ListTeamChallengesAsync(Guid teamId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<GroupChallenge>>(Challenges.Where(c => c.TeamId == teamId).ToList());
        public Task AddChallengeAsync(GroupChallenge challenge, CancellationToken ct) { Challenges.Add(challenge); return Task.CompletedTask; }
        public Task<int> ComputeTeamChallengeProgressAsync(Guid teamId, string metric, string targetLanguage, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct) =>
            Task.FromResult(120);
        public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;
    }

    [Fact]
    public async Task Downgrade_preserves_history_and_freezes_every_write_until_the_owner_renews()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));
        var repo = new InMemoryTeamRepo();
        var leaderboard = new InMemoryLeaderboardRepo();
        var grants = new TeamEntitlements();
        var access = new TeamWriteAccess(grants);
        var owner = Guid.NewGuid();
        var manager = Guid.NewGuid();
        var invitee = Guid.NewGuid();
        var team = Assert.IsType<TeamSummaryDto>((await new CreateTeamCommandHandler(repo, clock)
            .HandleAsync(owner, "Owner", "owner@example.com", new CreateTeamRequest("Study"))).Value);
        repo.Members.Add(TeamMember.Create(team.Id, manager, "Manager", "manager@example.com", TeamRoles.Manager, clock.UtcNow));
        var invites = new CreateInviteCommandHandler(repo, clock, access);
        var accept = new AcceptInviteCommandHandler(repo, clock, access);
        var progress = new GetTeamProgressQueryHandler(repo, clock, access);
        var invite = Assert.IsType<TeamInviteCreatedDto>((await invites.HandleAsync(team.Id, manager, new("test@example.com"))).Value);
        grants.DowngradedOwner = owner;

        static void ReadOnly(object? result) =>
            Assert.IsType<ForbiddenFailure>(Assert.IsType<DomainFailure>(result).Value);

        ReadOnly((await invites.HandleAsync(team.Id, manager, new("other@example.com"))).Value);
        ReadOnly((await accept.HandleAsync(invitee, "Student", invite.Email, new(invite.RawToken))).Value);
        ReadOnly((await new AssignCourseCommandHandler(repo, clock, access).HandleAsync(team.Id, manager, new(Guid.NewGuid()))).Value);
        ReadOnly((await new RemoveMemberCommandHandler(repo, clock, access).HandleAsync(team.Id, owner, manager)).Value);
        ReadOnly((await new CreateTeamChallengeCommandHandler(leaderboard, repo, clock, access)
            .HandleAsync(team.Id, manager, new("Goal", "xp", 500))).Value);
        var report = Assert.IsType<TeamProgressDto>((await progress.HandleAsync(team.Id, manager)).Value);
        Assert.True(report.IsReadOnly);
        Assert.Equal(2, report.Members.Count);
        Assert.Single(repo.Invitations);
        Assert.Empty(repo.Assignments);
        Assert.Empty(leaderboard.Challenges);

        grants.DowngradedOwner = null;
        Assert.False(Assert.IsType<TeamProgressDto>((await progress.HandleAsync(team.Id, owner)).Value).IsReadOnly);
        Assert.IsType<TeamSummaryDto>((await accept.HandleAsync(invitee, "Student", invite.Email, new(invite.RawToken))).Value);
    }

    [Fact]
    public async Task TeamInvite_EnforcesSeatLimit_SingleUse_AndImmediateRemovalIsolation()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero));
        var repo = new InMemoryTeamRepo();
        var access = new TeamWriteAccess(new TeamEntitlements());
        var createTeamCommand = new CreateTeamCommandHandler(repo, clock);
        var createInviteCommand = new CreateInviteCommandHandler(repo, clock, access);
        var acceptInviteCommand = new AcceptInviteCommandHandler(repo, clock, access);
        var getTeamProgressQuery = new GetTeamProgressQueryHandler(repo, clock, access);
        var removeMemberCommand = new RemoveMemberCommandHandler(repo, clock, access);

        var ownerId = Guid.CreateVersion7();
        var user2Id = Guid.CreateVersion7();
        var user3Id = Guid.CreateVersion7();

        var created = (TeamSummaryDto)(await createTeamCommand.HandleAsync(ownerId, "Owner", "o@x.com", new CreateTeamRequest("Sales ES", "es", SeatLimit: 2))).Value!;
        var inv1 = (TeamInviteCreatedDto)(await createInviteCommand.HandleAsync(created.Id, ownerId, new CreateTeamInviteRequest("u2@x.com"))).Value!;

        // User 2 accepts invite -> fills seat 2/2
        var wrongRecipient = await acceptInviteCommand.HandleAsync(user3Id, "Other", "test@example.com", new AcceptTeamInviteRequest(inv1.RawToken));
        Assert.IsType<ForbiddenFailure>(Assert.IsType<DomainFailure>(wrongRecipient.Value).Value);
        var accept1 = await acceptInviteCommand.HandleAsync(user2Id, "User 2", "u2@x.com", new AcceptTeamInviteRequest(inv1.RawToken));
        Assert.IsType<TeamSummaryDto>(accept1.Value);

        // Reusing same token fails (single-use)
        var reuse = await acceptInviteCommand.HandleAsync(user3Id, "User 3", "u3@x.com", new AcceptTeamInviteRequest(inv1.RawToken));
        var reuseFail = Assert.IsType<DomainFailure>(reuse.Value);
        Assert.IsType<ConflictFailure>(reuseFail.Value);

        // Creating another invite when 2/2 seats occupied fails
        var overCap = await createInviteCommand.HandleAsync(created.Id, ownerId, new CreateTeamInviteRequest("u3@x.com"));
        var overCapFail = Assert.IsType<DomainFailure>(overCap.Value);
        Assert.IsType<ConflictFailure>(overCapFail.Value);

        // Non-member cannot read progress (strict isolation)
        var nonMemberProgress = await getTeamProgressQuery.HandleAsync(created.Id, user3Id);
        var nonMemberFail = Assert.IsType<DomainFailure>(nonMemberProgress.Value);
        Assert.IsType<ForbiddenFailure>(nonMemberFail.Value);

        // Remove user 2 -> immediate loss of access (403)
        var removed = await removeMemberCommand.HandleAsync(created.Id, ownerId, user2Id);
        Assert.True((bool)removed.Value!);

        var afterRemoval = await getTeamProgressQuery.HandleAsync(created.Id, user2Id);
        var afterRemovalFail = Assert.IsType<DomainFailure>(afterRemoval.Value);
        Assert.IsType<ForbiddenFailure>(afterRemovalFail.Value);
    }

    [Fact]
    public async Task Leaderboard_OptInOnly_DeterministicTieBreaker_AndImmediateOptOut()
    {
        var now = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
        var clock = new FakeClock(now);
        var teamRepo = new InMemoryTeamRepo();
        var lbRepo = new InMemoryLeaderboardRepo();
        var getLeaderboardPreferenceQuery = new GetLeaderboardPreferenceQueryHandler(lbRepo);
        var updatePreferenceCommand = new UpdatePreferenceCommandHandler(lbRepo, clock);
        var getLeaderboardQuery = new GetLeaderboardQueryHandler(lbRepo, teamRepo, clock);

        var alice = Guid.CreateVersion7();
        var bob = Guid.CreateVersion7();
        var charlie = Guid.CreateVersion7(); // not opted in

        // Default preference is opted-out
        var defaultPref = await getLeaderboardPreferenceQuery.HandleAsync(charlie, "es", "Charlie");
        Assert.False(defaultPref.IsOptedIn);

        await updatePreferenceCommand.HandleAsync(alice, new UpdateLeaderboardPreferenceRequest("es", true, "AliceES"));
        await updatePreferenceCommand.HandleAsync(bob, new UpdateLeaderboardPreferenceRequest("es", true, "BobES"));

        // Alice and Bob tie at 450 XP, but Bob earned first -> Bob ranks #1 deterministically
        lbRepo.XpRows.Add(new UserPeriodXpRow(alice, "AliceES", 450, now.AddHours(-1)));
        lbRepo.XpRows.Add(new UserPeriodXpRow(bob, "BobES", 450, now.AddHours(-3)));
        lbRepo.XpRows.Add(new UserPeriodXpRow(charlie, "Charlie", 999, now.AddHours(-5)));

        var board = (LeaderboardResponseDto)(await getLeaderboardQuery.HandleAsync(alice, "weekly", "global", "es", null)).Value!;
        Assert.Equal(2, board.Entries.Count); // Charlie excluded!
        Assert.Equal(bob, board.Entries[0].UserId);
        Assert.Equal(alice, board.Entries[1].UserId);
        Assert.Equal("Gold", board.Entries[0].League);

        // Bob opts out -> disappears immediately
        await updatePreferenceCommand.HandleAsync(bob, new UpdateLeaderboardPreferenceRequest("es", false, "BobES"));
        var afterOptOut = (LeaderboardResponseDto)(await getLeaderboardQuery.HandleAsync(alice, "weekly", "global", "es", null)).Value!;
        Assert.Single(afterOptOut.Entries);
        Assert.Equal(alice, afterOptOut.Entries[0].UserId);
    }
}
