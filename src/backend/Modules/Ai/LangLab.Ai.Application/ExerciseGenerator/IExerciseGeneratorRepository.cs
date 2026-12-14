using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.ExerciseGenerator;

public interface IExerciseGeneratorRepository
{
    Task<IReadOnlyList<GenerationJob>> GetUserJobsAsync(Guid userId, int limit, CancellationToken cancellationToken = default);
    Task<GenerationJob?> FindJobByIdAsync(Guid jobId, bool includeExercises, CancellationToken cancellationToken = default);
    Task<GenerationJob?> FindJobByRequestIdAsync(Guid userId, string requestId, CancellationToken cancellationToken = default);
    Task<bool> TryCreateJobAsync(GenerationJob job, CancellationToken cancellationToken = default);
    Task AddExercisesAsync(IEnumerable<GeneratedExercise> exercises, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
