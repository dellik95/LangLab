using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Persistence;

public sealed class NotificationRecipientReader(IdentityDbContext dbContext) : INotificationRecipientReader
{
    public async Task<NotificationRecipient?> FindActiveRecipientAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var row = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Profile)
            .Where(u => u.Id == userId && u.Status == UserStatus.Active)
            .Select(u => new
            {
                u.Id,
                u.Email,
                DisplayName = u.Profile != null ? u.Profile.DisplayName : u.Email,
                UiLocale = u.Profile != null ? u.Profile.UiLocale : DefaultLocales.Ukrainian,
                Timezone = u.Profile != null ? u.Profile.Timezone : "Europe/Kyiv"
            })
            .SingleOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : new NotificationRecipient(row.Id, row.Email, row.DisplayName, row.UiLocale, row.Timezone);
    }

    public async Task<IReadOnlyDictionary<Guid, NotificationRecipient>> GetActiveRecipientsAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, NotificationRecipient>();
        }

        var rows = await (
            from u in dbContext.Users.AsNoTracking()
            join prof in dbContext.UserProfiles.AsNoTracking() on u.Id equals prof.UserId into profGroup
            from prof in profGroup.DefaultIfEmpty()
            where userIds.Contains(u.Id) && u.Status == UserStatus.Active
            select new NotificationRecipient(
                u.Id,
                u.Email,
                prof != null ? prof.DisplayName : u.Email,
                prof != null ? prof.UiLocale : DefaultLocales.Ukrainian,
                prof != null ? prof.Timezone : "Europe/Kyiv")
        ).ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.UserId);
    }
}
