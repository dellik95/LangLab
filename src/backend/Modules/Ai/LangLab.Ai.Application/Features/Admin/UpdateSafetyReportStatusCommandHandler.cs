using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Admin.AdminAiAnalyticsRules;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class UpdateSafetyReportStatusCommandHandler(
    IAdminAiRepository repository,
    IClock clock)
{
    public async Task<Outcome<AdminAiSafetyReportDto>> HandleAsync(
        Guid reportId,
        UpdateAiSafetyReportStatusRequest request,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<AiSafetyReportStatus>(request.Status, ignoreCase: true, out var parsedStatus))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "status",
                "Status must be one of: Open, Reviewed, Resolved, Dismissed."));
        }

        var report = await repository.FindSafetyReportByIdAsync(reportId, cancellationToken);
        if (report is null)
        {
            return new DomainFailure(new NotFoundFailure(
                AiErrorCodes.SafetyReportNotFound,
                $"AI safety report '{reportId}' was not found."));
        }

        report.UpdateStatus(parsedStatus, request.ResolutionNote, adminUserId, clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);

        return MapSafetyReport(report);
    }
}
