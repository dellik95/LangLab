using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using LangLab.Ai.Application.Features.ExerciseGenerator;
using LangLab.Ai.Application.Features.Tutor;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class ExerciseGeneratorRepository(AiDbContext dbContext) : IExerciseGeneratorRepository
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

    public async Task<bool> TryFinishJobAsync(GenerationJob job, CancellationToken cancellationToken)
    {
        if (job.Status == GenerationJobStatus.Pending) throw new InvalidOperationException("Job is still pending.");
        dbContext.GeneratedExercises.AddRange(job.Exercises);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException) { }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number)
            && ex.Entries.Any(entry => entry.Entity is GeneratedExercise)) { }

        dbContext.ChangeTracker.Clear();
        return false;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
