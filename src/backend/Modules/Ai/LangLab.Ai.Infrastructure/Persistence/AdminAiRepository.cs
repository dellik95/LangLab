using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class AdminAiRepository(AiDbContext dbContext) : IAdminAiRepository
{
    public async Task<IReadOnlyList<AgentVersion>> GetAllAgentVersionsAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.AgentVersions
            .AsNoTracking()
            .OrderBy(v => v.AgentKey)
            .ThenByDescending(v => v.Version)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AgentVersion>> GetAgentVersionsByKeyAsync(
        string agentKey,
        bool track = false,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.AgentVersions
            .Where(v => v.AgentKey == agentKey)
            .OrderByDescending(v => v.Version);

        return track
            ? await query.ToListAsync(cancellationToken)
            : await query.AsNoTracking().ToListAsync(cancellationToken);
    }

    public Task<AgentVersion?> FindAgentVersionByIdAsync(Guid versionId, CancellationToken cancellationToken = default)
    {
        return dbContext.AgentVersions.FirstOrDefaultAsync(v => v.Id == versionId, cancellationToken);
    }

    public Task AddAgentVersionAsync(AgentVersion version, CancellationToken cancellationToken = default)
    {
        dbContext.AgentVersions.Add(version);
        return Task.CompletedTask;
    }

    public Task AddEvalRunAsync(AgentEvalRun evalRun, CancellationToken cancellationToken = default)
    {
        dbContext.AgentEvalRuns.Add(evalRun);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<AgentEvalRun>> GetEvalRunsByAgentKeyAsync(
        string agentKey,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.AgentEvalRuns
            .AsNoTracking()
            .Where(r => r.AgentKey == agentKey)
            .OrderByDescending(r => r.ExecutedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AgentEvalRun>> GetEvalRunsForVersionAsync(
        Guid versionId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.AgentEvalRuns
            .AsNoTracking()
            .Where(r => r.AgentVersionId == versionId)
            .OrderByDescending(r => r.ExecutedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AiExecutionLog>> GetExecutionLogsSinceAsync(
        DateTimeOffset fromUtc,
        string? agentKey,
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.AiExecutionLogs
            .AsNoTracking()
            .Where(l => l.CreatedAtUtc >= fromUtc);

        if (!string.IsNullOrWhiteSpace(agentKey))
        {
            query = query.Where(l => l.AgentKey == agentKey);
        }

        if (!string.IsNullOrWhiteSpace(targetLanguage))
        {
            query = query.Where(l => l.TargetLanguage == targetLanguage);
        }

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<AiExecutionLog> Items, int TotalCount)> QueryExecutionLogsAsync(
        DateTimeOffset? fromUtc,
        string? agentKey,
        string? targetLanguage,
        AiExecutionStatus? status,
        string? traceId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.AiExecutionLogs.AsNoTracking().AsQueryable();

        if (fromUtc.HasValue)
        {
            query = query.Where(l => l.CreatedAtUtc >= fromUtc.Value);
        }

        if (!string.IsNullOrWhiteSpace(agentKey))
        {
            query = query.Where(l => l.AgentKey == agentKey);
        }

        if (!string.IsNullOrWhiteSpace(targetLanguage))
        {
            query = query.Where(l => l.TargetLanguage == targetLanguage);
        }

        if (status.HasValue)
        {
            query = query.Where(l => l.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(traceId))
        {
            query = query.Where(l => l.TraceId.Contains(traceId));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(l => l.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<AiSafetyReport> Items, int TotalCount)> QuerySafetyReportsAsync(
        AiSafetyReportStatus? status,
        string? agentKey,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.AiSafetyReports.AsNoTracking().AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(r => r.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(agentKey))
        {
            query = query.Where(r => r.AgentKey == agentKey);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<AiSafetyReport?> FindSafetyReportByIdAsync(Guid reportId, CancellationToken cancellationToken = default)
    {
        return dbContext.AiSafetyReports.FirstOrDefaultAsync(r => r.Id == reportId, cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
