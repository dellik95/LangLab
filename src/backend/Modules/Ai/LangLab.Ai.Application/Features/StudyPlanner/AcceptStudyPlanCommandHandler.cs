using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.StudyPlanner.AiStudyPlanRules;

namespace LangLab.Ai.Application.Features.StudyPlanner;

public sealed class AcceptStudyPlanCommandHandler(
    IStudyPlanRepository repository,
    IClock clock)
{
    public async Task<Outcome<StudyPlansOverviewDto>> HandleAsync(
        Guid userId,
        Guid planId,
        CancellationToken cancellationToken = default)
    {
        var plan = await repository.FindPlanByIdAsync(planId, includeItems: true, cancellationToken);
        if (plan is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.StudyPlanNotFound,
                "Study plan was not found.");
        }

        if (plan.OwnerUserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(
                AiErrorCodes.StudyPlanForbidden,
                "You do not have access to this study plan.");
        }

        if (plan.State == StudyPlanState.Active)
        {
            var latestDraft = await repository.GetLatestDraftPlanAsync(userId, plan.TargetLanguage, cancellationToken);
            return new StudyPlansOverviewDto(
                MapPlan(plan),
                latestDraft is not null ? MapPlan(latestDraft) : null);
        }

        if (plan.State == StudyPlanState.Superseded)
        {
            return (DomainFailure)new ConflictFailure(
                AiErrorCodes.StudyPlanInvalidState,
                "Superseded study plans cannot be re-accepted. Generate a new draft plan instead.");
        }

        var currentActive = await repository.GetActivePlanAsync(userId, plan.TargetLanguage, cancellationToken);
        if (currentActive is not null && currentActive.Id != plan.Id)
        {
            currentActive.Supersede();
        }

        plan.Accept(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);

        return new StudyPlansOverviewDto(MapPlan(plan), DraftPlan: null);
    }
}
