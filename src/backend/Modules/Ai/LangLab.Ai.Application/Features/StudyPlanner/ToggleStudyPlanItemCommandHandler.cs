using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.StudyPlanner.AiStudyPlanRules;

namespace LangLab.Ai.Application.Features.StudyPlanner;

public sealed class ToggleStudyPlanItemCommandHandler(
    IStudyPlanRepository repository,
    IClock clock)
{
    public async Task<Outcome<StudyPlanItemDto>> HandleAsync(
        Guid userId,
        Guid itemId,
        CancellationToken cancellationToken = default)
    {
        var found = await repository.FindPlanItemByIdAsync(itemId, cancellationToken);
        if (found is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.StudyPlanNotFound,
                "Study plan item was not found.");
        }

        var (plan, item) = found.Value;
        if (plan.OwnerUserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(
                AiErrorCodes.StudyPlanForbidden,
                "You do not have access to this study plan item.");
        }

        item.ToggleCompleted(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapItem(item);
    }
}
