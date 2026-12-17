using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.AdminUsers;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class AdminUsersHandlerTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(IdentityRoles.Administrator, true, true, true, true, true)]
    [InlineData(IdentityRoles.Publisher, true, true, true, false, false)]
    [InlineData(IdentityRoles.Reviewer, false, true, false, false, false)]
    [InlineData(IdentityRoles.Editor, true, false, false, false, false)]
    [InlineData(IdentityRoles.Support, false, false, false, true, false)]
    [InlineData(IdentityRoles.Student, false, false, false, false, false)]
    [InlineData("Unknown", false, false, false, false, false)]
    public void Overview_shows_only_the_permissions_of_each_role(
        string code, bool edit, bool review, bool publish, bool support, bool admin)
    {
        var role = new RoleDefinitionDto(Guid.NewGuid(), code, code);
        Assert.Equal((edit, review, publish, support, admin), (role.Edit, role.Review, role.Publish, role.Support, role.Admin));
        Assert.Equal(edit || review || publish || support || admin, role.IsStaff);
    }

    [Fact]
    public void Temporary_plan_preserves_billing_and_expires_at_the_exact_deadline()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal("team", User.ResolvePlan("premium", "team", now.AddSeconds(1), now));
        Assert.Equal("pro", User.ResolvePlan("premium", "team", now, now));
        Assert.Equal("team", User.ResolvePlan("team", "premium", now.AddDays(1), now));
        Assert.Equal("pro", User.ResolvePlan("free", "premium", null, now));
        Assert.Equal("ultra", User.ResolvePlan("ultra", "premium", null, now));
        Assert.Equal("ultra", User.ResolvePlan("pro", "ultra", now.AddMinutes(1), now));
        Assert.Equal("pro", User.ResolvePlan("pro", "ultra", now, now));
    }

    [Fact]
    public async Task AdminUsers_BlocksLastAdminRemoval_AndRevokesSessionsOnStudentBlock()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"admin-users-{Guid.NewGuid()}")
            .Options;

        await using var db = new IdentityDbContext(dbOptions);
        db.Roles.AddRange(
            Role.Create(IdentityRoleIds.Student, IdentityRoles.Student, IdentityRoleNames.StudentDisplayName),
            Role.Create(IdentityRoleIds.Administrator, IdentityRoles.Administrator, IdentityRoleNames.AdministratorDisplayName));

        var admin = User.CreateBootstrappedAdmin(Email.FromTrusted("admin@langlab.eu"), "h", "Admin", FixedNow);
        admin.AssignRole(IdentityRoleIds.Administrator);

        var student = User.Register(Email.FromTrusted("student@langlab.eu"), "h", "Student", DefaultLocales.Ukrainian, DefaultLocales.Spanish);
        student.AssignRole(IdentityRoleIds.Student);
        student.ConfirmEmail(FixedNow);

        var session = RefreshSession.Create(student.Id, Guid.CreateVersion7(), "token-hash", FixedNow.AddDays(7), "ua", FixedNow);
        db.Users.AddRange(admin, student);
        db.RefreshSessions.Add(session);
        await db.SaveChangesAsync();

        var handler = new UpdateAdminUserCommandHandler(new AdminUserRepository(db), new FixedClock(FixedNow));

        // Blocking the only active administrator must return 409 Conflict
        var blockAdminOutcome = await handler.HandleAsync(
            admin.Id,
            new UpdateAdminUserRequest(null, UserStatus.Blocked, admin.CredentialsVersion),
            admin.Id,
            "trace-1");
        var failure = Assert.IsType<DomainFailure>(blockAdminOutcome.Value);
        var conflict = Assert.IsType<ConflictFailure>(failure.Value);
        Assert.Equal(IdentityErrorCodes.LastAdminCannotBeRemoved, conflict.Code);

        // Blocking student revokes all sessions and writes audit entry
        var blockStudentOutcome = await handler.HandleAsync(
            student.Id,
            new UpdateAdminUserRequest(null, UserStatus.Blocked, student.CredentialsVersion),
            admin.Id,
            "trace-2");
        var updated = Assert.IsType<AdminUserSummaryDto>(blockStudentOutcome.Value);
        Assert.Equal(UserStatus.Blocked, updated.Status);
        Assert.True((await db.RefreshSessions.SingleAsync()).IsRevoked);
        var audit = Assert.Single(db.AuditEntries);
        Assert.Equal(AuditAction.UserBlocked, audit.Action);
        Assert.Equal(admin.Id, audit.ActorId);
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
