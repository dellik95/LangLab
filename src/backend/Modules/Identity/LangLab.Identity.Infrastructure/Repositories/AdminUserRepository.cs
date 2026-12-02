using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Application.AdminUsers;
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
            u.PlanCode)).ToArray();

        return new PagedUsersResponse(items, query.Page, query.PageSize, totalCount, totalPages);
    }

    public Task<User?> FindUserWithRolesAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.Users
            .Include(u => u.Profile)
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

    public async Task RevokeAllActiveSessionsAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        var activeSessions = await dbContext.RefreshSessions
            .Where(s => s.UserId == userId && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var session in activeSessions)
        {
            session.Revoke(nowUtc);
        }
    }

    public Task AddAuditEntryAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        dbContext.AuditEntries.Add(entry);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
