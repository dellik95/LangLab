using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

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
