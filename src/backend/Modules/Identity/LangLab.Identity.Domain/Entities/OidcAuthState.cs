using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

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
