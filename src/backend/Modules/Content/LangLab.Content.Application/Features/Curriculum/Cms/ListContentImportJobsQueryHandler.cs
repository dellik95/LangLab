
namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class ListContentImportJobsQueryHandler(ICoursePackages repository)
{
    public async Task<IReadOnlyList<ContentImportJobDto>> HandleAsync(int limit = 20, CancellationToken cancellationToken = default)
    {
        var jobs = await repository.GetRecentImportJobsAsync(Math.Clamp(limit, 1, 50), cancellationToken);
        return jobs.Select(j => new ContentImportJobDto(
            j.Id,
            j.Kind,
            j.AdapterName,
            j.TargetLanguage,
            j.Status.ToString(),
            j.DryRun,
            j.SummaryReportJson,
            j.ErrorLogJson,
            j.ExecutedBy,
            j.CreatedAtUtc)).ToArray();
    }
}
