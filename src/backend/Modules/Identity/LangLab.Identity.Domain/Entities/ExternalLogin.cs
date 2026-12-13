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
