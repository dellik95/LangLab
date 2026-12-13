using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Identity.Domain.Entities;

public sealed class SystemJobRun : Entity<Guid>
{
    private SystemJobRun() { }

    public string JobType { get; private set; } = string.Empty;
    public string BusinessKey { get; private set; } = string.Empty;
    public string Queue { get; private set; } = "default";
    public string Status { get; private set; } = "Succeeded"; // Queued | Running | Succeeded | Failed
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
        DateTimeOffset? completedAtUtc)
    {
        return new SystemJobRun
        {
            Id = Guid.CreateVersion7(),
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

    public void MarkRetried(string traceId, DateTimeOffset nowUtc)
    {
        Attempt++;
        Status = "Succeeded";
        ErrorMessage = null;
        TraceId = traceId;
        CompletedAtUtc = nowUtc;
    }
}
