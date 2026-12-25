using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Notifications.Domain.Entities;

public sealed class PushSubscription : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string Endpoint { get; private set; } = string.Empty;
    public string P256dh { get; private set; } = string.Empty;
    public string Auth { get; private set; } = string.Empty;
    public string? UserAgent { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private PushSubscription() { }

    public static PushSubscription Create(
        Guid userId,
        string endpoint,
        string p256dh,
        string auth,
        string? userAgent,
        DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        Endpoint = endpoint.Trim(),
        P256dh = p256dh.Trim(),
        Auth = auth.Trim(),
        UserAgent = string.IsNullOrWhiteSpace(userAgent) ? null : userAgent.Trim()[..Math.Min(256, userAgent.Trim().Length)],
        CreatedAtUtc = nowUtc
    };
}
