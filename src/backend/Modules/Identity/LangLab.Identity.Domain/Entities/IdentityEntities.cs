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
            PlanCode = PlanCodes.Premium,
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
        if (Status == UserStatus.Blocked)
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

public sealed class Role : Entity<Guid>
{
    private Role() { }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;

    public static Role Create(Guid id, string code, string name) => new()
    {
        Id = id,
        Code = code,
        Name = name
    };
}

public sealed class RoleAssignment : AuditableEntity<Guid>
{
    private RoleAssignment() { }

    public Guid UserId { get; private set; }
    public Guid RoleId { get; private set; }
    public RoleScopeType ScopeType { get; private set; } = RoleScopeType.Global;
    public string? ScopeId { get; private set; }

    public Role? Role { get; private set; }

    public static RoleAssignment Create(Guid userId, Guid roleId, RoleScopeType scopeType, string? scopeId) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        RoleId = roleId,
        ScopeType = scopeType,
        ScopeId = scopeId
    };
}

public sealed class RefreshSession : AuditableEntity<Guid>
{
    private RefreshSession() { }

    public Guid UserId { get; private set; }
    public Guid FamilyId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public Guid? ReplacedBySessionId { get; private set; }
    public string DeviceInfo { get; private set; } = string.Empty;
    public DateTimeOffset LastActiveAtUtc { get; private set; }
    public string? MaskedIp { get; private set; }
    public string DeviceSummary { get; private set; } = "Unknown device";

    public bool IsRevoked => RevokedAtUtc.HasValue;
    public bool IsExpired(DateTimeOffset nowUtc) => ExpiresAtUtc <= nowUtc;

    public static RefreshSession Create(
        Guid userId,
        Guid familyId,
        string tokenHash,
        DateTimeOffset expiresAtUtc,
        string deviceInfo,
        DateTimeOffset? nowUtc = null,
        string? rawIp = null) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        FamilyId = familyId,
        TokenHash = tokenHash,
        ExpiresAtUtc = expiresAtUtc,
        DeviceInfo = deviceInfo.Length > IdentityLimits.DeviceInfoMaxLength
            ? deviceInfo[..IdentityLimits.DeviceInfoMaxLength]
            : deviceInfo,
        LastActiveAtUtc = nowUtc ?? DateTimeOffset.UtcNow,
        MaskedIp = MaskIpAddress(rawIp),
        DeviceSummary = SummarizeDevice(deviceInfo)
    };

    public static string SummarizeDevice(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent) || userAgent.Equals("unknown", StringComparison.OrdinalIgnoreCase))
        {
            return "Web browser";
        }

        var ua = userAgent;
        var browser = ua.Contains("Edg/", StringComparison.OrdinalIgnoreCase) ? "Edge"
            : ua.Contains("Chrome/", StringComparison.OrdinalIgnoreCase) ? "Chrome"
            : ua.Contains("Firefox/", StringComparison.OrdinalIgnoreCase) ? "Firefox"
            : ua.Contains("Safari/", StringComparison.OrdinalIgnoreCase) ? "Safari"
            : "Browser";

        var os = ua.Contains("Windows", StringComparison.OrdinalIgnoreCase) ? "Windows"
            : ua.Contains("Mac OS X", StringComparison.OrdinalIgnoreCase) ? "macOS"
            : ua.Contains("Android", StringComparison.OrdinalIgnoreCase) ? "Android"
            : ua.Contains("iPhone", StringComparison.OrdinalIgnoreCase) || ua.Contains("iPad", StringComparison.OrdinalIgnoreCase) ? "iOS"
            : ua.Contains("Linux", StringComparison.OrdinalIgnoreCase) ? "Linux"
            : "Desktop";

        return $"{browser} on {os}";
    }

    public static string? MaskIpAddress(string? rawIp)
    {
        if (string.IsNullOrWhiteSpace(rawIp)) return null;
        var trimmed = rawIp.Trim();
        if (trimmed is "::1" or "127.0.0.1") return "127.0.0.x";
        var parts = trimmed.Split('.');
        if (parts.Length == 4)
        {
            return $"{parts[0]}.{parts[1]}.{parts[2]}.x";
        }

        var colonParts = trimmed.Split(':');
        if (colonParts.Length >= 3)
        {
            return $"{colonParts[0]}:{colonParts[1]}:{colonParts[2]}::xxxx";
        }

        return null;
    }

    public void Revoke(DateTimeOffset revokedAtUtc, Guid? replacedBySessionId = null)
    {
        RevokedAtUtc ??= revokedAtUtc;
        ReplacedBySessionId ??= replacedBySessionId;
    }
}

public sealed class SecurityToken : AuditableEntity<Guid>
{
    private SecurityToken() { }

    public Guid UserId { get; private set; }
    public SecurityTokenPurpose Purpose { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? ConsumedAtUtc { get; private set; }

    public bool IsConsumed => ConsumedAtUtc.HasValue;
    public bool IsExpired(DateTimeOffset nowUtc) => ExpiresAtUtc <= nowUtc;

    public static SecurityToken Create(
        Guid userId,
        SecurityTokenPurpose purpose,
        string tokenHash,
        DateTimeOffset expiresAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        Purpose = purpose,
        TokenHash = tokenHash,
        ExpiresAtUtc = expiresAtUtc
    };

    public void Consume(DateTimeOffset consumedAtUtc)
    {
        ConsumedAtUtc ??= consumedAtUtc;
    }
}

public sealed class UserProfile
{
    private UserProfile() { }

