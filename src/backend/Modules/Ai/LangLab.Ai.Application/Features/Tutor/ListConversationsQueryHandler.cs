using LangLab.Ai.Contracts;
using static LangLab.Ai.Application.Features.Tutor.TutorConversationMapping;

namespace LangLab.Ai.Application.Features.Tutor;

public sealed class ListConversationsQueryHandler(IAiTutorRepository repository)
{
    public async Task<IReadOnlyList<AiConversationSummaryDto>> HandleAsync(
        Guid userId,
        int limit = 25,
        CancellationToken cancellationToken = default)
    {
        var clamped = Math.Clamp(limit, 1, 50);
        var items = await repository.GetUserConversationsAsync(userId, clamped, cancellationToken);
        return items.Select(MapSummary).ToArray();
    }
}
