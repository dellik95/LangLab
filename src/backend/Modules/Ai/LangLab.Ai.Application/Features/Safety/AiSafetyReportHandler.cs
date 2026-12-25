using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Safety;

public sealed class AiSafetyReportHandler(
    IAiRepository repository,
    IClock clock)
{
    public async Task<Outcome<AiReportDto>> HandleAsync(
        Guid userId,
        SubmitAiReportRequest request,
        CancellationToken cancellationToken = default)
    {
        var traceId = (request.TraceId ?? string.Empty).Trim();
        var reason = (request.Reason ?? string.Empty).Trim();
        var agentKey = string.IsNullOrWhiteSpace(request.AgentKey)
            ? AiAgentKeys.Translator
            : request.AgentKey.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(traceId))
        {
            return new DomainFailure(ValidationFailure.ForField("traceId", "traceId is required.", AiErrorCodes.ReportValidationFailed));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return new DomainFailure(ValidationFailure.ForField("reason", "Report reason is required.", AiErrorCodes.ReportValidationFailed));
        }

        if (reason.Length > AiLimits.ReportReasonMaxLength)
        {
            reason = reason[..AiLimits.ReportReasonMaxLength];
        }

        var snippet = string.IsNullOrWhiteSpace(request.Snippet)
            ? null
            : request.Snippet.Trim();
        if (snippet is not null && snippet.Length > AiLimits.ReportSnippetMaxLength)
        {
            snippet = snippet[..AiLimits.ReportSnippetMaxLength];
        }

        var report = AiSafetyReport.Create(userId, agentKey, traceId, reason, snippet, clock.UtcNow);
        await repository.AddSafetyReportAsync(report, cancellationToken);

        return new AiReportDto(
            report.Id,
            report.AgentKey,
            report.TraceId,
            report.Reason,
            report.Status.ToString(),
            report.CreatedAtUtc);
    }
}
