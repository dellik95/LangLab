using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

public sealed class ExternalLogin : Entity<Guid>
{
    private ExternalLogin() { }

    public Guid UserId { get; private set; }
    public string Issuer { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public DateTimeOffset LinkedAtUtc { get; private set; }

    public static ExternalLogin Create(Guid userId, string issuer, string subject, string email, DateTimeOffset nowUtc)
    {
        return new ExternalLogin
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Issuer = issuer.Trim().ToLowerInvariant(),
            Subject = subject.Trim(),
            Email = email.Trim().ToLowerInvariant(),
            LinkedAtUtc = nowUtc
        };
    }
}

public sealed class MfaCredential : Entity<Guid>
{
    private MfaCredential() { }

    public Guid UserId { get; private set; }
    public string SecretBase32 { get; private set; } = string.Empty;
    public bool IsEnabled { get; private set; }
    public DateTimeOffset? EnabledAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static MfaCredential CreatePending(Guid userId, string secretBase32, DateTimeOffset nowUtc)
    {
        return new MfaCredential
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            SecretBase32 = secretBase32,
            IsEnabled = false,
            UpdatedAtUtc = nowUtc
        };
    }

    public void RotatePendingSecret(string secretBase32, DateTimeOffset nowUtc)
    {
        SecretBase32 = secretBase32;
        IsEnabled = false;
        EnabledAtUtc = null;
        UpdatedAtUtc = nowUtc;
    }

    public void Activate(DateTimeOffset nowUtc)
    {
        IsEnabled = true;
        EnabledAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public void Disable(DateTimeOffset nowUtc)
    {
        IsEnabled = false;
        EnabledAtUtc = null;
        UpdatedAtUtc = nowUtc;
    }
}

public sealed class MfaRecoveryCode : Entity<Guid>
{
    private MfaRecoveryCode() { }

    public Guid UserId { get; private set; }
    public string CodeHash { get; private set; } = string.Empty;
    public DateTimeOffset? UsedAtUtc { get; private set; }

    public bool IsUnused => UsedAtUtc is null;

    public static MfaRecoveryCode Create(Guid userId, string codeHash)
    {
        return new MfaRecoveryCode
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            CodeHash = codeHash
        };
    }

    public void MarkUsed(DateTimeOffset nowUtc) => UsedAtUtc ??= nowUtc;
}

public sealed class OidcAuthState : Entity<Guid>
{
    private OidcAuthState() { }

    public string State { get; private set; } = string.Empty;
    public string Nonce { get; private set; } = string.Empty;
    public string Provider { get; private set; } = string.Empty;
    public string FlowKind { get; private set; } = "link"; // link | login
    public Guid? InitiatingUserId { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? ConsumedAtUtc { get; private set; }

    public bool IsValidAt(DateTimeOffset nowUtc) => ConsumedAtUtc is null && ExpiresAtUtc > nowUtc;

    public static OidcAuthState Create(
        string state,
        string nonce,
        string provider,
        string flowKind,
        Guid? initiatingUserId,
        DateTimeOffset nowUtc,
        TimeSpan ttl)
    {
        return new OidcAuthState
        {
            Id = Guid.CreateVersion7(),
            State = state,
            Nonce = nonce,
            Provider = provider.Trim().ToLowerInvariant(),
            FlowKind = flowKind,
            InitiatingUserId = initiatingUserId,
            ExpiresAtUtc = nowUtc.Add(ttl)
        };
    }

    public void Consume(DateTimeOffset nowUtc) => ConsumedAtUtc ??= nowUtc;
}

public sealed class MfaLoginChallenge : Entity<Guid>
{
    private MfaLoginChallenge() { }

    public Guid UserId { get; private set; }
    public string ChallengeTokenHash { get; private set; } = string.Empty;
    public bool RememberMe { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? ConsumedAtUtc { get; private set; }

    public bool IsValidAt(DateTimeOffset nowUtc) => ConsumedAtUtc is null && ExpiresAtUtc > nowUtc;

    public static MfaLoginChallenge Create(Guid userId, string tokenHash, bool rememberMe, DateTimeOffset nowUtc, TimeSpan ttl)
    {
        return new MfaLoginChallenge
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            ChallengeTokenHash = tokenHash,
            RememberMe = rememberMe,
            ExpiresAtUtc = nowUtc.Add(ttl)
        };
    }

    public void Consume(DateTimeOffset nowUtc) => ConsumedAtUtc ??= nowUtc;
}
