using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Domain.Entities;

public sealed class AuditEntry : Entity<Guid>
{
    private AuditEntry() { }

    public Guid? ActorId { get; private set; }
    public Guid? TargetId { get; private set; }
    public AuditAction Action { get; private set; }
    public string? OldValueJson { get; private set; }
    public string? NewValueJson { get; private set; }
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static AuditEntry Create(
        Guid? actorId,
        Guid? targetId,
        AuditAction action,
        string? oldValueJson,
        string? newValueJson,
        string traceId,
        DateTimeOffset createdAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        ActorId = actorId,
        TargetId = targetId,
        Action = action,
        OldValueJson = oldValueJson,
        NewValueJson = newValueJson,
        TraceId = traceId,
        CreatedAtUtc = createdAtUtc
    };
}
