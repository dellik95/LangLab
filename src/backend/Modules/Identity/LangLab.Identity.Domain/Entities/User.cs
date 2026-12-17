using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Domain.Entities;

public sealed class User : AuditableAggregateRoot<Guid>
{
    private readonly List<RoleAssignment> _roleAssignments = [];
    private readonly List<RefreshSession> _refreshSessions = [];
    private readonly List<SecurityToken> _securityTokens = [];
    private readonly List<UserConsent> _consents = [];
    private readonly List<UserLanguageProfile> _languageProfiles = [];

    private User() { }

    public string Email { get; private set; } = string.Empty;
    public string NormalizedEmail { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public DateTimeOffset? EmailConfirmedAtUtc { get; private set; }
    public UserStatus Status { get; private set; } = UserStatus.Pending;
    public string PlanCode { get; private set; } = PlanCodes.Free;
    public string? ManualPlanCode { get; private set; }
    public DateTimeOffset? ManualPlanUntilUtc { get; private set; }
    public long BillingPlanRevision { get; private set; }
    public int CredentialsVersion { get; private set; } = 1;
    public int FailedLoginCount { get; private set; }
    public DateTimeOffset? LockoutEndUtc { get; private set; }

    public UserProfile? Profile { get; private set; }
    public IReadOnlyCollection<RoleAssignment> RoleAssignments => _roleAssignments.AsReadOnly();
    public IReadOnlyCollection<RefreshSession> RefreshSessions => _refreshSessions.AsReadOnly();
    public IReadOnlyCollection<SecurityToken> SecurityTokens => _securityTokens.AsReadOnly();
    public IReadOnlyCollection<UserConsent> Consents => _consents.AsReadOnly();
    public IReadOnlyCollection<UserLanguageProfile> LanguageProfiles => _languageProfiles.AsReadOnly();

    public static User Register(Email email, string passwordHash, string displayName, string uiLocale, string activeTargetLanguage)
    {
        var userId = Guid.CreateVersion7();
        var user = new User
        {
            Id = userId,
            Email = email.Value,
            NormalizedEmail = email.Normalized,
            PasswordHash = passwordHash,
            Status = UserStatus.Pending,
            CredentialsVersion = 1,
            Profile = UserProfile.CreateDefault(userId, displayName, uiLocale, activeTargetLanguage)
        };

        return user;
    }

    public static User CreateBootstrappedAdmin(
        Email email,
        string passwordHash,
        string displayName,
        DateTimeOffset nowUtc)
    {
        var userId = Guid.CreateVersion7();
        return new User
        {
            Id = userId,
            Email = email.Value,
            NormalizedEmail = email.Normalized,
            PasswordHash = passwordHash,
            EmailConfirmedAtUtc = nowUtc,
            Status = UserStatus.Active,
            // Bootstrap access is independent of the billing projection.
            ManualPlanCode = PlanCodes.Pro,
            CredentialsVersion = 1,
            Profile = UserProfile.CreateDefault(userId, displayName, DefaultLocales.Ukrainian, DefaultLocales.Spanish)
        };
    }

    public void AssignRole(Guid roleId, RoleScopeType scopeType = RoleScopeType.Global, string? scopeId = null)
    {
        if (_roleAssignments.Any(r => r.RoleId == roleId && r.ScopeType == scopeType && r.ScopeId == scopeId))
        {
            return;
        }

        _roleAssignments.Add(RoleAssignment.Create(Id, roleId, scopeType, scopeId));
    }

    public void ReplaceGlobalRoles(Guid roleId)
    {
        _roleAssignments.RemoveAll(r => r.ScopeType == RoleScopeType.Global);
        _roleAssignments.Add(RoleAssignment.Create(Id, roleId, RoleScopeType.Global, null));
        CredentialsVersion++;
    }

    public RoleAssignment? GrantScopedRole(Guid roleId, RoleScopeType scopeType, string? scopeId)
    {
        var normalizedScope = scopeType == RoleScopeType.Global
            ? null
            : string.IsNullOrWhiteSpace(scopeId) ? null : scopeId.Trim();

        if (_roleAssignments.Any(r =>
            r.RoleId == roleId &&
            r.ScopeType == scopeType &&
            string.Equals(r.ScopeId, normalizedScope, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var created = RoleAssignment.Create(Id, roleId, scopeType, normalizedScope);
        _roleAssignments.Add(created);
        CredentialsVersion++;
        return created;
    }

    public RoleAssignment? RevokeRoleAssignment(Guid assignmentId)
    {
        var target = _roleAssignments.FirstOrDefault(r => r.Id == assignmentId);
        if (target is null)
        {
            return null;
        }

        _roleAssignments.Remove(target);
        CredentialsVersion++;
        return target;
    }

    public void BumpCredentialsVersion()
    {
        CredentialsVersion++;
    }

    public bool TryApplyBillingPlan(long revision, string planCode)
    {
        if (revision <= BillingPlanRevision) return false;
        if (!PlanCodes.IsValid(planCode)) throw new ArgumentException("Unknown billing plan.", nameof(planCode));

        ChangePlan(planCode);
        BillingPlanRevision = revision;
        return true;
    }

    public void SetManualPlan(string planCode, DateTimeOffset? until)
    {
        var normalized = PlanCodes.Normalize(planCode);
        ManualPlanCode = normalized == PlanCodes.Free ? null : normalized;
        ManualPlanUntilUtc = ManualPlanCode is null ? null : until?.ToUniversalTime();
    }

    public string EffectivePlan(DateTimeOffset now) =>
        ResolvePlan(PlanCode, ManualPlanCode, ManualPlanUntilUtc, now);

    public static string ResolvePlan(string? billing, string? grant, DateTimeOffset? until, DateTimeOffset now)
    {
        return until <= now ? PlanCodes.Normalize(billing) : PlanCodes.Highest(billing, grant);
    }

    public void ChangePlan(string planCode)
    {
        PlanCode = PlanCodes.Normalize(planCode);
    }

    public void RecordConsent(ConsentDocumentType documentType, string version, DateTimeOffset acceptedAtUtc, string ipHash)
    {
        _consents.Add(UserConsent.Create(Id, documentType, version, acceptedAtUtc, ipHash));
    }

    public CommandOutcome ConfirmEmail(DateTimeOffset confirmedAtUtc)
    {
        if (Status is UserStatus.Blocked or UserStatus.Deleted)
        {
            return (DomainFailure)new ForbiddenFailure(ErrorCodes.Forbidden, "Account is blocked.");
        }

        EmailConfirmedAtUtc ??= confirmedAtUtc;
        Status = UserStatus.Active;
        return Success.Value;
    }

    public void RecordFailedLogin(DateTimeOffset nowUtc)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= IdentityLimits.MaxFailedLoginAttempts)
        {
            LockoutEndUtc = nowUtc.AddMinutes(IdentityLimits.LockoutDurationMinutes);
        }
    }

    public void ResetFailedLogins()
    {
        FailedLoginCount = 0;
        LockoutEndUtc = null;
    }

    public bool IsLockedOut(DateTimeOffset nowUtc) =>
        LockoutEndUtc.HasValue && LockoutEndUtc.Value > nowUtc;

    public void ChangePassword(string newPasswordHash)
    {
        PasswordHash = newPasswordHash;
        CredentialsVersion++;
        ResetFailedLogins();
    }

    public CommandOutcome Block()
    {
        if (Status == UserStatus.Deleted)
            return (DomainFailure)new ForbiddenFailure(ErrorCodes.Forbidden, "Account is unavailable.");
        if (Status == UserStatus.Blocked)
        {
            return Success.Value;
        }

        Status = UserStatus.Blocked;
        CredentialsVersion++;
        return Success.Value;
    }

    public bool AnonymizeForDeletion(DateTimeOffset nowUtc)
    {
        if (Status == UserStatus.Deleted)
        {
            return false;
        }

        var anonymizedEmail = $"deleted-{Id:N}@anonymized.langlab.local";
        Email = anonymizedEmail;
        NormalizedEmail = anonymizedEmail.ToUpperInvariant();
        PasswordHash = "DELETED";
        Status = UserStatus.Deleted;
        SetManualPlan(PlanCodes.Free, null);
        CredentialsVersion++;
        ResetFailedLogins();

        Profile?.AnonymizeForDeletion();
        return true;
    }

    public CommandOutcome Unblock()
    {
        if (Status != UserStatus.Blocked)
        {
            return Success.Value;
        }

        Status = EmailConfirmedAtUtc.HasValue ? UserStatus.Active : UserStatus.Pending;
        CredentialsVersion++;
        return Success.Value;
    }
}
