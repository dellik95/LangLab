using LangLab.Ai.Domain.Enums;
using static LangLab.Ai.Application.Features.Admin.AdminAiAnalyticsRules;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class QuerySafetyReportsQueryHandler(IAdminAiRepository repository)
{
    public async Task<AdminAiSafetyReportsPageDto> HandleAsync(
        string? status,
        string? agentKey,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);
        AiSafetyReportStatus? parsedStatus = Enum.TryParse<AiSafetyReportStatus>(status, ignoreCase: true, out var s) ? s : null;

        var (items, totalCount) = await repository.QuerySafetyReportsAsync(
            parsedStatus,
            NormalizeOptional(agentKey),
            safePage,
            safePageSize,
            cancellationToken);

        return new AdminAiSafetyReportsPageDto(
            Items: items.Select(MapSafetyReport).ToArray(),
            TotalCount: totalCount,
            Page: safePage,
            PageSize: safePageSize);
    }
}
