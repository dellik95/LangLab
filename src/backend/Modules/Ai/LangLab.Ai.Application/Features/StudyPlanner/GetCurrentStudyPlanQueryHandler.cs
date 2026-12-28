using LangLab.Ai.Contracts;
using static LangLab.Ai.Application.Features.StudyPlanner.AiStudyPlanRules;

namespace LangLab.Ai.Application.Features.StudyPlanner;

public sealed class GetCurrentStudyPlanQueryHandler(IStudyPlanRepository repository)
{
    public async Task<StudyPlansOverviewDto> HandleAsync(
        Guid userId,
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var lang = NormalizeLanguage(targetLanguage);
        var active = await repository.GetActivePlanAsync(userId, lang, cancellationToken);
        var draft = await repository.GetLatestDraftPlanAsync(userId, lang, cancellationToken);
        return new StudyPlansOverviewDto(
            active is not null ? MapPlan(active) : null,
            draft is not null ? MapPlan(draft) : null);
    }
}
