using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.SystemOps;

public sealed class RetryJobCommandHandler(
    ISystemOpsRepository repository,
    IClock clock)
{
    public async Task<Outcome<RetryJobResultDto>> HandleAsync(
        Guid jobId,
        Guid actorId,
        string traceId,
        CancellationToken ct = default)
    {
        var job = await repository.FindJobRunAsync(jobId, ct);
        if (job is null)
        {
            return (DomainFailure)new NotFoundFailure("SystemJobRun", jobId.ToString());
        }

        // Idempotency by BusinessKey: retrying an already succeeded business key must NOT duplicate side effects (#47 [O04])
        if (string.Equals(job.Status, nameof(SystemJobStatus.Succeeded), StringComparison.OrdinalIgnoreCase)
            || await repository.HasSucceededJobForBusinessKeyAsync(job.BusinessKey, ct))
        {
            return new RetryJobResultDto(job.Id, job.BusinessKey, nameof(SystemJobStatus.Succeeded), job.Attempt, WasIdempotentNoOp: true);
        }

        if (job.JobType != SystemJobRun.EmailDelivery || job.BusinessKey != SystemJobRun.EmailBusinessKey(job.Id))
            return (DomainFailure)new ConflictFailure("job.unsupported", "No executor is registered for this job.");
        if (job.Status is nameof(SystemJobStatus.Queued) or nameof(SystemJobStatus.Running))
            return new RetryJobResultDto(job.Id, job.BusinessKey, job.Status, job.Attempt, WasIdempotentNoOp: true);
        if (job.Status != nameof(SystemJobStatus.Failed) || !await repository.CanRetryEmailAsync(job.Id, ct))
            return (DomainFailure)new ConflictFailure("job.unavailable", "The original message is no longer available.");

        var now = clock.UtcNow;
        var oldJson = JsonSerializer.Serialize(new { job.Id, job.BusinessKey, job.Status, job.Attempt });
        job.QueueRetry(traceId);
        var newJson = JsonSerializer.Serialize(new { job.Id, job.BusinessKey, job.Status, job.Attempt });

        await repository.AddAuditEntryAsync(
            AuditEntry.Create(actorId, job.Id, AuditAction.SystemJobRetried, oldJson, newJson, traceId, now),
            ct);
        if (!await repository.TrySaveChangesAsync(ct))
            return (DomainFailure)new ConflictFailure("job.concurrent", "Another operator already updated this job.");

        return new RetryJobResultDto(job.Id, job.BusinessKey, job.Status, job.Attempt, WasIdempotentNoOp: false);
    }
}
