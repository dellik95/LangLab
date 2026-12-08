using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.SystemOps;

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
        if (string.Equals(job.Status, "Succeeded", StringComparison.OrdinalIgnoreCase)
            || await repository.HasSucceededJobForBusinessKeyAsync(job.BusinessKey, ct))
        {
            return new RetryJobResultDto(job.Id, job.BusinessKey, "Succeeded", job.Attempt, WasIdempotentNoOp: true);
        }

        var now = clock.UtcNow;
        var oldJson = JsonSerializer.Serialize(new { job.Id, job.BusinessKey, job.Status, job.Attempt });
        job.MarkRetried(traceId, now);
        var newJson = JsonSerializer.Serialize(new { job.Id, job.BusinessKey, job.Status, job.Attempt });

        await repository.AddAuditEntryAsync(
            AuditEntry.Create(actorId, job.Id, AuditAction.SystemJobRetried, oldJson, newJson, traceId, now),
            ct);
        await repository.SaveChangesAsync(ct);

        return new RetryJobResultDto(job.Id, job.BusinessKey, job.Status, job.Attempt, WasIdempotentNoOp: false);
    }
}
