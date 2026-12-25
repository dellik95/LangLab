using LangLab.Ai.Application.Features.ExerciseGenerator;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class ExerciseJobRecovery(AiDbContext db, IClock clock)
{
    public async Task<bool> RecoverAsync(Guid id, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var cutoff = now - AiLimits.ReservationLifetime;
        var job = await db.GenerationJobs.Include(x => x.Exercises)
            .SingleOrDefaultAsync(x => x.Id == id && x.Status == GenerationJobStatus.Pending && x.CreatedAtUtc < cutoff, ct);
        if (job is null || job.Exercises.Count != 0) return false;

        var requestId = job.AgentRequestId();
        var query = db.UsageReservations.AsNoTracking().Where(r => r.UserId == job.UserId &&
            r.RequestId == requestId && r.AgentKey == AiAgentKeys.ExerciseGenerator);
        var reservation = await query.SingleOrDefaultAsync(ct);
        if (reservation is { State: ReservationState.Reserved })
        {
            if (reservation.UpdatedAtUtc >= cutoff) return false;
            await new AiRepository(db).ReleaseReservationAsync(reservation.Id, ReservationState.Failed, now, ct);
            // The original request might have committed while expiration competed on the quota version.
            reservation = await query.SingleOrDefaultAsync(ct);
            if (reservation is { State: ReservationState.Reserved }) return false;
        }

        if (reservation is { State: ReservationState.Committed })
        {
            var log = await db.AiExecutionLogs.AsNoTracking()
                .Where(x => x.UserId == job.UserId && x.RequestId == requestId &&
                    x.AgentKey == AiAgentKeys.ExerciseGenerator && x.TraceId == reservation.TraceId &&
                    x.Status == AiExecutionStatus.Succeeded)
                .OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id).FirstOrDefaultAsync(ct);
            ExerciseSetCompletion.Restore(job, reservation, log, now);
        }
        else
        {
            job.MarkFailed(AiErrorCodes.ReservationExpired, reservation?.TraceId, now);
        }

        return await new ExerciseGeneratorRepository(db).TryFinishJobAsync(job, ct);
    }
}
