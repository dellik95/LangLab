using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class RefreshSessionAndScopedRoleTests
{
    [Theory]
    [InlineData("::ffff:192.168.14.32", "192.168.14.x")]
    [InlineData("2001:db8:3::cafe", "2001:0DB8:0003::xxxx")]
    [InlineData("not-an-address", null)]
    public void Mask_discards_host_and_invalid_values(string address, string? expected) =>
        Assert.Equal(expected, IpAddressMask.Mask(address));

    [Fact]
    public void RefreshSession_SummarizesUserAgentAndMasksIp()
    {
        var session = RefreshSession.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "hash-123",
            DateTimeOffset.UtcNow.AddDays(7),
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/131.0.0.0 Safari/537.36",
            DateTimeOffset.UtcNow,
            "192.168.14.88");

        Assert.Equal("Chrome on Windows", session.DeviceSummary);
        Assert.Equal("192.168.14.x", session.MaskedIp);
    }

    [Fact]
    public void User_GrantAndRevokeScopedRole_IncrementsCredentialsVersion()
    {
        var user = User.Register(
            Email.FromTrusted("editor@langlab.local"),
            "hash",
            "Editor",
            "uk",
            "es");
        var initialVersion = user.CredentialsVersion;

        var granted = user.GrantScopedRole(IdentityRoleIds.Editor, RoleScopeType.Language, "es");
        Assert.NotNull(granted);
        Assert.Equal(RoleScopeType.Language, granted!.ScopeType);
        Assert.Equal("es", granted.ScopeId);
        Assert.Equal(initialVersion + 1, user.CredentialsVersion);

        // Duplicate exact scoped role is ignored
        var dup = user.GrantScopedRole(IdentityRoleIds.Editor, RoleScopeType.Language, "es");
        Assert.Null(dup);

        // Revoking removes assignment and bumps CredentialsVersion again
        var revoked = user.RevokeRoleAssignment(granted.Id);
        Assert.NotNull(revoked);
        Assert.Equal(initialVersion + 2, user.CredentialsVersion);
        Assert.Empty(user.RoleAssignments);
    }
}
