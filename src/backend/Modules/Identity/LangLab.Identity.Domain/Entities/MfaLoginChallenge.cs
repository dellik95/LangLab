using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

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
