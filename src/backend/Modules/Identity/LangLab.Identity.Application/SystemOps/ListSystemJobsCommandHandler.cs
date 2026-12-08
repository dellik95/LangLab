
namespace LangLab.Identity.Application.SystemOps;

public sealed class ListSystemJobsCommandHandler(
    ISystemOpsRepository repository,
    SystemDefaults systemDefaults)
{
    public async Task<IReadOnlyList<SystemJobRunDto>> HandleAsync(int limit = 30, CancellationToken ct = default)
    {
        await systemDefaults.EnsureDefaultOperationalSeedsAsync(ct);
        var jobs = await repository.ListJobRunsAsync(Math.Clamp(limit, 1, 100), ct);
        return jobs
            .Select(j => new SystemJobRunDto(j.Id, j.JobType, j.BusinessKey, j.Queue, j.Status, j.Attempt, j.ErrorMessage, j.TraceId, j.StartedAtUtc, j.CompletedAtUtc))
            .ToList();
    }
}
