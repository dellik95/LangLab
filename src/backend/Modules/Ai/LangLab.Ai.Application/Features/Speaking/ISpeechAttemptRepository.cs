using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.Speaking;

public interface ISpeechAttemptRepository
{
    Task<IReadOnlyList<SpeechAttempt>> GetUserAttemptsAsync(Guid ownerId, int limit, CancellationToken cancellationToken = default);
    Task<SpeechAttempt?> FindAttemptByIdAsync(Guid attemptId, CancellationToken cancellationToken = default);
    Task AddAttemptAsync(SpeechAttempt attempt, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
