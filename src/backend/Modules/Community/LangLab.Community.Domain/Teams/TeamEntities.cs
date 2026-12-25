using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Community.Domain.Teams;

public sealed class Team : Entity<Guid>
{
    private Team() { }

    public Guid OwnerUserId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string TargetLanguage { get; private set; } = "es";
    public int SeatLimit { get; private set; } = 10;
    public Guid? SubscriptionId { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Team Create(
        Guid ownerUserId,
        string name,
        string targetLanguage,
        int seatLimit,
        Guid? subscriptionId,
        DateTimeOffset nowUtc)
    {
        return new Team
        {
            Id = Guid.CreateVersion7(),
            OwnerUserId = ownerUserId,
            Name = name.Trim(),
            TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant(),
            SeatLimit = Math.Clamp(seatLimit, 1, 500),
            SubscriptionId = subscriptionId,
            CreatedAtUtc = nowUtc
        };
    }

    public void UpdateSeatLimit(int seatLimit)
    {
        SeatLimit = Math.Clamp(seatLimit, 1, 500);
    }
}

public sealed class TeamMember : Entity<Guid>
{
    private TeamMember() { }

    public Guid TeamId { get; private set; }
    public Guid UserId { get; private set; }
    public string DisplayName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string Role { get; private set; } = TeamRoles.Member; // Owner | Manager | Member
    public DateTimeOffset JoinedAtUtc { get; private set; }
    public DateTimeOffset? RemovedAtUtc { get; private set; }

    public bool IsActive => RemovedAtUtc is null;

    public static TeamMember Create(
        Guid teamId,
        Guid userId,
        string displayName,
        string email,
        string role,
        DateTimeOffset nowUtc)
    {
        return new TeamMember
        {
            Id = Guid.CreateVersion7(),
            TeamId = teamId,
            UserId = userId,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? email : displayName.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            Role = role,
            JoinedAtUtc = nowUtc
        };
    }

    public void Remove(DateTimeOffset nowUtc)
    {
        RemovedAtUtc ??= nowUtc;
    }

    public void Reactivate(string displayName, string email, string role, DateTimeOffset nowUtc)
    {
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? email : displayName.Trim();
        Email = email.Trim().ToLowerInvariant();
        Role = role;
        JoinedAtUtc = nowUtc;
        RemovedAtUtc = null;
    }
}

public sealed class TeamInvitation : Entity<Guid>
{
    private TeamInvitation() { }

    public Guid TeamId { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? AcceptedAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public bool IsUsableAt(DateTimeOffset nowUtc) =>
        AcceptedAtUtc is null && RevokedAtUtc is null && ExpiresAtUtc > nowUtc;

    public static TeamInvitation Create(
        Guid teamId,
        string email,
        string tokenHash,
        Guid createdBy,
        DateTimeOffset nowUtc,
        TimeSpan ttl)
    {
        return new TeamInvitation
        {
            Id = Guid.CreateVersion7(),
            TeamId = teamId,
            Email = email.Trim().ToLowerInvariant(),
            TokenHash = tokenHash,
            CreatedBy = createdBy,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = nowUtc.Add(ttl)
        };
    }

    public void MarkAccepted(DateTimeOffset nowUtc) => AcceptedAtUtc = nowUtc;
    public void Revoke(DateTimeOffset nowUtc) => RevokedAtUtc ??= nowUtc;
}

public sealed class TeamCourseAssignment : Entity<Guid>
{
    private TeamCourseAssignment() { }

    public Guid TeamId { get; private set; }
    public Guid CourseId { get; private set; }
    public DateTimeOffset? DueAtUtc { get; private set; }
    public Guid AssignedBy { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static TeamCourseAssignment Create(
        Guid teamId,
        Guid courseId,
        DateTimeOffset? dueAtUtc,
        Guid assignedBy,
        DateTimeOffset nowUtc)
    {
        return new TeamCourseAssignment
        {
            Id = Guid.CreateVersion7(),
            TeamId = teamId,
            CourseId = courseId,
            DueAtUtc = dueAtUtc,
            AssignedBy = assignedBy,
            CreatedAtUtc = nowUtc
        };
    }

    public void UpdateDueDate(DateTimeOffset? dueAtUtc) => DueAtUtc = dueAtUtc;
}
