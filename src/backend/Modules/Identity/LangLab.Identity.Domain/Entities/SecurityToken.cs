using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Domain.Entities;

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
