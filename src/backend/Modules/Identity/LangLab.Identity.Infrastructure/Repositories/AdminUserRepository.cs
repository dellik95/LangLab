using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Application.Features.AdminUsers;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Repositories;

public sealed class AdminUserRepository(IdentityDbContext dbContext) : IAdminUserRepository
{
    public async Task<PagedUsersResponse> SearchUsersAsync(AdminUsersQuery query, CancellationToken cancellationToken = default)
    {
        var baseQuery = dbContext.Users
            .AsNoTracking()
            .AsSplitQuery()
            .Include(u => u.Profile)
            .Include(u => u.RoleAssignments)
                .ThenInclude(ra => ra.Role)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var upper = query.Search.ToUpperInvariant();
            baseQuery = baseQuery.Where(u =>
                u.NormalizedEmail.Contains(upper) ||
                (u.Profile != null && u.Profile.DisplayName.ToUpper().Contains(upper)));
        }

        if (query.Status.HasValue)
        {
            baseQuery = baseQuery.Where(u => u.Status == query.Status.Value);
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)query.PageSize));
        var skip = (query.Page - 1) * query.PageSize;

        var users = await baseQuery
            .OrderByDescending(u => u.CreatedAtUtc)
            .ThenByDescending(u => u.Id)
            .Skip(skip)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var items = users.Select(u => new AdminUserSummaryDto(
            u.Id,
            u.Email,
            u.Profile?.DisplayName ?? u.Email,
            u.RoleAssignments.Any(ra => ra.Role?.Code == IdentityRoles.Administrator)
                ? IdentityRoles.Administrator
                : IdentityRoles.Student,
            u.Status,
            u.Profile?.ActiveTargetLanguage ?? DefaultLocales.Spanish,
            u.CredentialsVersion,
            u.CreatedAtUtc,
            u.EffectivePlan(DateTimeOffset.UtcNow))).ToArray();

        return new PagedUsersResponse(items, query.Page, query.PageSize, totalCount, totalPages);
    }

    public Task<User?> FindUserWithRolesAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.Users
            .AsSplitQuery()
            .Include(u => u.Profile)
            .Include(u => u.RoleAssignments)
                .ThenInclude(ra => ra.Role)
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public Task<User?> FindUserFullDetailAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.Users
            .AsSplitQuery()
            .Include(u => u.Profile)
            .Include(u => u.LanguageProfiles)
            .Include(u => u.RefreshSessions)
            .Include(u => u.RoleAssignments)
                .ThenInclude(ra => ra.Role)
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public Task<int> CountActiveAdministratorsAsync(CancellationToken cancellationToken = default) =>
        dbContext.Users
            .AsNoTracking()
            .CountAsync(
                u => u.Status == UserStatus.Active &&
                     u.RoleAssignments.Any(ra => ra.RoleId == IdentityRoleIds.Administrator),
                cancellationToken);

    public async Task<int> RevokeAllActiveSessionsAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        var activeSessions = await dbContext.RefreshSessions
            .Where(s => s.UserId == userId && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var session in activeSessions)
        {
            session.Revoke(nowUtc);
        }

        return activeSessions.Count;
    }

    public async Task<IReadOnlyList<Role>> GetAllRolesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Roles.AsNoTracking().OrderBy(r => r.Code).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AdminRoleAssignmentOverviewDto>> GetAllRoleAssignmentsAsync(
        string? roleCode = null,
        CancellationToken cancellationToken = default)
    {
        var query =
            from ra in dbContext.RoleAssignments.AsNoTracking()
            join r in dbContext.Roles.AsNoTracking() on ra.RoleId equals r.Id
            join u in dbContext.Users.AsNoTracking() on ra.UserId equals u.Id
            join p in dbContext.UserProfiles.AsNoTracking() on u.Id equals p.UserId into profs
            from p in profs.DefaultIfEmpty()
            where r.Code != IdentityRoles.Student
            select new { ra, r, u, DisplayName = p != null ? p.DisplayName : u.Email };

        if (!string.IsNullOrWhiteSpace(roleCode))
        {
            var code = roleCode.Trim();
            query = query.Where(x => x.r.Code == code);
        }

        var rows = await query
            .OrderByDescending(x => x.ra.CreatedAtUtc)
            .Take(200)
            .ToListAsync(cancellationToken);

        return rows.Select(x => new AdminRoleAssignmentOverviewDto(
            x.ra.Id,
            x.u.Id,
            x.u.Email,
            x.DisplayName,
            x.r.Code,
            x.r.Name,
            x.ra.ScopeType.ToString(),
            x.ra.ScopeId,
            x.ra.CreatedAtUtc)).ToArray();
    }

    public async Task<PagedAuditLogsResponse> SearchAuditLogsAsync(
        string? action,
        Guid? targetUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = dbContext.AuditEntries.AsNoTracking().AsQueryable();

        if (targetUserId.HasValue)
        {
            baseQuery = baseQuery.Where(a => a.TargetId == targetUserId.Value);
        }

        if (!string.IsNullOrWhiteSpace(action) && Enum.TryParse<AuditAction>(action.Trim(), ignoreCase: true, out var parsedAction))
        {
            baseQuery = baseQuery.Where(a => a.Action == parsedAction);
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        var entries = await baseQuery
            .OrderByDescending(a => a.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var actorIds = entries.Where(e => e.ActorId.HasValue).Select(e => e.ActorId!.Value).Distinct().ToArray();
        var actorEmails = actorIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users
                .AsNoTracking()
                .Where(u => actorIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Email, cancellationToken);

        var items = entries.Select(e => new AuditLogEntryDto(
            e.Id,
            e.ActorId,
            e.ActorId.HasValue && actorEmails.TryGetValue(e.ActorId.Value, out var em) ? em : null,
            e.TargetId,
            e.Action.ToString(),
            e.OldValueJson,
            e.NewValueJson,
            e.TraceId,
            e.CreatedAtUtc)).ToArray();

        return new PagedAuditLogsResponse(items, page, pageSize, totalCount, totalPages);
    }

    public Task AddRoleAssignmentAsync(RoleAssignment assignment, CancellationToken cancellationToken = default)
    {
        dbContext.RoleAssignments.Add(assignment);
        return Task.CompletedTask;
    }

    public void RemoveRoleAssignment(RoleAssignment assignment)
    {
        dbContext.RoleAssignments.Remove(assignment);
    }

    public Task AddAuditEntryAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        dbContext.AuditEntries.Add(entry);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
