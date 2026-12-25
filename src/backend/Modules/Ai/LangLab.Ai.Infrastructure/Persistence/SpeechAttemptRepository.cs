using LangLab.Ai.Application.Features.Speaking;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class SpeechAttemptRepository(AiDbContext dbContext) : ISpeechAttemptRepository
{
    public async Task<IReadOnlyList<SpeechAttempt>> GetUserAttemptsAsync(
        Guid ownerId,
        int limit,
        CancellationToken cancellationToken = default) =>
        await dbContext.SpeechAttempts
            .AsNoTracking()
            .Where(a => a.OwnerUserId == ownerId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task<SpeechAttempt?> FindAttemptByIdAsync(
        Guid attemptId,
        CancellationToken cancellationToken = default) =>
        dbContext.SpeechAttempts
            .FirstOrDefaultAsync(a => a.Id == attemptId, cancellationToken);

    public Task AddAttemptAsync(SpeechAttempt attempt, CancellationToken cancellationToken = default)
    {
        dbContext.SpeechAttempts.Add(attempt);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
