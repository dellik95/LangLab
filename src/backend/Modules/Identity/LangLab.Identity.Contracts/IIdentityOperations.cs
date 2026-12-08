namespace LangLab.Identity.Contracts;

public sealed record SystemAuditEntryDto(
    Guid Id,
    Guid? ActorId,
    Guid? TargetId,
    string Action,
    string? OldValueJson,
    string? NewValueJson,
    string TraceId,
    DateTimeOffset CreatedAtUtc);

public sealed record CommunityProfile(string Email, string? DisplayName);

public interface ICommunityProfileReader
{
    Task<CommunityProfile?> FindAsync(Guid userId, CancellationToken ct);
}

public interface IIdentityOperations
{
    Task<bool> CanConnectAsync(CancellationToken ct);
    Task<(int Users, int AuditEntries)> GetCountsAsync(CancellationToken ct);
    Task<IReadOnlyList<SystemAuditEntryDto>> SearchAuditAsync(string? traceId, string? action, int? limit, CancellationToken ct);
    Task AuditTranslationAsync(Guid actor, string method, string? path, string traceId, CancellationToken ct);
}
