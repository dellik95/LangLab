using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.AdminUsers;

public sealed class ViewAndAuditAdminUserCommandHandler(
    IAdminUserRepository repository,
    IClock clock)
{
    public async Task<Outcome<AdminUserDetailDto>> HandleAsync(
        Guid targetUserId,
        Guid actorId,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserFullDetailAsync(targetUserId, cancellationToken);
        if (user is null)
        {
            return (DomainFailure)new NotFoundFailure(IdentityErrorCodes.UserNotFound, "User not found.");
        }

        var nowUtc = clock.UtcNow;

        // GDPR accountability: log every staff view of a user's PII detail card (#46 [O03])
        await repository.AddAuditEntryAsync(
            AuditEntry.Create(
                actorId,
                user.Id,
                AuditAction.UserPiiViewed,
                oldValueJson: null,
                newValueJson: JsonSerializer.Serialize(new { viewedBy = actorId, viewedAtUtc = nowUtc }),
                traceId,
                nowUtc),
            cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        var recentLogs = await repository.SearchAuditLogsAsync(
            action: null,
            targetUserId: user.Id,
            page: 1,
            pageSize: 20,
            cancellationToken);

        var scopedRoles = user.RoleAssignments
            .Where(ra => ra.Role is not null)
            .OrderBy(ra => ra.Role!.Code)
            .Select(ra => new ScopedRoleAssignmentDto(
                ra.Id,
                ra.Role!.Code,
                ra.Role.Name,
                ra.ScopeType.ToString(),
                ra.ScopeId,
                ra.CreatedAtUtc))
            .ToArray();

        var langProfiles = user.LanguageProfiles
            .OrderBy(lp => lp.TargetLanguage.Value)
            .Select(lp => new AdminUserLanguageProfileDto(
                lp.TargetLanguage.Value,
                lp.LevelScale,
                lp.LevelCode,
                lp.OnboardingStep.ToString(),
                lp.DailyGoalPoints,
                lp.CompletedAtUtc))
            .ToArray();

        var activeSessions = user.RefreshSessions
            .Where(s => !s.IsRevoked && !s.IsExpired(nowUtc))
            .OrderByDescending(s => s.LastActiveAtUtc)
            .Select(s => new AdminUserSessionItemDto(
                s.Id,
                string.IsNullOrWhiteSpace(s.DeviceSummary) ? RefreshSession.SummarizeDevice(s.DeviceInfo) : s.DeviceSummary,
                s.MaskedIp,
                s.CreatedAtUtc,
                s.LastActiveAtUtc == default ? s.CreatedAtUtc : s.LastActiveAtUtc,
                s.ExpiresAtUtc,
                s.IsRevoked))
            .ToArray();

        return new AdminUserDetailDto(
            user.Id,
            user.Email,
            user.Profile?.DisplayName ?? user.Email,
            user.Status,
            user.EffectivePlan(nowUtc),
            user.Profile?.UiLocale ?? DefaultLocales.Ukrainian,
            user.Profile?.ActiveTargetLanguage ?? DefaultLocales.Spanish,
            user.Profile?.Timezone ?? "UTC",
            user.CredentialsVersion,
            user.CreatedAtUtc,
            user.EmailConfirmedAtUtc,
            scopedRoles,
            langProfiles,
            activeSessions,
            recentLogs.Items);
    }
}
