using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Learning.Exercises.AdminExercisesRules;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class GetAdminExerciseQueryHandler(IExerciseRepository repository)
{
    public async Task<Outcome<AdminExerciseDto>> HandleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var exercise = await repository.FindByIdWithDetailsAsync(id, cancellationToken);
        if (exercise is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "Exercise not found.");
        }

        return MapAdminDto(exercise);
    }
}
