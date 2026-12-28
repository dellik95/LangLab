
namespace LangLab.Identity.Application.Features.Sessions;

public sealed record UserSessionDto(
    Guid SessionId,
    Guid FamilyId,
    string DeviceSummary,
    string? MaskedIp,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset LastActiveAtUtc,
    DateTimeOffset ExpiresAtUtc,
    bool IsCurrent);

public sealed record RevokeAllSessionsResponse(int RevokedCount);
