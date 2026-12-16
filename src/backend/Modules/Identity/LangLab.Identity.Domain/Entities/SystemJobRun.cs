using LangLab.Identity.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

public sealed class SystemJobRun : Entity<Guid>
{
    private SystemJobRun() { }

    public string JobType { get; private set; } = string.Empty;
    public string BusinessKey { get; private set; } = string.Empty;
    public string Queue { get; private set; } = "default";
    public string Status { get; private set; } = nameof(SystemJobStatus.Succeeded); // Queued | Running | Succeeded | Failed
    public int Attempt { get; private set; } = 1;
    public string? ErrorMessage { get; private set; }
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset StartedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public static SystemJobRun Create(
        string jobType,
        string businessKey,
        string queue,
        string status,
        int attempt,
        string? errorMessage,
        string traceId,
        DateTimeOffset startedAtUtc,
        DateTimeOffset? completedAtUtc,
        Guid? id = null)
    {
        return new SystemJobRun
        {
            Id = id ?? Guid.CreateVersion7(),
            JobType = jobType,
            BusinessKey = businessKey,
            Queue = queue,
            Status = status,
            Attempt = attempt,
            ErrorMessage = errorMessage,
            TraceId = traceId,
            StartedAtUtc = startedAtUtc,
            CompletedAtUtc = completedAtUtc
        };
    }

    public const string NotificationQueue = "notifications";
    public static string EmailBusinessKey(Guid id) => $"email:{id:N}";
    public const string EmailDelivery = "IdentityEmailDelivery";

    public void QueueRetry(string traceId)
    {
        if (Status != nameof(SystemJobStatus.Failed) || JobType != EmailDelivery) throw new InvalidOperationException();
        Attempt++;
        Status = nameof(SystemJobStatus.Queued);
        TraceId = traceId;
        CompletedAtUtc = null;
    }

    public void Start(DateTimeOffset now)
    {
        Status = nameof(SystemJobStatus.Running);
        StartedAtUtc = now;
        CompletedAtUtc = null;
    }

    public void Finish(DateTimeOffset now, string? failure)
    {
        Status = failure is null ? nameof(SystemJobStatus.Succeeded) : nameof(SystemJobStatus.Failed);
        ErrorMessage = failure;
        CompletedAtUtc = now;
    }
}
