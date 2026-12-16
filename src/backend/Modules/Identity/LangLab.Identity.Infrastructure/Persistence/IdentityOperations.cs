using Microsoft.Data.SqlClient;
using System.Text.Json;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Persistence;

public sealed class IdentityOperations(IdentityDbContext identityDb) : IIdentityOperations, ICommunityProfileReader
{
    public Task<CommunityProfile?> FindAsync(Guid userId, CancellationToken ct) =>
        identityDb.Users.Where(u => u.Id == userId).Select(u => new CommunityProfile(u.Email,
            identityDb.UserProfiles.Where(p => p.UserId == u.Id).Select(p => p.DisplayName).FirstOrDefault())).SingleOrDefaultAsync(ct);

    public Task<bool> CanConnectAsync(CancellationToken ct) => identityDb.Database.CanConnectAsync(ct);

    public async Task<(int Users, int AuditEntries)> GetCountsAsync(CancellationToken ct) =>
        (await identityDb.Users.CountAsync(ct), await identityDb.AuditEntries.CountAsync(ct));

    public async Task RecordTranslationChangeAsync(Guid eventId, TranslationChangeAudit change, DateTimeOffset occurredAt, CancellationToken ct)
    {
        const string consumer = "TranslationChangeAudit";
        if (await identityDb.ProcessedMessages.AnyAsync(x => x.MessageId == eventId && x.HandlerName == consumer, ct))
            return;

        identityDb.AuditEntries.Add(AuditEntry.Create(change.ActorId, null, AuditAction.TranslationChangeCommitted,
            null, JsonSerializer.Serialize(new { change.Operation, change.Resource }), change.TraceId, occurredAt));
        identityDb.ProcessedMessages.Add(new ProcessedMessage { MessageId = eventId, HandlerName = consumer, ProcessedAtUtc = DateTimeOffset.UtcNow });
        try
        {
            await identityDb.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number)
            && ex.Entries.Any(e => e.Entity is ProcessedMessage))
        {
            identityDb.ChangeTracker.Clear();
            if (!await identityDb.ProcessedMessages.AnyAsync(x => x.MessageId == eventId && x.HandlerName == consumer, ct))
                throw;
        }
    }

    public async Task AuditTranslationAsync(Guid actor, string method, string? path, string traceId, CancellationToken ct)
    {
        identityDb.AuditEntries.Add(AuditEntry.Create(actor, null, AuditAction.TranslationAdministration,
            null, JsonSerializer.Serialize(new { method, path }), traceId, DateTimeOffset.UtcNow));
        await identityDb.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<SystemAuditEntryDto>> SearchAuditAsync(string? traceId, string? action, int? limit, CancellationToken ct)
    {
        var query = identityDb.AuditEntries.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(traceId))
        {
            var trimmedTrace = traceId.Trim();
            query = query.Where(a => a.TraceId.Contains(trimmedTrace));
        }

        if (!string.IsNullOrWhiteSpace(action))
        {
            var trimmedAction = action.Trim();
            var matchingActions = Enum.GetValues<LangLab.Identity.Domain.Enums.AuditAction>()
                .Where(v => v.ToString().Contains(trimmedAction, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (matchingActions.Length == 0)
            {
                return [];
            }

            query = query.Where(a => matchingActions.Contains(a.Action));
        }

        var take = Math.Clamp(limit ?? 50, 1, 200);
        return await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(take)
            .Select(a => new SystemAuditEntryDto(
                a.Id,
                a.ActorId,
                a.TargetId,
                a.Action.ToString(),
                a.OldValueJson,
                a.NewValueJson,
                a.TraceId,
                a.CreatedAtUtc))
            .ToListAsync(ct);

    }
}
