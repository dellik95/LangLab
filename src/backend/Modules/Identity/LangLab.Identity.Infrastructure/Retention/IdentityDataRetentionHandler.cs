using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Retention;

public sealed class IdentityDataRetentionHandler(IdentityDbContext dbContext) : IDataRetentionHandler
{
    public string ModuleName => "Identity";

    public async Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var deleted = 0;
        var anonymized = 0;
        var tokenCutoff = nowUtc.AddDays(-Math.Max(1, policy.ExpiredAuthTokensGraceDays));
        var auditCutoff = nowUtc.AddDays(-Math.Max(30, policy.SecurityAuditLogDays));
        var batchSize = Math.Clamp(policy.BatchSize, 50, 2000);

        // 1. Purge expired security tokens past grace window (7 days after expiry)
        var expiredTokens = await dbContext.SecurityTokens
            .Where(t => t.ExpiresAtUtc < tokenCutoff)
            .OrderBy(t => t.ExpiresAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (expiredTokens.Count > 0)
        {
            dbContext.SecurityTokens.RemoveRange(expiredTokens);
            deleted += expiredTokens.Count;
        }

        // 2. Purge expired or long-revoked refresh sessions past grace window
        var staleSessions = await dbContext.RefreshSessions
            .Where(s => s.ExpiresAtUtc < tokenCutoff || (s.RevokedAtUtc != null && s.RevokedAtUtc < tokenCutoff))
            .OrderBy(s => s.ExpiresAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (staleSessions.Count > 0)
        {
            dbContext.RefreshSessions.RemoveRange(staleSessions);
            deleted += staleSessions.Count;
        }

        // 3. Expire & scrub export payloads whose 7-day window elapsed (#96, #117)
        var expiredExports = await dbContext.DataRequests
            .Where(r => r.Type == DataRequestType.Export
                        && r.ExpiresAtUtc <= nowUtc
                        && (r.PayloadJson != null || r.Status != DataRequestStatus.Expired))
            .OrderBy(r => r.ExpiresAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        foreach (var req in expiredExports)
        {
            req.ExpirePayload();
            anonymized++;
        }

        // 4. Purge security audit entries older than configured retention (365 days)
        var oldAudits = await dbContext.AuditEntries
            .Where(a => a.CreatedAtUtc < auditCutoff)
            .OrderBy(a => a.CreatedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (oldAudits.Count > 0)
        {
            dbContext.AuditEntries.RemoveRange(oldAudits);
            deleted += oldAudits.Count;
        }

        if (deleted > 0 || anonymized > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new DataPurgeResult(ModuleName, deleted, anonymized);
    }

    public async Task<UserDataExportSection> ExportUserDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Profile)
            .Include(u => u.LanguageProfiles)
            .Include(u => u.Consents)
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return new UserDataExportSection(ModuleName, new { found = false });
        }

        var payload = new
        {
            account = new
            {
                user.Id,
                user.Email,
                status = user.Status.ToString(),
                user.EmailConfirmedAtUtc,
                user.CreatedAtUtc
            },
            profile = user.Profile is null
                ? null
                : new
                {
                    user.Profile.DisplayName,
                    user.Profile.UiLocale,
                    user.Profile.NativeLanguage,
                    user.Profile.Timezone,
                    theme = user.Profile.Theme.ToString(),
                    user.Profile.ActiveTargetLanguage
                },
            languageProfiles = user.LanguageProfiles.Select(lp => new
            {
                targetLanguage = lp.TargetLanguage.Value,
                lp.LevelScale,
                lp.LevelCode,
                lp.DailyGoalPoints,
                onboardingStep = lp.OnboardingStep.ToString(),
                lp.GoalsJson,
                lp.InterestsJson,
                lp.CreatedAtUtc
            }).ToArray(),
            consents = user.Consents.Select(c => new
            {
                documentType = c.DocumentType.ToString(),
                c.DocumentVersion,
                c.AcceptedAtUtc
            }).ToArray()
        };

        return new UserDataExportSection(ModuleName, payload);
    }

    public async Task<UserDeletionResult> DeleteOrAnonymizeUserDataAsync(
        Guid requestId,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var receipt = await dbContext.Set<DeletionReceipt>().FindAsync([requestId], cancellationToken);
        if (receipt is not null)
            return new UserDeletionResult(ModuleName, receipt.RecordsDeleted, receipt.RecordsAnonymized);

        var deleted = 0;
        var anonymized = 0;

        var user = await dbContext.Users
            .AsSplitQuery()
            .Include(u => u.Profile)
            .Include(u => u.RefreshSessions)
            .Include(u => u.SecurityTokens)
            .Include(u => u.LanguageProfiles)
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return new UserDeletionResult(ModuleName, 0, 0);
        }

        if (user.RefreshSessions.Count > 0)
        {
            deleted += user.RefreshSessions.Count;
            dbContext.RefreshSessions.RemoveRange(user.RefreshSessions);
        }

        if (user.SecurityTokens.Count > 0)
        {
            deleted += user.SecurityTokens.Count;
            dbContext.SecurityTokens.RemoveRange(user.SecurityTokens);
        }

        if (user.LanguageProfiles.Count > 0)
        {
            deleted += user.LanguageProfiles.Count;
            dbContext.UserLanguageProfiles.RemoveRange(user.LanguageProfiles);
        }

        // Delete associated external auth, MFA, and notification PII records
        var externalLogins = await dbContext.ExternalLogins.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (externalLogins.Count > 0) { deleted += externalLogins.Count; dbContext.ExternalLogins.RemoveRange(externalLogins); }

        var mfaCreds = await dbContext.MfaCredentials.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (mfaCreds.Count > 0) { deleted += mfaCreds.Count; dbContext.MfaCredentials.RemoveRange(mfaCreds); }

        var mfaRecovery = await dbContext.MfaRecoveryCodes.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (mfaRecovery.Count > 0) { deleted += mfaRecovery.Count; dbContext.MfaRecoveryCodes.RemoveRange(mfaRecovery); }

        var mfaChallenges = await dbContext.MfaLoginChallenges.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (mfaChallenges.Count > 0) { deleted += mfaChallenges.Count; dbContext.MfaLoginChallenges.RemoveRange(mfaChallenges); }

        var oidcStates = await dbContext.OidcAuthStates.Where(x => x.InitiatingUserId == userId).ToListAsync(cancellationToken);
        if (oidcStates.Count > 0) { deleted += oidcStates.Count; dbContext.OidcAuthStates.RemoveRange(oidcStates); }

        var reminderPrefs = await dbContext.ReminderPreferences.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (reminderPrefs.Count > 0) { deleted += reminderPrefs.Count; dbContext.ReminderPreferences.RemoveRange(reminderPrefs); }

        var pushSubs = await dbContext.PushSubscriptions.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (pushSubs.Count > 0) { deleted += pushSubs.Count; dbContext.PushSubscriptions.RemoveRange(pushSubs); }

        var reminderDeliveries = await dbContext.ReminderDeliveries.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (reminderDeliveries.Count > 0) { deleted += reminderDeliveries.Count; dbContext.ReminderDeliveries.RemoveRange(reminderDeliveries); }

        // Activation and reset messages contain addresses and raw tokens even after delivery.
        // Match the exact, delimited owner key, never free text from another user's message.
        var activation = OutboxMessageTypes.ActivationPrefix(userId);
        var resend = OutboxMessageTypes.ResendPrefix(userId);
        var reset = OutboxMessageTypes.PasswordResetPrefix(userId);
        var study = OutboxMessageTypes.StudyPrefix(userId);
        var emails = await dbContext.OutboxMessages.Where(m => m.DedupeKey != null &&
            ((m.Type == OutboxMessageTypes.ActivationEmail && (m.DedupeKey.StartsWith(activation) || m.DedupeKey.StartsWith(resend))) ||
             (m.Type == OutboxMessageTypes.PasswordResetEmail && m.DedupeKey.StartsWith(reset)) ||
             (m.Type == OutboxMessageTypes.StudyReminder && m.DedupeKey.StartsWith(study)))).ToListAsync(cancellationToken);
        if (emails.Count > 0)
        {
            var ids = emails.Select(m => m.Id).ToArray();
            var jobs = await dbContext.SystemJobRuns.Where(j => j.JobType == SystemJobRun.EmailDelivery && ids.Contains(j.Id))
                .ToListAsync(cancellationToken);
            dbContext.SystemJobRuns.RemoveRange(jobs);
            dbContext.OutboxMessages.RemoveRange(emails);
            deleted += emails.Count + jobs.Count;
        }

        // Scrub any previous export archives owned by this user
        var exports = await dbContext.DataRequests
            .Where(r => r.OwnerId == userId && r.Type == DataRequestType.Export && r.PayloadJson != null)
            .ToListAsync(cancellationToken);
        foreach (var exp in exports)
        {
            exp.ExpirePayload();
            anonymized++;
        }

        if (user.AnonymizeForDeletion(nowUtc))
        {
            anonymized++;
        }

        var updated = new DeletionReceipt(requestId, deleted, anonymized);
        dbContext.Add(updated);
        var saved = await dbContext.SaveDeletionAsync(updated, cancellationToken);
        return new UserDeletionResult(ModuleName, saved.RecordsDeleted, saved.RecordsAnonymized);
    }
}
