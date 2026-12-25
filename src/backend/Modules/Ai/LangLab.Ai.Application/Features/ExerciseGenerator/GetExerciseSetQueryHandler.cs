using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.ExerciseGenerator.ExerciseGeneratorRules;

namespace LangLab.Ai.Application.Features.ExerciseGenerator;

public sealed class GetExerciseSetQueryHandler(IExerciseGeneratorRepository repository)
{
    public async Task<Outcome<ExerciseSetDetailDto>> HandleAsync(
        Guid userId,
        Guid jobId,
        CancellationToken cancellationToken = default)
    {
        var job = await repository.FindJobByIdAsync(jobId, includeExercises: true, cancellationToken);
        if (job is null)
        {
            return (DomainFailure)new NotFoundFailure(AiErrorCodes.ExerciseSetNotFound, "Exercise set not found.");
        }

        if (job.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(AiErrorCodes.ExerciseSetForbidden, "You do not have access to this exercise set.");
        }

        return MapDetail(job);
    }
}
