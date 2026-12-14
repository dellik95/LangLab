using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class EfExerciseGeneratorRepository(AiDbContext dbContext) : IExerciseGeneratorRepository
{
    public async Task<IReadOnlyList<GenerationJob>> GetUserJobsAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default) =>
        await dbContext.GenerationJobs
            .AsNoTracking()
            .Include(j => j.Exercises)
            .Where(j => j.UserId == userId)
            .OrderByDescending(j => j.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<GenerationJob?> FindJobByIdAsync(
        Guid jobId,
        bool includeExercises,
        CancellationToken cancellationToken = default)
    {
        IQueryable<GenerationJob> query = dbContext.GenerationJobs;
        if (includeExercises)
        {
            query = query.Include(j => j.Exercises);
        }

        return await query.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);
    }

    public Task<GenerationJob?> FindJobByRequestIdAsync(
        Guid userId,
        string requestId,
        CancellationToken cancellationToken = default) =>
        dbContext.GenerationJobs
            .Include(j => j.Exercises)
            .FirstOrDefaultAsync(j => j.UserId == userId && j.RequestId == requestId, cancellationToken);

    public async Task<bool> TryCreateJobAsync(GenerationJob job, CancellationToken cancellationToken = default)
    {
        dbContext.GenerationJobs.Add(job);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            dbContext.Entry(job).State = EntityState.Detached;
            return false;
        }
    }

    public Task AddExercisesAsync(IEnumerable<GeneratedExercise> exercises, CancellationToken cancellationToken = default)
    {
        dbContext.GeneratedExercises.AddRange(exercises);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
