namespace LangLab.Identity.Contracts;

public sealed record CommunityProfile(string Email, string? DisplayName);

public interface ICommunityProfileReader
{
    Task<CommunityProfile?> FindAsync(Guid userId, CancellationToken ct);
}
