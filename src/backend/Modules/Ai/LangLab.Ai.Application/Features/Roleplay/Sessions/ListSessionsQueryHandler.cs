using static LangLab.Ai.Application.Features.Roleplay.RoleplayProjection;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Features.Roleplay.Sessions;

public sealed class ListSessionsQueryHandler(IRoleplayRepository roleplayRepository)
{
    public async Task<IReadOnlyList<RoleplaySessionSummaryDto>> HandleAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var clamped = Math.Clamp(limit, 1, 50);
        var sessions = await roleplayRepository.GetUserSessionsAsync(userId, clamped, cancellationToken);
        return sessions.Select(MapSummary).ToArray();
    }
}
