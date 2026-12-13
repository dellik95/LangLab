using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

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