    public Guid UserId { get; private set; }
    public string DisplayName { get; private set; } = string.Empty;
    public string UiLocale { get; private set; } = DefaultLocales.Ukrainian;
    public string NativeLanguage { get; private set; } = DefaultLocales.Ukrainian;
    public string Timezone { get; private set; } = OnboardingConstants.DefaultTimezone;
    public UiTheme Theme { get; private set; } = UiTheme.System;
    public string ActiveTargetLanguage { get; private set; } = DefaultLocales.Spanish;
    public int Version { get; private set; } = 1;
    public byte[] RowVersion { get; private set; } = [];

    public static UserProfile CreateDefault(
        Guid userId,
        string displayName,
        string uiLocale,
        string activeTargetLanguage) => new()
    {
        UserId = userId,
        DisplayName = displayName,
        UiLocale = uiLocale,
        NativeLanguage = uiLocale,
        Timezone = OnboardingConstants.DefaultTimezone,
        Theme = UiTheme.System,
        ActiveTargetLanguage = activeTargetLanguage,
        Version = 1
    };

    public void Update(
        string? displayName,
        string? uiLocale,
        string? nativeLanguage,
        string? timezone,
        UiTheme? theme,
        string? activeTargetLanguage)
    {
        if (displayName is not null)
        {
            DisplayName = displayName.Trim();
        }

        if (uiLocale is not null)
        {
            UiLocale = uiLocale;
        }

        if (nativeLanguage is not null)
        {
            NativeLanguage = nativeLanguage;
        }

        if (timezone is not null)
        {
            Timezone = timezone.Trim();
        }

        if (theme.HasValue)
        {
            Theme = theme.Value;
        }

        if (activeTargetLanguage is not null)
        {
            ActiveTargetLanguage = activeTargetLanguage;
        }

        Version++;
    }

    public void AnonymizeForDeletion()
    {
        DisplayName = "Deleted User";
        Timezone = OnboardingConstants.DefaultTimezone;
        Version++;
    }
}

public sealed class UserLanguageProfile : AuditableEntity<Guid>, ILanguageScoped
{
    private UserLanguageProfile() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public string LevelScale { get; private set; } = DefaultLocales.CefrScale;
    public string? LevelCode { get; private set; }
    public int DailyMinutes { get; private set; } = IdentityLimits.DefaultDailyMinutes;
    public OnboardingStep OnboardingStep { get; private set; } = OnboardingStep.NotStarted;
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public string GoalsJson { get; private set; } = "[]";
    public string InterestsJson { get; private set; } = "[]";
    public int Version { get; private set; } = 1;

    public static UserLanguageProfile Create(Guid userId, LanguageCode targetLanguage, string levelScale) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        TargetLanguage = targetLanguage,
        LevelScale = levelScale,
        DailyMinutes = IdentityLimits.DefaultDailyMinutes,
        OnboardingStep = OnboardingStep.NotStarted,
        Version = 1
    };

    public void ApplyUpdate(
        string? levelScale,
        string? levelCode,
        int? dailyMinutes,
        OnboardingStep? step,
        string? goalsJson,
        string? interestsJson,
        bool markCompleted,
        DateTimeOffset nowUtc)
    {
        if (levelScale is not null)
        {
            LevelScale = levelScale;
        }

        if (levelCode is not null)
        {
            LevelCode = levelCode;
        }

        if (dailyMinutes.HasValue)
        {
            DailyMinutes = dailyMinutes.Value;
        }

        if (step.HasValue)
        {
            OnboardingStep = step.Value;
        }

        if (goalsJson is not null)
        {
            GoalsJson = goalsJson;
        }

        if (interestsJson is not null)
        {
            InterestsJson = interestsJson;
        }

        if (markCompleted)
        {
            OnboardingStep = OnboardingStep.Completed;
            CompletedAtUtc ??= nowUtc;
        }

        Version++;
    }
}

public sealed class UserConsent : Entity<Guid>
{
    private UserConsent() { }

    public Guid UserId { get; private set; }
    public ConsentDocumentType DocumentType { get; private set; }
    public string DocumentVersion { get; private set; } = string.Empty;
    public DateTimeOffset AcceptedAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public string IpHash { get; private set; } = string.Empty;

    public static UserConsent Create(
        Guid userId,
        ConsentDocumentType documentType,
        string documentVersion,
        DateTimeOffset acceptedAtUtc,
        string ipHash) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        DocumentType = documentType,
        DocumentVersion = documentVersion,
        AcceptedAtUtc = acceptedAtUtc,
        IpHash = ipHash
    };
}

public sealed class AuditEntry : Entity<Guid>
{
    private AuditEntry() { }

    public Guid? ActorId { get; private set; }
    public Guid? TargetId { get; private set; }
    public AuditAction Action { get; private set; }
    public string? OldValueJson { get; private set; }
    public string? NewValueJson { get; private set; }
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static AuditEntry Create(
        Guid? actorId,
        Guid? targetId,
        AuditAction action,
        string? oldValueJson,
        string? newValueJson,
        string traceId,
        DateTimeOffset createdAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        ActorId = actorId,
        TargetId = targetId,
        Action = action,
        OldValueJson = oldValueJson,
        NewValueJson = newValueJson,
        TraceId = traceId,
        CreatedAtUtc = createdAtUtc
    };
}
