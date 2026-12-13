using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class ContentImportJob : Entity<Guid>
{
    public string Kind { get; private set; } = "CoursePackage";
    public string AdapterName { get; private set; } = "canonical-json-v1";
    public string TargetLanguage { get; private set; } = "es";
    public ContentImportJobStatus Status { get; private set; } = ContentImportJobStatus.Preview;
    public bool DryRun { get; private set; }
    public string SummaryReportJson { get; private set; } = "{}";
    public string? ErrorLogJson { get; private set; }
    public Guid? ExecutedBy { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private ContentImportJob() { }

    public static ContentImportJob Create(
        string kind,
        string adapterName,
        string targetLanguage,
        ContentImportJobStatus status,
        bool dryRun,
        string summaryReportJson,
        string? errorLogJson,
        Guid? executedBy,
        DateTimeOffset createdAtUtc)
    {
        return new ContentImportJob
        {
            Id = Guid.CreateVersion7(),
            Kind = kind.Trim(),
            AdapterName = adapterName.Trim(),
            TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant(),
            Status = status,
            DryRun = dryRun,
            SummaryReportJson = string.IsNullOrWhiteSpace(summaryReportJson) ? "{}" : summaryReportJson,
            ErrorLogJson = string.IsNullOrWhiteSpace(errorLogJson) ? null : errorLogJson,
            ExecutedBy = executedBy,
            CreatedAtUtc = createdAtUtc
        };
    }
}
