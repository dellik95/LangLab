using LangLab.Ai.Contracts;
using static LangLab.Ai.Application.Features.ExerciseGenerator.ExerciseGeneratorRules;

namespace LangLab.Ai.Application.Features.ExerciseGenerator;

public sealed class ListExerciseSetsQueryHandler(IExerciseGeneratorRepository repository)
{
    public async Task<IReadOnlyList<ExerciseSetSummaryDto>> HandleAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var jobs = await repository.GetUserJobsAsync(userId, Math.Clamp(limit, 1, 50), cancellationToken);
        return jobs.Select(MapSummary).ToArray();
    }
}
